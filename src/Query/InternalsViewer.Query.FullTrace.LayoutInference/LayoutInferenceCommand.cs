using System.Text.Json;
using InternalsViewer.Query.FullTrace.LayoutInference.Comparison;
using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Expressions;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using InternalsViewer.Query.FullTrace.LayoutInference.Operators;
using InternalsViewer.Query.FullTrace.LayoutInference.Output;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.Plans;
using Microsoft.Data.SqlClient;

namespace InternalsViewer.Query.FullTrace.LayoutInference;

internal static class LayoutInferenceCommand
{
    private const string SymbolsOption = "--symbols";

    private const string DefaultSymbolsPath = @"C:\Symbols";

    private const string TracePattern = "*.ivtrace";

    private const string DefinitionPath = "Definitions/LayoutInference_All.definition.psv";

    private const string Usage = """
        Usage: LayoutInference <Output Folder> [<Trace File Or Folder> etc.] [--symbols <Symbols Folder>]
                               [--capture] [--capture-expressions [--batch-size <Probes>]]
                               [--server <Connection String> [--probes <Probe Folder>] [--windbg <WinDbg Path>] [--keep]]

        Every run reads the probe traces in <Output Folder>\Traces and any other traces given, and derives expression
        parameters and operator fields from the traces in <Output Folder>\Expressions.
        --capture records the probes into <Output Folder>\Traces first. Probes only need capturing again when they change.
        --capture-expressions records the expression probes that are not captured yet, or whose query changed. They are
        recorded 20 to a trace, or as many as --batch-size gives.
        """;

    public static async Task<int> RunAsync(string[] args)
    {
        SleepHelper.KeepSystemAwake();

        try
        {
            var arguments = CommandArguments.Read(args, ProbeCapture.CaptureFlag, ProbeCapture.ExpressionFlag, ProbeCapture.KeepFlag);

            if (arguments.Positional.Count == 0)
            {
                Console.WriteLine(Usage);

                return 1;
            }

            var output = arguments.Positional[0];

            var symbols = arguments.Get(SymbolsOption) ?? DefaultSymbolsPath;

            var definition = InferenceDefinition.Read(Path.Combine(AppContext.BaseDirectory, DefinitionPath));

            var captured = Path.Combine(output, ProbeCapture.TraceFolder);

            var isCapturing = arguments.Has(ProbeCapture.CaptureFlag) || arguments.Has(ProbeCapture.ExpressionFlag);

            if (isCapturing && !await ProbeCapture.RunAsync(output, arguments, symbols, definition))
            {
                return 1;
            }

            foreach (var missing in arguments.Positional.Skip(1).Where(p => !File.Exists(p) && !Directory.Exists(p)))
            {
                Console.WriteLine($"Not found: {missing}");
            }

            var traces = GetTraces([captured, .. arguments.Positional.Skip(1)]);

            var expressionTraces = ExpressionProbeFile.GetProbePaths(Path.Combine(output, ProbeCapture.ExpressionFolder));

            if (traces.Count == 0 && expressionTraces.Count == 0)
            {
                Console.WriteLine($"No traces in {captured}. Capture the probes with {ProbeCapture.CaptureFlag} or give traces to read");

                return 1;
            }

            var result = traces.Count > 0 ? await InferAsync(output, traces, symbols, definition) : 0;

            return expressionTraces.Count > 0
                ? Math.Max(result, await DeriveAsync(output, expressionTraces, symbols, definition))
                : result;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Cancelled");

            return 1;
        }
        catch (Exception exception) when (exception is ProbeException or SqlException or ArgumentException or IOException)
        {
            Console.WriteLine(exception.Message);

            return 1;
        }
    }

    private static async Task<int> InferAsync(string output, IReadOnlyList<string> traces, string symbols, InferenceDefinition definition)
    {
        var collected = new Dictionary<string, LayoutEvidence>(StringComparer.Ordinal);

        foreach (var trace in traces)
        {
            Console.WriteLine($"Reading {trace}");

            TraceResult? result;

            List<ExecutionPlan> plans;

            try
            {
                (result, plans) = await TraceExportLoader.LoadAsync(trace, symbols);
            }
            catch (Exception exception) when (exception is InvalidDataException or FormatException or OverflowException
                                                         or JsonException or IOException)
            {
                Console.WriteLine($"Could not read {trace}: {exception.Message}");

                continue;
            }

            if (result is null)
            {
                Console.WriteLine($"No Full Trace in {trace}");

                continue;
            }

            var layout = result.MemoryHistory.Layout;

            if (!collected.TryGetValue(layout.Name, out var evidence))
            {
                evidence = new LayoutEvidence(layout);

                collected[layout.Name] = evidence;
            }

            var known = KnownValueFile.Read(trace);

            var planValues = PlanValueReader.Read(plans, definition, known);

            Console.WriteLine($"Looking for {planValues.Count} plan values");

            var traceName = Path.GetFileNameWithoutExtension(trace);

            var classifier = new ValueClassifier(result);

            var functions = new FunctionLookup(result, definition);

            new EvidenceCollector(result, evidence, [.. known, .. planValues], classifier, functions).Collect(traceName);

            var nodes = PlanNodeReader.Read(plans, definition);

            var (objectCount, repeatedCount) = new PlanNodeCollector(result, definition, evidence, classifier, functions, nodes).Collect(traceName);

            Console.WriteLine($"Tied {objectCount} objects to {nodes.Count} plan nodes, {repeatedCount} node ids built more than once");
        }

        Directory.CreateDirectory(output);

        foreach (var evidence in collected.Values)
        {
            var inferrer = new FieldInferrer(definition, evidence);

            var comparer = new LayoutComparer(evidence);

            var comparisons = comparer.Compare(inferrer.Infer());

            var bases = comparer.CompareBases(inferrer.InferBases());

            var matches = comparer.CompareMatches([.. inferrer.InferMatches(),
                                                   .. new PlanAttributeInferrer(definition, evidence, inferrer).Infer()]);

            var files = ReportWriter.Write(output, evidence, comparisons, bases, matches);

            files.Add(EvidenceWriter.Write(output, evidence, comparisons, bases, matches, inferrer.GetChain));

            Console.WriteLine($"Wrote {string.Join(", ", files)}");
        }

        return 0;
    }

