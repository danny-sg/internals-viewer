using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Tests;

internal static class PreviewLayoutFileHelper
{
    public static string Merge(string layout, string preview)
    {
        var layoutLines = DefinitionReader.GetLines(string.Empty, layout);

        var previewLines = DefinitionReader.GetLines(string.Empty, preview);

        return string.Join('\n', PreviewLayoutFile.Merge(layoutLines, previewLines).Select(l => l.Text));
    }
}
