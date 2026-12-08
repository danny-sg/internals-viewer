using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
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

    private const string BatchSizeOption = "--batch-size";

    private const string DefaultProbeFolder = "ProbeScripts";

    private const string TraceExtension = ".ivtrace";

    private const string BatchPrefix = "Batch_";

    private const string BatchPattern = BatchPrefix + "*" + TraceExtension;

    private const string BatchTimeFormat = "yyyyMMdd_HHmmss_fff";

    private const int DefaultBatchSize = 20;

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

        var batchSize = DefaultBatchSize;

        if (arguments.Get(BatchSizeOption) is { } size
            && (!int.TryParse(size, CultureInfo.InvariantCulture, out batchSize) || batchSize < 1))
        {
            Console.WriteLine($"{BatchSizeOption} needs a whole number of probes, 1 or more");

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

            foreach (var probe in probes.OrderBy(p => p.IsClearBufferPool).TakeWhile(_ => result != ProbeResult.ServerLost))
            {
                var path = GetPath(traces, probe.Name);

                if (probe.IsClearBufferPool && recorded == 0)
                {
                    Console.WriteLine($"Restarting {database.ServerName} so {probe.Name} starts with nothing cached");

                    await recorder.RestartServerAsync(database, new ConsoleProgress(), cancellation.Token);
                }

                result = await RecordAsync(probe.Name,
                                           t => recorder.RecordAsync(probe, database, path, new ConsoleProgress(), t),
                                           () => GetKnownWriter(metadata, probe, path),
                                           database,
                                           service,
                                           cancellation.Token);

                recorded += result == ProbeResult.Recorded ? 1 : 0;
            }

            foreach (var batch in expressions.Chunk(batchSize).TakeWhile(_ => result != ProbeResult.ServerLost))
            {
                result = await RecordBatchAsync(recorder, batch, database, service, expressionTraces, definition, cancellation.Token);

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

        if (expressions.Count > 0)
        {
            DeleteUnusedBatches(expressionTraces);
        }

        if (recorded == 0)
        {
            Console.WriteLine("No probe was recorded");
        }

        return recorded > 0;
    }

    private static async Task<ProbeResult> RecordAsync(string name,
                                                       Func<CancellationToken, Task<TraceResult>> record,
                                                       Func<Action<TraceResult>> prepare,
                                                       ProbeDatabase database,
                                                       string? service,
                                                       CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= AttemptCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Console.WriteLine(attempt == 1 ? $"Recording {name}" : $"Recording {name} again");

            try
            {
                var complete = prepare();

                complete(await record(cancellationToken));

                return ProbeResult.Recorded;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Console.WriteLine($"  {name} failed: {exception.Message}");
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

    private static async Task<ProbeResult> RecordBatchAsync(ProbeRecorder recorder,
                                                            IReadOnlyList<ExpressionProbe> batch,
                                                            ProbeDatabase database,
                                                            string? service,
                                                            string folder,
                                                            InferenceDefinition definition,
                                                            CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, BatchPrefix + DateTime.Now.ToString(BatchTimeFormat, CultureInfo.InvariantCulture) + TraceExtension);

        var name = Path.GetFileNameWithoutExtension(path);

        List<Probe> probes = [.. batch.Select(p => new Probe(p.Name, GetPath(folder, p.Name), p.SqlText, []))];

        Console.WriteLine($"{name} records {string.Join(", ", batch.Select(p => p.Name))}");

        var result = await RecordAsync(name,
                                       t => recorder.RecordBatchAsync(probes, database, path, new ConsoleProgress(), t),
                                       () => t => WriteBatch(folder, path, batch, t, definition),
                                       database,
                                       service,
                                       cancellationToken);

        if (result != ProbeResult.Failed || batch.Count == 1)
        {
            return result;
        }

        File.Delete(path);

        Console.WriteLine($"Recording the probes of {name} again in two halves");

        var half = (batch.Count + 1) / 2;

        var first = await RecordBatchAsync(recorder, [.. batch.Take(half)], database, service, folder, definition, cancellationToken);

        if (first == ProbeResult.ServerLost)
        {
            return first;
        }

        var second = await RecordBatchAsync(recorder, [.. batch.Skip(half)], database, service, folder, definition, cancellationToken);

        return second == ProbeResult.ServerLost || first != ProbeResult.Recorded ? second : first;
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

    private static void WriteBatch(string folder,
                                   string path,
                                   IReadOnlyList<ExpressionProbe> batch,
                                   TraceResult trace,
                                   InferenceDefinition definition)
    {
        var windows = BatchWindowReader.Read(trace, definition);

        if (windows.Count != batch.Count * 2 - 1)
        {
            throw new ProbeException($"{Path.GetFileName(path)} does not hold one batch for each probe and plan cache clear, "
                                     + "so its probes cannot be told apart");
        }

        for (var index = 0; index < batch.Count; index++)
        {
            var probePath = GetPath(folder, batch[index].Name);

            var window = windows[index * 2];

            ExpressionProbeFile.Write(probePath, batch[index], new ExpressionProbeSource(path, window));

            ExpressionProgramFile.Write(probePath, ExpressionProgramReader.Read(trace, window));

            OperatorFile.Write(probePath, OperatorReader.Read(trace, definition, window));

            File.Delete(probePath);
        }
    }

    private static void DeleteUnusedBatches(string folder)
    {
        var used = ExpressionProbeFile.GetProbePaths(folder)
                                      .Select(p => Path.GetFullPath(ExpressionProbeFile.ReadSource(p).TracePath))
                                      .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var path in Directory.GetFiles(folder, BatchPattern).Where(p => !used.Contains(Path.GetFullPath(p))))
        {
            Console.WriteLine($"Deleting {Path.GetFileName(path)}, no probe reads it");

            File.Delete(path);
        }
    }

    private static string GetPath(string folder, string name)
        => Path.Combine(folder, string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + TraceExtension);
}
