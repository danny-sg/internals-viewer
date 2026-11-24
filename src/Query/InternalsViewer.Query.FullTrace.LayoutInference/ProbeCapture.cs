using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;

namespace InternalsViewer.Query.FullTrace.LayoutInference;

internal static class ProbeCapture
{
    public const string CaptureFlag = "--capture";

    public const string KeepFlag = "--keep";

    public const string TraceFolder = "Traces";

    private const string ServerOption = "--server";

    private const string ProbesOption = "--probes";

    private const string WinDbgOption = "--windbg";

    private const string DefaultProbeFolder = "ProbeScripts";

    private const string TraceExtension = ".ivtrace";

    public static async Task<bool> RunAsync(string traces, CommandArguments arguments, string symbols)
    {
        if (arguments.Get(ServerOption) is not { Length: > 0 } server)
        {
            Console.WriteLine($"{CaptureFlag} needs {ServerOption} <Connection String>");

            return false;
        }

        var folder = arguments.Get(ProbesOption) ?? Path.Combine(AppContext.BaseDirectory, DefaultProbeFolder);

        var probes = ProbeReader.Read(folder);

        var setup = ProbeReader.GetSetupScripts(folder);

        var recorder = new ProbeRecorder(arguments.Get(WinDbgOption) ?? string.Empty, symbols);

        recorder.Check();

        Directory.CreateDirectory(traces);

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

        try
        {
            foreach (var script in setup)
            {
                Console.WriteLine($"Running {Path.GetFileName(script)}");

                await database.RunScriptAsync(script, cancellation.Token);
            }

            var metadata = await database.ReadMetadataAsync(cancellation.Token);

            foreach (var probe in probes)
            {
                cancellation.Token.ThrowIfCancellationRequested();

                var path = Path.Combine(traces, GetFileName(probe) + TraceExtension);

                Console.WriteLine($"Recording {probe.Name}");

                try
                {
                    var known = metadata.Resolve(probe);

                    await recorder.RecordAsync(probe, database, path, new ConsoleProgress(), cancellation.Token);

                    KnownValueFile.Write(path, known);

                    recorded++;
                }
                catch (ProbeException exception)
                {
                    Console.WriteLine($"  {probe.Name} failed: {exception.Message}");
                }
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

                await database.DropAsync();
            }
        }

        if (recorded == 0)
        {
            Console.WriteLine("No probe was recorded");
        }

        return recorded > 0;
    }

    private static string GetFileName(Probe probe)
        => string.Concat(probe.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}
