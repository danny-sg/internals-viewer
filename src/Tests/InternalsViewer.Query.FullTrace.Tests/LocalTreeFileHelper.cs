using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Tests;

internal static class LocalTreeFileHelper
{
    public static string Merge(string definition, string local)
    {
        var definitionLines = DefinitionReader.GetLines(string.Empty, definition);

        var localLines = DefinitionReader.GetLines(LocalTreeFile.FileName, local);

        return string.Join("\r\n", LocalTreeFile.Merge(definitionLines, localLines).Select(l => l.Text));
    }
}
