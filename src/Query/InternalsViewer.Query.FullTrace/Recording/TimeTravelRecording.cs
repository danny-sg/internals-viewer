using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Extensions.Logging;
using InternalsViewer.Query.Recording;

namespace InternalsViewer.Query.FullTrace.Recording;

[SupportedOSPlatform("windows")]
internal sealed class TimeTravelRecording(string ttdDirectory,
                                          string traceDirectory,
                                          int processId,
                                          string sessionId,
                                          string connectionString,
                                          ILogger logger)
    : ITimeTravelRecording
{
    private const int ElevationDeclined = 1223;

    private const string RecorderLog = "recorder.log";

    private const string ProcessFile = "process.txt";

    private const string HostName = "InternalsViewer.TraceHarness.exe";

    private static readonly TimeSpan PrepareTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DetachTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    public static IReadOnlyList<string> Modules { get; } = ["sqlmin.dll", "sqllang.dll"];

    public int ProcessId { get; private set; } = processId;

    public bool Restarted { get; private set; }

    private string Id { get; } = sessionId;

    private EventWaitHandle? Prepared { get; set; }

    private EventWaitHandle? Attach { get; set; }

    private EventWaitHandle? Ready { get; set; }

    private EventWaitHandle? Stop { get; set; }

    private EventWaitHandle? Stopped { get; set; }

    private EventWaitHandle? Detach { get; set; }

    private Process? Host { get; set; }

    private static string HostExecutable => Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", HostName);

    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        Prepared = CreateEvent("Prepared");
        Attach = CreateEvent("Attach");
        Ready = CreateEvent("Ready");
        Stop = CreateEvent("Stop");
        Stopped = CreateEvent("Stopped");
        Detach = CreateEvent("Detach");

        logger.LogInformation("Preparing TTD recording of process {ProcessId} into {Directory}", ProcessId, traceDirectory);

        try
        {
            Host = StartElevated(HostExecutable);
        }
        catch (Win32Exception exception)
        {
            logger.LogWarning("The recorder could not be started from {Path}: {Message}", HostExecutable, exception.Message);

            Host = StartElevated(CopyHost());
        }

        await WaitAsync(() => Prepared.WaitOne(0), PrepareTimeout, "TTD could not prepare SQL Server for recording", cancellationToken);

        var process = (await File.ReadAllTextAsync(Path.Combine(traceDirectory, ProcessFile), cancellationToken))
                          .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        ProcessId = int.Parse(process[0]);

        Restarted = process.Length > 1 && process[1] == "1";

        if (Restarted)
        {
            logger.LogInformation("SQL Server was restarted to clear an earlier TTD recording, now process {ProcessId}", ProcessId);
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (Attach is null || Ready is null)
        {
            throw new InvalidOperationException("The recording was not prepared");
        }

        Attach.Set();

        await WaitAsync(() => Ready.WaitOne(0) || IsTracing(), StartTimeout, "TTD did not start recording", cancellationToken);
    }

    public async Task<TimeTravelTraceFile> StopAsync(CancellationToken cancellationToken)
    {
        if (Host is null || Stop is null || Stopped is null)
        {
            throw new InvalidOperationException("The recording was not started");
        }

        Stop.Set();

        await WaitAsync(() => Stopped.WaitOne(0), StopTimeout, "TTD did not stop recording", cancellationToken);

        var trace = new DirectoryInfo(traceDirectory).GetFiles("*.run")
                                                     .OrderByDescending(f => f.LastWriteTimeUtc)
                                                     .FirstOrDefault()
                    ?? throw new DebuggerException($"TTD did not write a trace. {ReadLogs()}");

        logger.LogInformation("TTD trace written to {TracePath} ({Size:N0} bytes)", trace.FullName, trace.Length);

        return new TimeTravelTraceFile(trace.FullName, Path.Combine(ttdDirectory, "TTDReplay.dll"));
    }

    public async Task DetachAsync(CancellationToken cancellationToken)
    {
        if (Host is null || Detach is null)
        {
            throw new InvalidOperationException("The recording was not started");
        }

        Detach.Set();

        await WaitAsync(() => Host.HasExited, DetachTimeout, "SQL Server was not restarted to detach the recording", cancellationToken);

        if (Host.ExitCode != 0)
        {
            throw new DebuggerException($"SQL Server could not be restarted to detach the recording. {ReadLogs()}");
        }

        await TimeTravelRecorder.WaitForDatabaseAsync(connectionString, logger, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (Host is { HasExited: false } host)
        {
            Stop?.Set();
            Detach?.Set();

            using var timeout = new CancellationTokenSource(DisposeTimeout);

            try
            {
                await host.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                logger.LogWarning("TTD recorder for process {ProcessId} did not stop", ProcessId);
            }
        }

        Host?.Dispose();
        Prepared?.Dispose();
        Attach?.Dispose();
        Ready?.Dispose();
        Stop?.Dispose();
        Stopped?.Dispose();
        Detach?.Dispose();
    }

    private EventWaitHandle CreateEvent(string purpose)
        => new(false, EventResetMode.ManualReset, GetEventName(purpose));

    private string GetEventName(string purpose) => $@"Local\InternalsViewer.TimeTravel.{purpose}.{Id}";

    private async Task WaitAsync(Func<bool> condition, TimeSpan timeout, string failure, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();

        while (!condition())
        {
            if (Host!.HasExited)
            {
                throw new DebuggerException($"{failure}. {ReadLogs()}");
            }

            if (Stopwatch.GetElapsedTime(started) > timeout)
            {
                throw new DebuggerException($"{failure} within {timeout.TotalMinutes} minutes. {ReadLogs()}");
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private Process StartElevated(string executable)
    {
        var arguments = BuildArguments(ttdDirectory, traceDirectory, ProcessId, Id, Environment.ProcessId);

        try
        {
            return Process.Start(new ProcessStartInfo(executable, arguments) { UseShellExecute = true, Verb = "runas" })
                   ?? throw new DebuggerException("The TTD recorder could not be started");
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == ElevationDeclined)
        {
            throw new DebuggerException("Elevation was declined. TTD has to run as administrator to record SQL Server");
        }
    }

    internal static string BuildArguments(string ttdDirectory, string traceDirectory, int processId, string sessionId, int parentProcessId)
    {
        var modules = string.Join(' ', Modules.Select(m => $"--module {m}"));

        return $"--ttd \"{ttdDirectory}\" --out \"{traceDirectory}\" --pid {processId} --id {sessionId} {modules} --parent {parentProcessId}";
    }

    private string CopyHost()
    {
        var copy = Path.Combine(Path.GetDirectoryName(ttdDirectory)!, HostName);

        File.Copy(HostExecutable, copy, overwrite: true);

        return copy;
    }

    private bool IsTracing()
    {
        try
        {
            return new DirectoryInfo(traceDirectory).GetFiles("*.out")
                                                    .Any(f => File.ReadAllText(f.FullName).Contains("Tracing started"));
        }
        catch (IOException)
        {
            return false;
        }
    }

    private string ReadLogs()
    {
        var text = new StringBuilder();

        foreach (var file in new[] { RecorderLog, "ttd.error.log", "ttd.log" })
        {
            var path = Path.Combine(traceDirectory, file);

            try
            {
                if (File.Exists(path) && File.ReadAllText(path).Trim() is { Length: > 0 } content)
                {
                    text.AppendLine(content);
                }
            }
            catch (IOException exception)
            {
                logger.LogDebug("{Path} could not be read: {Message}", path, exception.Message);
            }
        }

        return text.Length > 0 ? text.ToString().Trim() : $"See the logs in {traceDirectory}";
    }
}
