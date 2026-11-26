using System.Text.Json;
using InternalsViewer.Query.FullTrace.LayoutInference.Comparison;
using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Expressions;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using InternalsViewer.Query.FullTrace.LayoutInference.Output;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;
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
                               [--capture] [--capture-expressions]
                               [--server <Connection String> [--probes <Probe Folder>] [--windbg <WinDbg Path>] [--keep]]

        Every run reads the probe traces in <Output Folder>\Traces and any other traces given, and derives expression
        parameters from the traces in <Output Folder>\Expressions.
        --capture records the probes into <Output Folder>\Traces first. Probes only need capturing again when they change.
        --capture-expressions records the expression probes that are not captured yet, or whose query changed.
        """;

    public static async Task<int> RunAsync(string[] args)
    {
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

            var captured = Path.Combine(output, ProbeCapture.TraceFolder);

            var isCapturing = arguments.Has(ProbeCapture.CaptureFlag) || arguments.Has(ProbeCapture.ExpressionFlag);

            if (isCapturing && !await ProbeCapture.RunAsync(output, arguments, symbols))
            {
                return 1;
            }

            foreach (var missing in arguments.Positional.Skip(1).Where(p => !File.Exists(p) && !Directory.Exists(p)))
            {
                Console.WriteLine($"Not found: {missing}");
            }

            var traces = GetTraces([captured, .. arguments.Positional.Skip(1)]);

            var expressionTraces = GetTraces([Path.Combine(output, ProbeCapture.ExpressionFolder)]);

            if (traces.Count == 0 && expressionTraces.Count == 0)
            {
                Console.WriteLine($"No traces in {captured}. Capture the probes with {ProbeCapture.CaptureFlag} or give traces to read");

                return 1;
            }

            var result = traces.Count > 0 ? await InferAsync(output, traces, symbols) : 0;

            return expressionTraces.Count > 0 ? Math.Max(result, await DeriveAsync(output, expressionTraces, symbols)) : result;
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

    private static async Task<int> InferAsync(string output, IReadOnlyList<string> traces, string symbols)
    {
        var definition = InferenceDefinition.Read(Path.Combine(AppContext.BaseDirectory, DefinitionPath));

        var collected = new Dictionary<string, LayoutEvidence>(StringComparer.Ordinal);

        foreach (var trace in traces)
        {
            Console.WriteLine($"Reading {trace}");

            TraceResult? result;

            try
            {
                result = await TraceExportLoader.LoadAsync(trace, symbols);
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

            new EvidenceCollector(result, definition, evidence, known).Collect(Path.GetFileNameWithoutExtension(trace));
        }

        Directory.CreateDirectory(output);

        foreach (var evidence in collected.Values)
        {
            var inferrer = new FieldInferrer(definition, evidence);

            var comparer = new LayoutComparer(evidence);

            var comparisons = comparer.Compare(inferrer.Infer());

            var bases = comparer.CompareBases(inferrer.InferBases());

            var matches = comparer.CompareMatches(inferrer.InferMatches());

            var files = ReportWriter.Write(output, evidence, comparisons, bases, matches);

            files.Add(EvidenceWriter.Write(output, evidence, comparisons, bases, matches, inferrer.GetChain));

            Console.WriteLine($"Wrote {string.Join(", ", files)}");
        }

        return 0;
    }

    private static async Task<int> DeriveAsync(string output, IReadOnlyList<string> paths, string symbols)
    {
        var traces = new List<ExpressionTrace>();

        foreach (var path in paths)
        {
            if (ExpressionProbeFile.Read(path) is not { } probe)
            {
                Console.WriteLine($"No expression probe file for {path}");

                continue;
            }

            if (await ReadCaptureAsync(path, symbols) is { } capture)
            {
                traces.Add(new ExpressionTrace(probe, capture));
            }
        }

        Directory.CreateDirectory(output);

        var existing = ExpressionRuleReader.Read();

        foreach (var layout in traces.GroupBy(t => t.Capture.Layout))
        {
            var derivation = ExpressionRuleDeriver.Derive([.. layout], existing);

            Console.WriteLine($"Wrote {string.Join(", ", ExpressionReportWriter.Write(output, derivation))}");
        }

        return 0;
    }

    private static async Task<ExpressionCapture?> ReadCaptureAsync(string path, string symbols)
    {
        if (ExpressionProgramFile.Read(path) is { } cached)
        {
            return cached;
        }

        Console.WriteLine($"Reading {path}");

        try
        {
            if (await TraceExportLoader.LoadAsync(path, symbols) is not { } result)
            {
                Console.WriteLine($"No Full Trace in {path}");

                return null;
            }

            var capture = ExpressionProgramReader.Read(result);

            ExpressionProgramFile.Write(path, capture);

            return capture;
        }
        catch (Exception exception) when (exception is InvalidDataException or FormatException or OverflowException
                                                     or JsonException or IOException)
        {
            Console.WriteLine($"Could not read {path}: {exception.Message}");

            return null;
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
