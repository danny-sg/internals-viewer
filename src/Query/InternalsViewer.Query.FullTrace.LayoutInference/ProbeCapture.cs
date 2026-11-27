using System.ComponentModel;
using System.Diagnostics;
using System.ServiceProcess;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Expressions;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using InternalsViewer.Query.FullTrace.LayoutInference.Operators;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;
using Microsoft.Data.SqlClient;

namespace InternalsViewer.Query.FullTrace.LayoutInference;

internal static class ProbeCapture
{
    public const string CaptureFlag = "--capture";

    public const string ExpressionFlag = "--capture-expressions";

    public const string KeepFlag = "--keep";

    public const string TraceFolder = "Traces";

    public const string ExpressionFolder = ExpressionProbeReader.Folder;

    private const string ServerOption = "--server";

    private const string ProbesOption = "--probes";

    private const string WinDbgOption = "--windbg";

    private const string DefaultProbeFolder = "ProbeScripts";

    private const string TraceExtension = ".ivtrace";

    private const int AttemptCount = 2;

    private static readonly TimeSpan RecoveryTimeout = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan RecoveryDelay = TimeSpan.FromSeconds(5);

    public static async Task<bool> RunAsync(string output, CommandArguments arguments, string symbols, InferenceDefinition definition)
    {
        if (arguments.Get(ServerOption) is not { Length: > 0 } server)
        {
            Console.WriteLine($"{CaptureFlag} and {ExpressionFlag} need {ServerOption} <Connection String>");

            return false;
        }

        var folder = arguments.Get(ProbesOption) ?? Path.Combine(AppContext.BaseDirectory, DefaultProbeFolder);

        var traces = Path.Combine(output, TraceFolder);

        var expressionTraces = Path.Combine(output, ExpressionFolder);

        var probes = arguments.Has(CaptureFlag) ? ProbeReader.Read(folder) : [];

        var expressions = arguments.Has(ExpressionFlag)
            ? ExpressionProbeReader.Read(folder).Where(p => !ExpressionProbeFile.IsCaptured(GetPath(expressionTraces, p.Name), p)).ToList()
            : [];

        if (arguments.Has(ExpressionFlag) && expressions.Count == 0)
        {
            Console.WriteLine("Every expression probe is already captured");
        }

        if (probes.Count == 0 && expressions.Count == 0)
        {
            return !arguments.Has(CaptureFlag);
        }

        var setup = ProbeReader.GetSetupScripts(folder);

        var recorder = new ProbeRecorder(arguments.Get(WinDbgOption) ?? string.Empty, symbols);

        recorder.Check();

        Directory.CreateDirectory(traces);

        Directory.CreateDirectory(expressionTraces);

        using var cancellation = new CancellationTokenSource();

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;

            cancellation.Cancel();
        };

        var database = new ProbeDatabase(server, ProbeDatabase.GetName(DateTime.Now));

        var recorded = 0;

        Console.WriteLine($"Creating {database.Name}");

        await database.CreateAsync(cancellation.Token);

        var service = await database.ReadServiceNameAsync(cancellation.Token);

        var result = ProbeResult.Recorded;

        try
        {
            foreach (var script in setup)
            {
                Console.WriteLine($"Running {Path.GetFileName(script)}");

                await database.RunScriptAsync(script, cancellation.Token);
            }

            var metadata = await database.ReadMetadataAsync(cancellation.Token);

            foreach (var probe in probes.TakeWhile(_ => result != ProbeResult.ServerLost))
            {
                var path = GetPath(traces, probe.Name);

                result = await RecordAsync(recorder,
                                           probe,
                                           database,
                                           service,
                                           path,
                                           () => GetKnownWriter(metadata, probe, path),
                                           cancellation.Token);

                recorded += result == ProbeResult.Recorded ? 1 : 0;
            }

            foreach (var expression in expressions.TakeWhile(_ => result != ProbeResult.ServerLost))
            {
                var path = GetPath(expressionTraces, expression.Name);

                var probe = new Probe(expression.Name, path, expression.SqlText, []);

                result = await RecordAsync(recorder,
                                           probe,
                                           database,
                                           service,
                                           path,
                                           () => t => WriteExpression(path, expression, t, definition),
                                           cancellation.Token);

                recorded += result == ProbeResult.Recorded ? 1 : 0;
            }
        }
        finally
        {
            if (arguments.Has(KeepFlag))
            {
                Console.WriteLine($"Keeping {database.Name}");
            }
            else
            {
                Console.WriteLine($"Dropping {database.Name}");

                await DropAsync(database);
            }
        }

