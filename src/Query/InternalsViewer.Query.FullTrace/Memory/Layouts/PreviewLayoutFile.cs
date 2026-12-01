using InternalsViewer.Query.FullTrace.Definitions;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

internal static class PreviewLayoutFile
{
    private const char LineBreak = '\n';

    private const int TypeColumn = 0;

    private const int NameColumn = 1;

    private const int OffsetColumn = 2;

    private const int KeyColumnCount = 2;

    private const int ValueKeyColumnCount = 3;

    public static DefinitionReader Apply(string layoutName, DefinitionReader layout)
    {
        using var preview = DefinitionFile.TryOpenFile(DefinitionFile.GetPreviewFileName(layoutName));

        return preview is null ? layout : new DefinitionReader(layout.Path, Merge(layout.Lines, preview.Lines));
    }

    public static string Merge(string layout, string preview)
        => string.Join(LineBreak, Merge(DefinitionReader.GetLines(string.Empty, layout), DefinitionReader.GetLines(string.Empty, preview))
                                      .Select(l => l.Text));

    internal static List<DefinitionLine> Merge(List<DefinitionLine> layout, List<DefinitionLine> preview)
    {
        var lines = new List<DefinitionLine>(layout);

        foreach (var line in preview)
        {
            try
            {
                Merge(lines, line);
            }
            catch (Exception exception) when (exception is not DefinitionFileException)
            {
                throw line.GetException(exception);
            }
        }

        return lines;
    }

    private static void Merge(List<DefinitionLine> lines, DefinitionLine line)
    {
        if (DefinitionFile.IsSkipped(line.Text) || DefinitionFile.IsVersion(line.Text) || line.Text == EngineLayoutReader.HeaderLine)
        {
            return;
        }

        var columns = line.Text.Split(EngineLayoutReader.Separator);

        var index = lines.FindIndex(l => IsSame(l.Text.Split(EngineLayoutReader.Separator), columns));

        if (index >= 0)
        {
            lines[index] = line;

            return;
        }

        var last = lines.FindLastIndex(l => l.Text.Split(EngineLayoutReader.Separator)[TypeColumn] == columns[TypeColumn]);

        lines.Insert(last >= 0 ? last + 1 : lines.Count, line);
    }

    private static bool IsSame(string[] existing, string[] added)
    {
        if (existing.Length != added.Length || existing[TypeColumn] != added[TypeColumn])
        {
            return false;
        }

        if (!EngineLayoutReader.IsFieldLine(added))
        {
            var count = added[TypeColumn] is EngineLayoutReader.ValueKey or EngineLayoutReader.WhenKey
                ? ValueKeyColumnCount
                : KeyColumnCount;

            return existing.Take(count).SequenceEqual(added.Take(count));
        }

        return existing[NameColumn] == added[NameColumn]
               || EngineLayoutReader.ReadNumber(existing[OffsetColumn]) == EngineLayoutReader.ReadNumber(added[OffsetColumn]);
    }
}
