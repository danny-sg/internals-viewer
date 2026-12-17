using System.Globalization;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;

namespace InternalsViewer.Query.FullTrace.Timeline.Stages;

public sealed record TraceStageDefinition(string Type, string Function, string Name, TraceStageRole Role, int? LevelSlot, string? Colour)
{
    private const string StagesFileType = "Stages";

    private const string HeaderKey = "Type";

    private const string Header = "Type|Function|Name|Role|Level Slot|Colour";

    private const int ColumnCount = 6;

    internal static IReadOnlyList<TraceStageDefinition> All => AllLazy.Value;

    public static IReadOnlyList<TraceStageDefinition> Highlights => HighlightsLazy.Value;

    private static Lazy<List<TraceStageDefinition>> AllLazy { get; } = new(ReadDefault);

    private static Lazy<List<TraceStageDefinition>> HighlightsLazy { get; } = new(() => [.. All.Where(d => d.Colour is not null)]);

    public static TraceStageDefinition? Find(TraceStageRole role) => All.FirstOrDefault(d => d.Role == role);

    internal static Dictionary<string, TraceStageDefinition> GetGroup(string type)
        => All.Where(d => d.Type == type).ToDictionary(d => d.Function, StringComparer.Ordinal);

    internal static List<TraceStageDefinition> Read(TextReader reader)
    {
        var definitions = new List<TraceStageDefinition>();

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            if (columns[0] == HeaderKey)
            {
                continue;
            }

            if (columns.Length != ColumnCount || !TryReadRole(columns[3], out var role))
            {
                throw new InvalidDataException($"{DefinitionFile.GetFileName(StagesFileType)} has a line that is not {Header}: {line}");
            }

            definitions.Add(new TraceStageDefinition(columns[0],
                                                     columns[1],
                                                     columns[2],
                                                     role,
                                                     ReadSlot(columns[4]),
                                                     columns[5].Length == 0 ? null : columns[5]));
        }

        return definitions;
    }

    private static bool TryReadRole(string text, out TraceStageRole role)
    {
        role = TraceStageRole.None;

        return text.Length == 0 || Enum.TryParse(text, out role);
    }

    private static int? ReadSlot(string text) => text.Length == 0 ? null : int.Parse(text, CultureInfo.InvariantCulture);

    private static List<TraceStageDefinition> ReadDefault() => DefinitionFile.Read(StagesFileType, Read);
}
