using InternalsViewer.Query.Export;
using InternalsViewer.Query.FullTrace.Export;

namespace InternalsViewer.Query.FullTrace.LayoutInference;

internal static class TraceExportLoader
{
    public static async Task<TraceResult?> LoadAsync(string path, string symbolsPath)
    {
        await using var stream = File.OpenRead(path);

        var export = new QueryExport([new TraceExportSection()]);

        var content = await export.ReadAsync(stream, _ => null, symbolsPath, CancellationToken.None);

        return content.ExtraOf<TraceResult>();
    }
}
