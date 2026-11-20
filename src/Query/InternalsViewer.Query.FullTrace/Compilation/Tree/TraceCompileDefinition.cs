using System.Globalization;
using System.Text.RegularExpressions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Symbols.Categories;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

internal sealed partial class TraceCompileDefinition
{
    private const string TreeKind = "CompilationTree";

    private const string StagesKey = "Stages";

    private const string NodeKey = "Node";

    private const string LevelKey = "Level";

    private const string TypeKey = "Type";

    private const string VariantKey = "Variant";

    private const string ValueKey = "Value";

    private const string BindingKey = "Binding";

    private const string TextKey = "Text";

    private const int StagesColumnCount = 2;

    private const int NodeColumnCount = 4;

    private const int LevelColumnCount = 3;

    private const int TypeColumnCount = 4;

    private const int FieldColumnCount = 3;

    private const int BindingColumnCount = 5;

    private const int TextColumnCount = 4;

    private const string WordSeparator = " ";

    private const char PartSeparator = ',';

    private const char AlternativeSeparator = '?';

    private const string DetailSeparator = " · ";

    private TraceCompileDefinition(string stageType,
                                   List<NodeRule> nodes,
                                   Dictionary<TraceCompileNodeType, int> levels,
                                   Dictionary<string, (string Type, string Details)> types,
                                   Dictionary<string, string> variants,
                                   Dictionary<string, string> values,
                                   BindingRule binding,
                                   Dictionary<TraceCompileNodeType, (string Title, string Detail)> texts)
    {
        StageType = stageType;

        Nodes = nodes;

        Levels = levels;

        Types = types;

        Variants = variants;

        Values = values;

        Binding = binding;

        Texts = texts;
    }

    public static TraceCompileDefinition Default { get; } = ReadDefault();

    public string StageType { get; }

    public BindingRule Binding { get; }

    private List<NodeRule> Nodes { get; }

    private Dictionary<TraceCompileNodeType, int> Levels { get; }

    private Dictionary<string, (string Type, string Details)> Types { get; }

    private Dictionary<string, string> Variants { get; }

    private Dictionary<string, string> Values { get; }

    private Dictionary<TraceCompileNodeType, (string Title, string Detail)> Texts { get; }

    private Dictionary<string, NodeRule?> Matches { get; } = new(StringComparer.Ordinal);

    public TraceCompileNodeType? GetNodeType(string? className) => className is null ? null : GetRule(className)?.Type;

    public int? GetLevel(TraceCompileNodeType type) => Levels.TryGetValue(type, out var level) ? level : null;

    public string? GetNamingField(TraceCompileNodeType type) => Nodes.Find(n => n.Type == type && n.NamingField is not null)?.NamingField;

    public (string Type, string Details)? GetTypeFields(IEnumerable<string> classNames)
        => classNames.Where(Types.ContainsKey).Select(c => ((string, string)?)Types[c]).FirstOrDefault();

    public string? GetVariantField(IEnumerable<string> classNames) => Find(Variants, classNames);

    public string? GetValueField(IEnumerable<string> classNames) => Find(Values, classNames);

    public string GetTitle(TraceCompileNodeType type, Func<string, string?> getKey) => Format(GetText(type).Title, getKey);

    public string GetDetail(TraceCompileNodeType type, Func<string, string?> getKey) => Format(GetText(type).Detail, getKey);

