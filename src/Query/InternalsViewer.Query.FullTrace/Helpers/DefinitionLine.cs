namespace InternalsViewer.Query.FullTrace.Helpers;

public readonly record struct DefinitionLine(string Text, string Path, int Number)
{
    internal DefinitionFileException GetException(Exception exception) => new(Path, Number, exception);
}
