using InternalsViewer.Query.FullTrace.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal sealed class TraceTreeRunMap(bool isRun = true)
{
    public static TraceTreeRunMap Empty { get; } = new(false);

    public Dictionary<(long Parent, string Field, int Index), bool> CopySlots { get; } = [];

    public HashSet<(long Parent, string Field, int Index)> OwnSlots { get; } = [];

    public HashSet<long> LinkedKeys { get; } = [];

    public HashSet<long> SharedKeys { get; } = [];

    public HashSet<long> UncontainedKeys { get; } = [];

    public Dictionary<long, string> Classes { get; } = [];

    public HashSet<TracePosition> CallPositions { get; } = [];

    public HashSet<TracePosition> ListPositions { get; } = [];

    private Dictionary<long, List<TraceTreeProperty>> Properties { get; } = [];

    private Dictionary<long, List<TraceTreeProperty>> Cells { get; } = [];

    private Dictionary<(long Key, string Name, int Index), int> PropertyLengths { get; } = [];

    private Dictionary<(long Key, string Name, int Index), int> CellLengths { get; } = [];

    private Dictionary<long, (int Title, int Detail)> TextLengths { get; } = [];

    private HashSet<long> ValueDetails { get; } = [];

    private bool IsRun { get; } = isRun;

    public void AddCopy(long parent, string field, int index, bool isUnused)
        => CopySlots[(parent, field, index)] = isUnused || CopySlots.GetValueOrDefault((parent, field, index));

    public void RemoveOwnSlotCopies()
    {
        foreach (var slot in OwnSlots)
        {
            CopySlots.Remove(slot);
        }
    }

    public void Add(List<TraceTreeSnapshotNode> nodes)
    {
        foreach (var node in nodes)
        {
            AddTemplates(Properties, PropertyLengths, node.Key, node.Properties);

            AddTemplates(Cells, CellLengths, node.Key, [.. node.Cells]);

            var (title, detail) = TextLengths.GetValueOrDefault(node.Key);

            TextLengths[node.Key] = (Math.Max(title, GetLength(node.Title)),
                                     Math.Max(detail, GetLength(GetValueDetail(node.Detail, node.Field))));

            if (node.Detail.Length > 0 && node.Detail != node.Field)
            {
                ValueDetails.Add(node.Key);
            }
        }
    }

    public List<TraceTreeProperty> GetProperties(long key, List<TraceTreeProperty> properties, List<string> unusedFields)
        => Pad(Properties, PropertyLengths, key, properties, t => !unusedFields.Contains(t.Name));

    public List<TraceTreeProperty> GetCells(long key, List<TraceTreeProperty> cells)
        => Pad(Cells, CellLengths, key, cells, _ => true);

    public int GetTitleLength(long key, string title)
        => TextLengths.TryGetValue(key, out var lengths) ? Math.Max(GetLength(title), lengths.Title) : GetUnsurveyedLength(title);

    public string GetDetail(long key, string detail, string? field)
        => detail == field && TextLengths.ContainsKey(key) && !ValueDetails.Contains(key) ? string.Empty : detail;

    public int GetDetailLength(long key, string detail, string? field)
    {
        var value = GetValueDetail(detail, field);

        return TextLengths.TryGetValue(key, out var lengths)
            ? Math.Max(GetLength(value), ValueDetails.Contains(key) ? lengths.Detail : 0)
            : GetUnsurveyedLength(value);
    }

    private List<TraceTreeProperty> Pad(Dictionary<long, List<TraceTreeProperty>> templateMap,
                                        Dictionary<(long Key, string Name, int Index), int> lengths,
                                        long key,
                                        List<TraceTreeProperty> properties,
                                        Func<TraceTreeProperty, bool> isKept)
    {
        if (!templateMap.TryGetValue(key, out var templates))
        {
            return [.. properties.Select(p => WithLength(lengths, key, p))];
        }

        var remaining = new List<TraceTreeProperty>(properties);

        var padded = new List<TraceTreeProperty>();

        foreach (var template in templates)
        {
            var found = remaining.FindIndex(p => p.Name == template.Name && p.Index == template.Index);

            if (found < 0 && !isKept(template))
            {
                continue;
            }

            padded.Add(found < 0 ? template : remaining[found]);

            if (found >= 0)
            {
                remaining.RemoveAt(found);
            }
        }

        padded.AddRange(remaining);

        return [.. padded.Select(p => WithLength(lengths, key, p))];
    }

    private static void AddTemplates(Dictionary<long, List<TraceTreeProperty>> templateMap,
                                     Dictionary<(long Key, string Name, int Index), int> lengths,
                                     long key,
                                     List<TraceTreeProperty> properties)
    {
        if (!templateMap.TryGetValue(key, out var templates))
        {
            templates = [];

            templateMap[key] = templates;
        }

        for (var index = 0; index < properties.Count; index++)
        {
            var property = properties[index];

            var length = (key, property.Name, property.Index);

            if (!lengths.ContainsKey(length))
            {
                var previous = index == 0
                    ? -1
                    : templates.FindIndex(t => t.Name == properties[index - 1].Name && t.Index == properties[index - 1].Index);

                templates.Insert(previous + 1, property with { Value = string.Empty, Address = null, Page = null });
            }

            lengths[length] = Math.Max(lengths.GetValueOrDefault(length), GetLength(property.Value));
        }
    }

    private TraceTreeProperty WithLength(Dictionary<(long Key, string Name, int Index), int> lengths,
                                         long key,
                                         TraceTreeProperty property)
        => property with
        {
            MaximumLength = lengths.TryGetValue((key, property.Name, property.Index), out var length)
                ? Math.Max(GetLength(property.Value), length)
                : GetUnsurveyedLength(property.Value)
        };

    private int GetUnsurveyedLength(string text) => IsRun ? 0 : GetLength(text);

    private static string GetValueDetail(string detail, string? field) => detail == field ? string.Empty : detail;

    private static int GetLength(string text) => text.AsSpan().TrimEnd().Length;
}