    internal static TraceCompileDefinition Read(TextReader reader)
    {
        var nodes = new List<NodeRule>();

        var levels = new Dictionary<TraceCompileNodeType, int>();

        var types = new Dictionary<string, (string Type, string Details)>(StringComparer.Ordinal);

        var variants = new Dictionary<string, string>(StringComparer.Ordinal);

        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        var texts = new Dictionary<TraceCompileNodeType, (string Title, string Detail)>();

        BindingRule? binding = null;

        string? stageType = null;

        while (reader.ReadLine() is { } line)
        {
            if (DefinitionFile.IsSkipped(line) || DefinitionFile.IsVersion(line))
            {
                continue;
            }

            var columns = line.Split(DefinitionFile.Separator);

            switch (columns[0])
            {
                case StagesKey when columns.Length == StagesColumnCount:
                    stageType = columns[1];
                    break;

                case NodeKey when columns.Length == NodeColumnCount:
                    nodes.Add(new NodeRule(GlobPattern.Parse(columns[1]), ReadType(line, columns[2]), GetOptional(columns[3])));
                    break;

                case LevelKey when columns.Length == LevelColumnCount:
                    levels[ReadType(line, columns[1]) ?? throw Refuse(line)] = int.Parse(columns[2], CultureInfo.InvariantCulture);
                    break;

                case TypeKey when columns.Length == TypeColumnCount:
                    types[columns[1]] = (columns[2], columns[3]);
                    break;

                case VariantKey when columns.Length == FieldColumnCount:
                    variants[columns[1]] = columns[2];
                    break;

                case ValueKey when columns.Length == FieldColumnCount:
                    values[columns[1]] = columns[2];
                    break;

                case BindingKey when columns.Length == BindingColumnCount:
                    binding = new BindingRule(GlobPattern.Parse(columns[1]),
                                              int.Parse(columns[2], CultureInfo.InvariantCulture),
                                              columns[3],
                                              columns[4]);
                    break;

                case TextKey when columns.Length == TextColumnCount:
                    texts[ReadType(line, columns[1]) ?? throw Refuse(line)] = (columns[2], columns[3]);
                    break;

                default:
                    throw Refuse(line);
            }
        }

        return new TraceCompileDefinition(stageType ?? throw Refuse(StagesKey),
                                          nodes,
                                          levels,
                                          types,
                                          variants,
                                          values,
                                          binding ?? throw Refuse(BindingKey),
                                          texts);
    }

    private (string Title, string Detail) GetText(TraceCompileNodeType type) => Texts.GetValueOrDefault(type, (string.Empty, string.Empty));

    private NodeRule? GetRule(string className)
    {
        if (!Matches.TryGetValue(className, out var rule))
        {
            rule = Nodes.FirstOrDefault(n => n.Class.Matches(className));

            Matches[className] = rule;
        }

        return rule;
    }

    private static string? Find(Dictionary<string, string> rules, IEnumerable<string> classNames)
        => classNames.Select(c => rules.GetValueOrDefault(c)).FirstOrDefault(f => f is not null);

    private static string Format(string template, Func<string, string?> getKey)
    {
        var parts = new List<string>();

        foreach (var part in template.Split(PartSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var isComplete = true;

            var text = Placeholder().Replace(part, m =>
            {
                var value = m.Groups[1].Value.Split(AlternativeSeparator)
                                             .Select(k => getKey(k.Trim()))
                                             .FirstOrDefault(v => v is { Length: > 0 });

                isComplete &= value is not null;

                return value ?? string.Empty;
            });

            if (isComplete)
            {
                parts.Add(text);
            }
        }

        return string.Join(DetailSeparator, parts);
    }

    private static TraceCompileNodeType? ReadType(string line, string text)
        => text.Length == 0
            ? null
            : Enum.TryParse<TraceCompileNodeType>(text.Replace(WordSeparator, string.Empty, StringComparison.Ordinal), out var type)
                ? type
                : throw Refuse(line);

    private static string? GetOptional(string text) => text.Length == 0 ? null : text;

    private static InvalidDataException Refuse(string line)
        => new($"{DefinitionFile.GetFileName(TreeKind)} has a line it cannot read: {line}");

    private static TraceCompileDefinition ReadDefault()
    {
        using var reader = DefinitionFile.Open(TreeKind);

        return Read(reader);
    }

    [GeneratedRegex(@"\{([^}]+)\}")]
    private static partial Regex Placeholder();

    internal sealed record NodeRule(GlobPattern Class, TraceCompileNodeType? Type, string? NamingField);

    internal sealed record BindingRule(GlobPattern Function, int ThisSlot, string ReferenceClass, string Field);
}
