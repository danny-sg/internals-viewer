using InternalsViewer.Internals.Engine.Loading;
using System.Diagnostics;
using System.Net;
using InternalsViewer.Query.FullTrace.Calls.Tree;

namespace InternalsViewer.Query.FullTrace.Symbols;

/// <summary>
/// Symbol files (PDB) downloader
/// </summary>
/// <remarks>
/// Downloads PDB files from the symbol server in settings (default: https://msdl.microsoft.com/download/symbols/) for each FrameModule
/// supplied.
///
/// PDB files are identified by name, GUID and age.
///
/// After download the PDB is checked with PdbIdentityReader to confirm it belongs to the module. This is an extra step as the symbol
/// server can be changed and won't necessarily serve the matching PDB version.
/// </remarks>
internal static class SymbolDownloader
{
    private const int BufferSize = 81_920;

    private const string PartialExtension = ".download";

    private const string NotFoundOutcome = "Not Found";

    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    public static async Task DownloadSymbols(IEnumerable<FrameModule> modules,
                                             string symbolsDirectory,
                                             string symbolServer,
                                             IProgress<ProgressDetail>? progress,
                                             CancellationToken cancellationToken = default)
    {
        var server = GetServerUri(symbolServer);

        Directory.CreateDirectory(symbolsDirectory);

        var pdbs = modules.DistinctBy(m => (m.Pdb, m.Guid, m.Age)).ToList();

        await Parallel.ForEachAsync(pdbs,
                                    cancellationToken,
                                    async (pdb, ct) => await DownloadPdbAsync(pdb, symbolsDirectory, server, progress, ct));
    }

    public static string GetSymbolId(string guid, int age) => $"{guid.Replace("-", string.Empty)}{age:X}".ToUpperInvariant();

    internal static Uri GetServerUri(string symbolServer)
    {
        if (!Uri.TryCreate(symbolServer, UriKind.Absolute, out var server) || server.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException($"The symbol server '{symbolServer}' is not an https address");
        }

        return server;
    }

    internal static string GetPdbUrl(Uri server, string pdb, string symbolId)
        => $"{server.AbsoluteUri.TrimEnd('/')}/{pdb}/{symbolId}/{pdb}";

    private static async Task DownloadPdbAsync(FrameModule pdb,
                                               string symbolsDirectory,
                                               Uri server,
                                               IProgress<ProgressDetail>? progress,
                                               CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(pdb.Pdb))
        {
            return;
        }

        var symbolId = pdb.SymbolId;

        var pdbPath = pdb.GetPdbPath(symbolsDirectory);

        var pdbFolder = Path.GetDirectoryName(pdbPath)!;

        if (File.Exists(pdbPath))
        {
            return;
        }

        var url = GetPdbUrl(server, pdb.Pdb, symbolId);

        var message = $"Downloading {pdb.Pdb}";

        var partialPath = Path.Combine(pdbFolder, $"{Guid.NewGuid():N}{PartialExtension}");

        var started = Stopwatch.GetTimestamp();

        progress?.Report(new ProgressDetail(message) { IsStep = true });

        try
        {
            Directory.CreateDirectory(pdbFolder);

            using var response = await HttpClient.GetAsync(url,
                                                           HttpCompletionOption.ResponseHeadersRead,
                                                           cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                progress?.Report(new ProgressDetail(message) { IsStep = true, Outcome = NotFoundOutcome });

                return;
            }

            response.EnsureSuccessStatusCode();

            await SaveAsync(response, partialPath, message, progress, cancellationToken);

            var downloadedId = PdbIdentityReader.GetSymbolId(partialPath);

            if (downloadedId != symbolId)
            {
                throw new InvalidDataException($"The symbol server returned {pdb.Pdb} {downloadedId}, not {symbolId}");
            }

            if (File.Exists(pdbPath))
            {
                File.Delete(partialPath);
            }
            else
            {
                File.Move(partialPath, pdbPath);
            }

            progress?.Report(new ProgressDetail(message) { IsStep = true, Elapsed = Stopwatch.GetElapsedTime(started) });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            DeletePartial(partialPath);

            throw;
        }
        catch (Exception ex)
        {
            DeletePartial(partialPath);

            progress?.Report(new ProgressDetail(message) { IsStep = true, Outcome = $"Failed: {ex.Message}" });
        }
    }

    private static void DeletePartial(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static async Task SaveAsync(HttpResponseMessage response,
                                        string path,
                                        string message,
                                        IProgress<ProgressDetail>? progress,
                                        CancellationToken cancellationToken)
    {
        var length = response.Content.Headers.ContentLength;

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);

        await using var destination = File.Create(path);

        var buffer = new byte[BufferSize];

        long written = 0;

        var reported = -1;

        int read;

        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);

            written += read;

            if (length is not > 0)
            {
                continue;
            }

            var percentage = (int)(written * 100 / length.Value);

            if (percentage != reported)
            {
                reported = percentage;

                progress?.Report(new ProgressDetail(message, percentage) { IsStep = true });
            }
        }
    }
}