    private static async Task<int> DeriveAsync(string output, IReadOnlyList<string> paths, string symbols, InferenceDefinition definition)
    {
        var captured = new Dictionary<string, ExpressionTrace>(StringComparer.OrdinalIgnoreCase);

        var unread = new List<(string Path, ExpressionProbe Probe, ExpressionProbeSource Source)>();

        foreach (var path in paths)
        {
            if (ExpressionProbeFile.Read(path) is not { } probe)
            {
                Console.WriteLine($"No expression probe file for {path}");

                continue;
            }

            var source = ExpressionProbeFile.ReadSource(path);

            if (ExpressionProgramFile.Read(path, source.TracePath) is { } programs
                && OperatorFile.Read(path, source.TracePath, definition.OperatorText) is { } operators)
            {
                captured[path] = new ExpressionTrace(probe, programs, operators);
            }
            else
            {
                unread.Add((path, probe, source));
            }
        }

        foreach (var trace in unread.GroupBy(u => u.Source.TracePath, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var (path, read) in await ReadCapturesAsync(trace.Key, [.. trace], symbols, definition))
            {
                captured[path] = read;
            }
        }

        List<ExpressionTrace> traces = [.. paths.Where(captured.ContainsKey).Select(p => captured[p])];

        Directory.CreateDirectory(output);

        var existing = ExpressionRuleReader.Read();

        var layouts = EngineLayoutReader.ReadAll();

        foreach (var layout in traces.GroupBy(t => t.Capture.Layout))
        {
            var derivation = ExpressionRuleDeriver.Derive([.. layout], existing, layouts.FirstOrDefault(l => l.Name == layout.Key));

            Console.WriteLine($"Wrote {string.Join(", ", ExpressionReportWriter.Write(output, derivation))}");
        }

        return 0;
    }

    private static async Task<List<(string Path, ExpressionTrace Trace)>> ReadCapturesAsync(
        string tracePath,
        IReadOnlyList<(string Path, ExpressionProbe Probe, ExpressionProbeSource Source)> probes,
        string symbols,
        InferenceDefinition definition)
    {
        if (!File.Exists(tracePath))
        {
            Console.WriteLine($"Not found: {tracePath}");

            return [];
        }

        Console.WriteLine($"Reading {tracePath}");

        try
        {
            if ((await TraceExportLoader.LoadAsync(tracePath, symbols)).Trace is not { } result)
            {
                Console.WriteLine($"No Full Trace in {tracePath}");

                return [];
            }

            var traces = new List<(string Path, ExpressionTrace Trace)>();

            foreach (var (path, probe, source) in probes)
            {
                if (ExpressionProgramFile.Read(path, tracePath) is not { } programs)
                {
                    programs = ExpressionProgramReader.Read(result, source.Window);

                    ExpressionProgramFile.Write(path, programs);
                }

                if (OperatorFile.Read(path, tracePath, definition.OperatorText) is not { } operators)
                {
                    operators = OperatorReader.Read(result, definition, source.Window);

                    OperatorFile.Write(path, operators);
                }

                traces.Add((path, new ExpressionTrace(probe, programs, operators)));
            }

            return traces;
        }
        catch (Exception exception) when (exception is InvalidDataException or FormatException or OverflowException
                                                     or JsonException or IOException)
        {
            Console.WriteLine($"Could not read {tracePath}: {exception.Message}");

            return [];
        }
    }

    private static List<string> GetTraces(IEnumerable<string> inputs)
        => [.. inputs.SelectMany(GetFiles).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)];

    private static IEnumerable<string> GetFiles(string input)
    {
        if (Directory.Exists(input))
        {
            return Directory.GetFiles(input, TracePattern).Order();
        }

        return File.Exists(input) ? [input] : [];
    }
}
