using InternalsViewer.Query.FullTrace.Helpers;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

internal static class PreviewLayoutFile
{
    private const char LineBreak = '\n';

    private const int TypeColumn = 0;

    private const int NameColumn = 1;

    private const int OffsetColumn = 2;

    private const int KeyColumnCount = 2;

    private const int ValueKeyColumnCount = 3;

    public static string Apply(string layoutName, string text)
        => DefinitionFile.TryReadText(DefinitionFile.GetPreviewFileName(layoutName)) is { } preview ? Merge(text, preview) : text;

    public static string Merge(string layout, string preview)
    {
        var lines = Split(layout);

        foreach (var line in Split(preview))
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line) || line == EngineLayoutReader.HeaderLine)
            {
                continue;
            }

            var columns = line.Split(EngineLayoutReader.Separator);

            var index = lines.FindIndex(l => IsSame(l.Split(EngineLayoutReader.Separator), columns));

            if (index >= 0)
            {
                lines[index] = line;

                continue;
            }

            var last = lines.FindLastIndex(l => l.Split(EngineLayoutReader.Separator)[TypeColumn] == columns[TypeColumn]);

            lines.Insert(last >= 0 ? last + 1 : lines.Count, line);
        }

        return string.Join(LineBreak, lines);
    }

    private static List<string> Split(string text) => [.. text.ReplaceLineEndings(LineBreak.ToString()).Split(LineBreak)];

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
