using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.Tests;

internal static class DefinitionFileHelper
{
    public static IEnumerable<string> GetPreviewFileNames() => DefinitionFile.GetAllFileNames().Except(DefinitionFile.GetFileNames());

    public static string? GetScope(string text) => DefinitionFile.GetScope(DefinitionReader.GetLines(string.Empty, text));
}
