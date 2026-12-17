namespace InternalsViewer.Query.FullTrace.Definitions;

public sealed class DefinitionFileException : Exception
{
    public DefinitionFileException(string path, string message) : base($"{path}: {message}")
    {
        Path = path;
    }

    public DefinitionFileException(string path, Exception exception) : base($"{path}: {exception.Message}", exception)
    {
        Path = path;
    }

    public DefinitionFileException(string path, int lineNumber, Exception exception)
        : base($"{path} line {lineNumber}: {exception.Message}", exception)
    {
        Path = path;

        LineNumber = lineNumber;
    }

    public string Path { get; }

    internal int? LineNumber { get; }
}
