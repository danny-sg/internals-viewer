using System.Collections.Concurrent;
using InternalsViewer.Internals.Engine.Loading;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols;

[Trait("Category", "Unit")]
public class SymbolDownloaderTests
{
    [Theory]
    [InlineData("https://symbols.example.com/download/symbols")]
    [InlineData("https://symbols.example.com/download/symbols/")]
    public void The_Pdb_Url_Is_Under_The_Configured_Server(string symbolServer)
    {
        var server = SymbolDownloader.GetServerUri(symbolServer);

        var url = SymbolDownloader.GetPdbUrl(server, "sqlmin.pdb", "443E516B95F84B05AC2D73655EE4F5242");

        Assert.Equal("https://symbols.example.com/download/symbols/sqlmin.pdb/443E516B95F84B05AC2D73655EE4F5242/sqlmin.pdb", url);
    }

    [Fact]
    public void The_Default_Server_Is_The_Microsoft_Symbol_Server()
    {
        var server = SymbolDownloader.GetServerUri(new SymbolOptions().Server);

        var url = SymbolDownloader.GetPdbUrl(server, "sqlmin.pdb", "443E516B95F84B05AC2D73655EE4F5242");

        Assert.Equal("https://msdl.microsoft.com/download/symbols/sqlmin.pdb/443E516B95F84B05AC2D73655EE4F5242/sqlmin.pdb", url);
    }

    [Theory]
    [InlineData("http://symbols.example.com/download/symbols")]
    [InlineData("file://server/symbols")]
    [InlineData("symbols.example.com")]
    [InlineData("")]
    public void A_Server_That_Is_Not_Https_Is_Rejected(string symbolServer)
        => Assert.Throws<InvalidOperationException>(() => SymbolDownloader.GetServerUri(symbolServer));

    [Fact]
    public async Task A_Pdb_Folder_That_Cannot_Be_Created_Is_Reported_As_Failed()
    {
        var symbolsDirectory = Directory.CreateTempSubdirectory().FullName;

        var module = new FrameModule("sqlmin", "sqlmin.pdb", "443e516b-95f8-4b05-ac2d-73655ee4f524", 2);

        var progress = new ProgressList();

        try
        {
            await File.WriteAllBytesAsync(Path.Combine(symbolsDirectory, module.Pdb), []);

            await SymbolDownloader.DownloadSymbols([module], symbolsDirectory, "https://symbols.example.com", progress);

            Assert.Contains(progress.Details, d => d.Outcome?.StartsWith("Failed:", StringComparison.Ordinal) == true);
        }
        finally
        {
            Directory.Delete(symbolsDirectory, true);
        }
    }

    private sealed class ProgressList : IProgress<ProgressDetail>
    {
        public ConcurrentQueue<ProgressDetail> Details { get; } = new();

        public void Report(ProgressDetail value) => Details.Enqueue(value);
    }
}
