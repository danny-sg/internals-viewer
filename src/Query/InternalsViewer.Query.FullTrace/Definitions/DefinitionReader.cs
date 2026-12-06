namespace InternalsViewer.Query.FullTrace.Definitions;

public sealed class DefinitionReader : StringReader
{
    private const char LineBreak = '\n';

    private static long _readCount;

    public DefinitionReader(string path, string text) : this(path, GetLines(path, text))
    {
    }

    internal DefinitionReader(string path, List<DefinitionLine> lines) : base(string.Join(LineBreak, lines.Select(l => l.Text)))
    {
        Path = path;

        Lines = lines;
    }

    public string Path { get; }

    internal List<DefinitionLine> Lines { get; }

    internal long ReadOrder { get; private set; }

    private int LineCount { get; set; }

    private bool IsEnd { get; set; }

    public override string? ReadLine()
    {
        var line = base.ReadLine();

        ReadOrder = Interlocked.Increment(ref _readCount);

        if (line is null)
        {
            IsEnd = true;
        }
        else
        {
            LineCount++;
        }

        return line;
    }

    public override string ReadToEnd()
    {
        ReadOrder = Interlocked.Increment(ref _readCount);

        IsEnd = true;

        return base.ReadToEnd();
    }

    internal static List<DefinitionLine> GetLines(string path, string text)
        => [.. text.ReplaceLineEndings(LineBreak.ToString())
                   .Split(LineBreak)
                   .Select((t, i) => new DefinitionLine(t, path, i + 1))];

    internal DefinitionFileException GetException(Exception exception)
        => IsEnd || LineCount == 0
            ? new DefinitionFileException(Path, exception)
            : Lines[LineCount - 1].GetException(exception);
}
