using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Definitions;

public sealed class TraceTreeRuleTable
{
    private TraceTreeRuleTable(Dictionary<string, string> definitionRules, List<string> local)
    {
        LocalLines = local;

        DefinitionRules = definitionRules;

        foreach (var (key, line) in DefinitionRules)
        {
            MergedRules[key] = line;
        }

        foreach (var line in local.Where(LocalTreeFile.IsRule))
        {
            var key = TraceTreeDefinition.GetKey(LocalTreeFile.GetTarget(line));

            LocalKeys.Add(key);

            if (LocalTreeFile.IsRemove(line))
            {
                MergedRules.Remove(key);
            }
            else
            {
                MergedRules[key] = line;
            }
        }
    }

    public static List<string> FieldOptions { get; } =
    [
        "Own",
        "Input",
        "Container",
        "Collapse",
        "Bottom Right",
        "Origin",
        "Optional",
        "Object Link",
        "Copy",
        "Display",
        "No Row",
        "No Fill Line",
        "Link",
        "Skip"
    ];

    public static List<string> ClassRules { get; } =
    [
        "Container",
        "Container Fields",
        "Shared",
        "Embed",
        "Nest",
        "Detach",
        "Collapse",
        "Bottom Right",
        "List",
        "Own"
    ];

    public static List<TraceTreeNodePosition> Positions { get; } = [.. Enum.GetValues<TraceTreeNodePosition>()];

    public List<string> LocalLines { get; }

    private Dictionary<string, string> DefinitionRules { get; }

    private Dictionary<string, string> MergedRules { get; } = [];

    private HashSet<string> LocalKeys { get; } = [];

    public static TraceTreeRuleTable Create(List<string> local)
        => new(GetDefinitionRules(TraceTreeDefinition.ReadMainLines()), local);

    public static TraceTreeNodePosition? GetPosition(string rule) => TraceTreeDefinition.GetPosition(rule);

    public static string GetPositionRule(TraceTreeNodePosition position) => TraceTreeDefinition.GetPositionRule(position);

    public static TraceTreeFieldDisplayType? GetDisplayType(string rule) => TraceTreeDefinition.ReadDisplayType(rule);

    public static TraceTreeFieldDirection? GetDirection(string rule) => TraceTreeDefinition.ReadFieldDirection(rule);

    public static int? GetOrdinal(string rule) => TraceTreeDefinition.ReadOrdinal(rule);

    public static string GetOrdinalRule(int ordinal) => TraceTreeDefinition.GetOrdinalRule(ordinal);

    public static List<string> ReadRules(string text) => [.. TraceTreeDefinition.SplitRules(text)];

    public List<string>? GetFieldRules(string className, string field)
        => MergedRules.TryGetValue(TraceTreeDefinition.GetFieldKey(className, field), out var line) ? GetRules(line) : null;

    public bool IsLocalField(string className, string field) => LocalKeys.Contains(TraceTreeDefinition.GetFieldKey(className, field));

    public bool HasClassRule(string rule, string className) => MergedRules.ContainsKey(GetClassKey(rule, className));

    public bool IsLocalClassRule(string rule, string className) => LocalKeys.Contains(GetClassKey(rule, className));

    public List<string> SetFieldRules(string className, string field, List<string> rules)
    {
        var key = TraceTreeDefinition.GetFieldKey(className, field);

        var defined = DefinitionRules.TryGetValue(key, out var line) ? GetRules(line) : null;

        var replacement = rules.Count == 0
            ? defined is null ? null : LocalTreeFile.GetRemoveLine(key)
            : defined is not null && defined.ToHashSet().SetEquals(rules) ? null
            : TraceTreeDefinition.GetFieldLine(className, field, rules);

        return SetLocal(key, replacement);
    }

    public List<string> SetClassRule(string rule, string className, bool isOn)
    {
        var key = GetClassKey(rule, className);

        var isDefined = DefinitionRules.ContainsKey(key);

        return SetLocal(key, isOn == isDefined ? null : isOn ? key : LocalTreeFile.GetRemoveLine(key));
    }

    public List<string> RemoveLocalLine(string line) => [.. LocalLines.Where(l => l != line)];

    public TraceTreeRuleTable With(List<string> local) => new(DefinitionRules, local);

    internal static TraceTreeRuleTable Create(string definition, List<string> local)
        => new(GetDefinitionRules(DefinitionReader.GetLines(string.Empty, definition)), local);

    private static Dictionary<string, string> GetDefinitionRules(List<DefinitionLine> definition)
    {
        var rules = new Dictionary<string, string>();

        foreach (var line in definition.Where(l => LocalTreeFile.IsRule(l.Text)))
        {
            rules.TryAdd(TraceTreeDefinition.GetKey(line.Text), line.Text);
        }

        return rules;
    }

    private static List<string> GetRules(string line)
        => line.Split(DefinitionFile.Separator) is [_, _, _, var rules] ? ReadRules(rules) : [];

    private static string GetClassKey(string rule, string className) => $"{rule}{DefinitionFile.Separator}{className}";

    private static bool IsKey(string line, string key)
        => LocalTreeFile.IsRule(line) && TraceTreeDefinition.GetKey(LocalTreeFile.GetTarget(line)) == key;

    private List<string> SetLocal(string key, string? replacement)
    {
        var lines = new List<string>(LocalLines);

        var index = lines.FindIndex(l => IsKey(l, key));

        lines.RemoveAll(l => IsKey(l, key));

        if (replacement is not null)
        {
            lines.Insert(index >= 0 ? index : lines.Count, replacement);
        }

        if (!lines.Exists(DefinitionFile.IsVersion))
        {
            lines.Insert(0, DefinitionFile.GetVersionLine(DefinitionFile.AllVersions));
        }

        return lines;
    }
}
