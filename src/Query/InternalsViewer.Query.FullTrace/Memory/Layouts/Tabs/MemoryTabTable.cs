using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;

public sealed class MemoryTabTable(List<MemoryTab> tabs)
{
    private const string TabsFileType = "Tabs";

    private const string Header = "Header|Type|Layout|Trailing";

    private const string HeaderKey = "Header";

    private const char Separator = '|';

    private const int ColumnCount = 4;

    public static MemoryTabTable Default => DefaultLazy.Value;

    public List<MemoryTab> Tabs { get; } = tabs;

    private static Lazy<MemoryTabTable> DefaultLazy { get; } = new(ReadResource);

    public MemoryTab? Find(EngineLayout layout, string? type)
        => type is null ? null : Tabs.Find(t => layout.IsClass(type, t.Type));

    internal static MemoryTabTable Read(TextReader reader)
    {
        var tabs = new List<MemoryTab>();

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(Separator);

            if (columns[0] == HeaderKey)
            {
                continue;
            }

            if (columns.Length != ColumnCount || !Enum.TryParse<MemoryTabLayout>(columns[2], out var layout))
            {
                throw new InvalidDataException($"{DefinitionFile.GetFileName(TabsFileType)} has a line that is not {Header}: {line}");
            }

            tabs.Add(new MemoryTab(columns[0], columns[1], layout, columns[3].Length == 0 ? null : columns[3]));
        }

        return new MemoryTabTable(tabs);
    }

    private static MemoryTabTable ReadResource() => DefinitionFile.Read(TabsFileType, Read);
}