        if (recorded == 0)
        {
            Console.WriteLine("No probe was recorded");
        }

        return recorded > 0;
    }

    private static async Task<ProbeResult> RecordAsync(ProbeRecorder recorder,
                                                       Probe probe,
                                                       ProbeDatabase database,
                                                       string? service,
                                                       string path,
                                                       Func<Action<TraceResult>> prepare,
                                                       CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= AttemptCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Console.WriteLine(attempt == 1 ? $"Recording {probe.Name}" : $"Recording {probe.Name} again");

            try
            {
                var complete = prepare();

                complete(await recorder.RecordAsync(probe, database, path, new ConsoleProgress(), cancellationToken));

                return ProbeResult.Recorded;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Console.WriteLine($"  {probe.Name} failed: {exception.Message}");
            }

            if (await database.IsOnlineAsync(cancellationToken))
            {
                return ProbeResult.Failed;
            }

            if (!await WaitForServerAsync(database, service, cancellationToken))
            {
                return ProbeResult.ServerLost;
            }
        }

        return ProbeResult.Failed;
    }

    private static async Task<bool> WaitForServerAsync(ProbeDatabase database, string? service, CancellationToken cancellationToken)
    {
        Console.WriteLine($"  {database.ServerName} is not responding. Waiting up to {RecoveryTimeout.TotalMinutes} minutes for it");

        var started = Stopwatch.GetTimestamp();

        var isWaitingToStart = service is not null;

        while (Stopwatch.GetElapsedTime(started) < RecoveryTimeout)
        {
            if (isWaitingToStart)
            {
                isWaitingToStart = StartWhenStopped(service!);
            }

            await Task.Delay(RecoveryDelay, cancellationToken);

            if (await database.IsOnlineAsync(cancellationToken))
            {
                Console.WriteLine($"  {database.ServerName} is back");

                return true;
            }
        }

        Console.WriteLine($"  {database.ServerName} did not come back. Start it and capture again to carry on");

        return false;
    }

    private static bool StartWhenStopped(string service)
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using var controller = new ServiceController(service);

            if (controller.Status != ServiceControllerStatus.Stopped)
            {
                return true;
            }

            Console.WriteLine($"  Starting {controller.DisplayName}");

            controller.Start();

            return false;
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            Console.WriteLine($"  {service} could not be started, start it to carry on: {exception.GetBaseException().Message}");

            return false;
        }
    }

    private static async Task DropAsync(ProbeDatabase database)
    {
        try
        {
            await database.DropAsync();
        }
        catch (SqlException exception)
        {
            Console.WriteLine($"{database.Name} could not be dropped: {exception.Message}");
        }
    }

    private static Action<TraceResult> GetKnownWriter(ProbeMetadata metadata, Probe probe, string path)
    {
        var known = metadata.Resolve(probe);

        return _ => KnownValueFile.Write(path, known);
    }

    private static void WriteExpression(string path, ExpressionProbe expression, TraceResult trace, InferenceDefinition definition)
    {
        ExpressionProbeFile.Write(path, expression);

        ExpressionProgramFile.Write(path, ExpressionProgramReader.Read(trace));

        OperatorFile.Write(path, OperatorReader.Read(trace, definition));
    }

    private static string GetPath(string folder, string name)
        => Path.Combine(folder, string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + TraceExtension);
}
