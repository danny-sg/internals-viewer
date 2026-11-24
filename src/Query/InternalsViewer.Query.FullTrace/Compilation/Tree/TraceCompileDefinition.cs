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

    private const string LinkDepthKey = "Link Depth";

    private const string NodeKey = "Node";

    private const string LevelKey = "Level";

    private const string ParentKey = "Parent";

    private const string ExecutionKey = "Execution";

    private const string EmbedKey = "Embed";

    private const string ShowKey = "Show";

    private const string RootKey = "Root";

    private const string UsedKey = "Used";

    private const string InterfaceKey = "Interface";

    private const string RunValuesKey = "Run Values";

    private const string LinkKey = "Link";

    private const string FirstRowKey = "First Row";

    private const string HeadingsKey = "Headings";

    private const string CurrentKey = "Current";

    private const string OwnKey = "Own";

    private const string WrapperKey = "Wrapper";

    private const string FoldKey = "Fold";

    private const string OutputKey = "Output";

    private const string PanelKey = "Panel";

    private const string AlignKey = "Align";

    private const string FillValuesKey = "Fill Values";

    private const int HeadingsColumnCount = 4;

    private const int OutputColumnCount = 4;

    private const int PanelColumnCount = 5;

    private const int FillValuesColumnCount = 4;

    private const string ReferenceKey = "Reference";

    private const string SkipKey = "Skip";

    private const string HideKey = "Hide";

    private const string TokensKey = "Tokens";

    private const string SectionKey = "Section";

    private const string RoleKey = "Role";

    private const string DirectionKey = "Direction";

    private const string PropertyKey = "Property";

    private const string ListKey = "List";

    private const string StackKey = "Stack";

    private const int OptionalGroup = 1;

    private const int KeyGroup = 2;

    private const string DetachKey = "Detach";

    private const string ContainerKey = "Container";

    private const string ContainerFieldKey = "Container Field";

    private const string NestKey = "Nest";

    private const int NestColumnCount = 4;

    private const int RoleColumnCount = 4;

    private const string NameKey = "Name";

    private const int NameColumnCount = 4;

    private const string FillKey = "Fill";

    private const int FillColumnCount = 4;

    private const string NameFromKey = "Name From";

    private const string OwnerNameKey = "Owner Name";

    private const char PathSeparator = '.';

    private const int SkipStageColumnCount = 4;

    private const string TypeKey = "Type";

    private const string VariantKey = "Variant";

    private const string ValueKey = "Value";

    private const string BindingKey = "Binding";

    private const string TextKey = "Text";

    private const string ClassTextKey = "Class Text";

    private const string ReferenceValueKey = "Reference Value";

    private const string ArgumentsKey = "Arguments";

    private const string ReadKey = "Read";

    private const int StagesColumnCount = 2;

    private const int KeyColumnCount = 2;

    private const int ParentColumnCount = 4;

    private const int StageRuleColumnCount = 3;

    private const int InterfaceColumnCount = 6;

    private const int RunValuesColumnCount = 5;

    private const int ReferenceColumnCount = 7;

    private const string AllIndex = "All";

    private const string RemainingIndex = "Remaining";

    private const char LiteralMark = '\'';

    private const char AbsentMark = '!';

    private const int NodeColumnCount = 4;

    private const int LevelColumnCount = 3;

    private const int TypeColumnCount = 4;

    private const int FieldColumnCount = 3;

    private const int ReplacingPropertyColumnCount = 4;

    private const int BindingColumnCount = 7;

    private const int TextColumnCount = 4;

    private const string WordSeparator = " ";

    private const char PartSeparator = ',';

    private const char AlternativeSeparator = '?';

    private const char PlaceholderStart = '{';

    private const string DetailSeparator = " · ";

    private TraceCompileDefinition(string stageType,
                                   int linkDepth,
                                   Dictionary<string, HashSet<TraceCompileNodeType>> shown,
                                   Dictionary<string, HashSet<TraceCompileNodeType>> roots,
                                   Dictionary<string, HashSet<TraceCompileNodeType>> used,
                                   Dictionary<string, InterfaceRule> interfaces,
                                   Dictionary<string, RunValuesRule> runValues,
                                   HashSet<(string Class, string Field)> links,
                                   List<GlobPattern> rowCalls,
                                   Dictionary<string, string[]> headings,
                                   Dictionary<string, string> currents,
                                   HashSet<(string Class, string Field)> owned,
                                   HashSet<(string Class, string Field)> wrappers,
                                   HashSet<(string Class, string Field)> folds,
                                   Dictionary<string, List<OutputRule>> outputs,
                                   Dictionary<(string Class, string Field), PanelRule> panels,
                                   Dictionary<string, string> aligns,
                                   Dictionary<string, string> stacks,
                                   Dictionary<string, FillValuesRule> fillValues,
                                   Dictionary<string, List<ReferenceRule>> references,
                                   HashSet<(string Class, string Field, string? Stage)> skipped,
                                   Dictionary<(string Class, string Field), string> replacements,
                                   Dictionary<string, string> nameSources,
                                   Dictionary<string, string[]> ownerNames,
                                   HashSet<(string Stage, string Class)> hidden,
                                   Dictionary<string, string> tokens,
                                   List<(string Name, string Stage)> sections,
                                   Dictionary<(string Operator, int Index), string> roles,
                                   Dictionary<string, TraceCompileDirection> directions,
                                   Dictionary<string, List<string>> properties,
                                   HashSet<string> lists,
                                   HashSet<string> detached,
                                   HashSet<string> containers,
                                   HashSet<(string Class, string Field)> containerFields,
                                   Dictionary<(string Class, string Field), string> nests,
                                   List<NameRule> names,
                                   List<FillRule> fills,
                                   List<NodeRule> nodes,
                                   Dictionary<TraceCompileNodeType, int> levels,
                                   Dictionary<TraceCompileNodeType, (string Field, string Label)> parents,
                                   HashSet<TraceCompileNodeType> execution,
                                   HashSet<string> embedded,
                                   Dictionary<string, (string Type, string Details)> types,
                                   Dictionary<string, string> variants,
                                   Dictionary<string, List<string>> values,
                                   BindingRule binding,
                                   Dictionary<TraceCompileNodeType, (string Title, string Detail)> texts,
                                   Dictionary<string, (string Title, string Detail)> classTexts)
    {
        StageType = stageType;

        LinkDepth = linkDepth;

        Shown = shown;

        Roots = roots;

        Used = used;

        Interfaces = interfaces;

        RunValues = runValues;

        Links = links;

        RowCalls = rowCalls;

        Headings = headings;

        Currents = currents;

        Owned = owned;

        Wrappers = wrappers;

        Folds = folds;

        Outputs = outputs;

        Panels = panels;

        Aligns = aligns;

        Stacks = stacks;

        FillValues = fillValues;

        References = references;

        Skipped = skipped;

        Replacements = replacements;

        ReplacedBy = replacements.ToDictionary(r => (r.Key.Class, r.Value), r => r.Key.Field);

        NameSources = nameSources;

        OwnerNames = ownerNames;

        Hidden = hidden;

        Tokens = tokens;

        Sections = sections;

        Roles = roles;

        Directions = directions;

        Properties = properties;

        Lists = lists;

        Detached = detached;

        Containers = containers;

        ContainerFields = containerFields;

        Nests = nests;

        Names = names;

        Fills = fills;

        Nodes = nodes;

        Levels = levels;

        Parents = parents;

        Execution = execution;

        Embedded = embedded;

        Types = types;

        Variants = variants;

        Values = values;

        Binding = binding;

        Texts = texts;

        ClassTexts = classTexts;
    }

    public static TraceCompileDefinition Default { get; } = ReadDefault();

    public string StageType { get; }

    public int LinkDepth { get; }

    public BindingRule Binding { get; }

    private List<NodeRule> Nodes { get; }

    private Dictionary<TraceCompileNodeType, int> Levels { get; }

    private Dictionary<TraceCompileNodeType, (string Field, string Label)> Parents { get; }

    private HashSet<TraceCompileNodeType> Execution { get; }

    private HashSet<string> Embedded { get; }

    private Dictionary<string, HashSet<TraceCompileNodeType>> Shown { get; }

    private Dictionary<string, HashSet<TraceCompileNodeType>> Roots { get; }

    private Dictionary<string, HashSet<TraceCompileNodeType>> Used { get; }

    private Dictionary<string, InterfaceRule> Interfaces { get; }

    private Dictionary<string, RunValuesRule> RunValues { get; }

    private HashSet<(string Class, string Field)> Links { get; }

    private List<GlobPattern> RowCalls { get; }

    private Dictionary<string, string[]> Headings { get; }

    private Dictionary<string, string> Currents { get; }

    private HashSet<(string Class, string Field)> Owned { get; }

    private HashSet<(string Class, string Field)> Wrappers { get; }

    private HashSet<(string Class, string Field)> Folds { get; }

    private Dictionary<string, List<OutputRule>> Outputs { get; }

    private Dictionary<(string Class, string Field), PanelRule> Panels { get; }

    private Dictionary<string, string> Aligns { get; }

    private Dictionary<string, string> Stacks { get; }

    private Dictionary<string, FillValuesRule> FillValues { get; }

    private Dictionary<string, List<ReferenceRule>> References { get; }

    private HashSet<(string Class, string Field, string? Stage)> Skipped { get; }

    private Dictionary<(string Class, string Field), string> Replacements { get; }

    private Dictionary<(string Class, string Field), string> ReplacedBy { get; }

    private Dictionary<string, string> NameSources { get; }

    private Dictionary<string, string[]> OwnerNames { get; }

    private HashSet<(string Stage, string Class)> Hidden { get; }

    private Dictionary<string, string> Tokens { get; }

    public IReadOnlyList<(string Name, string Stage)> Sections { get; }

    private Dictionary<(string Operator, int Index), string> Roles { get; }

    private Dictionary<string, TraceCompileDirection> Directions { get; }

    private Dictionary<string, List<string>> Properties { get; }

    private HashSet<string> Lists { get; }

    private HashSet<string> Detached { get; }

    private HashSet<string> Containers { get; }

    private HashSet<(string Class, string Field)> ContainerFields { get; }

    private Dictionary<(string Class, string Field), string> Nests { get; }

    public IReadOnlyList<NameRule> Names { get; }

    public IReadOnlyList<FillRule> Fills { get; }

    private Dictionary<string, (string Type, string Details)> Types { get; }

    private Dictionary<string, string> Variants { get; }

    private Dictionary<string, List<string>> Values { get; }

    private Dictionary<TraceCompileNodeType, (string Title, string Detail)> Texts { get; }

    private Dictionary<string, (string Title, string Detail)> ClassTexts { get; }

    private HashSet<string> ReferenceValues { get; init; } = [];

    private List<ArgumentsRule> Arguments { get; init; } = [];

    private Dictionary<string, string> Reads { get; init; } = [];

    private Dictionary<string, NodeRule?> Matches { get; } = new(StringComparer.Ordinal);

    public TraceCompileNodeType? GetNodeType(string? className) => className is null ? null : GetRule(className)?.Type;

    public int? GetLevel(TraceCompileNodeType type) => Levels.TryGetValue(type, out var level) ? level : null;

    public (string Field, string Label)? GetParent(TraceCompileNodeType type)
        => Parents.TryGetValue(type, out var parent) ? parent : null;

    public bool IsExecution(TraceCompileNodeType? type) => type is { } found && Execution.Contains(found);

    public bool IsEmbedded(IEnumerable<string> classNames) => classNames.Any(Embedded.Contains);

    public IEnumerable<string> GetProperties(IEnumerable<string> classNames)
        => classNames.Where(Properties.ContainsKey).SelectMany(c => Properties[c]).Distinct();

    public bool IsList(IEnumerable<string> classNames) => classNames.Any(Lists.Contains);

    public bool IsDetached(IEnumerable<string> classNames) => classNames.Any(Detached.Contains);

    public bool IsContainer(IEnumerable<string> classNames) => classNames.Any(Containers.Contains);

    public bool IsContainerField(IEnumerable<string> classNames, string field) => classNames.Any(c => ContainerFields.Contains((c, field)));

    public string? GetNest(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Nests.GetValueOrDefault((c, field))).FirstOrDefault(l => l is not null);

    public TraceCompileDirection GetDirection(string? stage)
        => stage is not null && Directions.TryGetValue(stage, out var direction) ? direction : TraceCompileDirection.TopDown;

    public bool IsShown(string? stage, TraceCompileNodeType type)
        => stage is null || !Shown.TryGetValue(stage, out var types) || types.Contains(type);

    public bool IsRoot(string? stage, TraceCompileNodeType type)
        => stage is null || type == TraceCompileNodeType.Stage || !Roots.TryGetValue(stage, out var types) || types.Contains(type);

    public bool IsUsedOnly(string? stage, TraceCompileNodeType type)
        => stage is not null && Used.TryGetValue(stage, out var types) && types.Contains(type);

    public string? GetRole(IEnumerable<string> operatorClasses, int index)
        => operatorClasses.Select(c => Roles.GetValueOrDefault((c, index))).FirstOrDefault(r => r is not null);

    public InterfaceRule? GetInterface(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Interfaces.ContainsKey) is { } className ? Interfaces[className] : null;

    public RunValuesRule? GetRunValues(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(RunValues.ContainsKey) is { } className ? RunValues[className] : null;

    public bool IsLinkOnly(IEnumerable<string> classNames, string field) => classNames.Any(c => Links.Contains((c, field)));

    public bool IsRowCall(string symbol) => RowCalls.Exists(p => p.Matches(symbol));

    public string? GetCurrentField(IEnumerable<string> classNames) => Find(Currents, classNames);

    public bool IsOwned(IEnumerable<string> classNames, string field) => classNames.Any(c => Owned.Contains((c, field)));

    public bool IsWrapper(IEnumerable<string> classNames, string field) => classNames.Any(c => Wrappers.Contains((c, field)));

    public bool IsFolded(IEnumerable<string> classNames, string field) => classNames.Any(c => Folds.Contains((c, field)));

    public string? GetAlign(IEnumerable<string> classNames) => Find(Aligns, classNames);

    public string? GetStackField(IEnumerable<string> classNames) => Find(Stacks, classNames);

    public FillValuesRule? GetFillValues(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(FillValues.ContainsKey) is { } className ? FillValues[className] : null;

    public bool IsReferenceValue(IEnumerable<string> classNames) => classNames.Any(ReferenceValues.Contains);

    public IReadOnlyList<string>? GetArguments(string? handler)
        => handler is null ? null : Arguments.Find(a => a.Function.Matches(handler))?.Names;

    public string? GetRead(IEnumerable<string> classNames) => Find(Reads, classNames);

    public PanelRule? GetPanel(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Panels.GetValueOrDefault((c, field))).FirstOrDefault(p => p is not null);

    public IReadOnlyList<OutputRule> GetOutputs(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Outputs.ContainsKey) is { } className ? Outputs[className] : [];

    public IReadOnlyList<string> GetHeadings(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Headings.ContainsKey) is { } className ? Headings[className] : [];

    public bool IsSkipped(string? stage, IEnumerable<string> classNames, string field)
        => classNames.Any(c => Skipped.Contains((c, field, null)) || stage is not null && Skipped.Contains((c, field, stage)));

    public string? GetReplaced(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Replacements.GetValueOrDefault((c, field))).FirstOrDefault(r => r is not null);

    public string? GetReplacement(IEnumerable<string> classNames, string replaced)
        => classNames.Select(c => ReplacedBy.GetValueOrDefault((c, replaced))).FirstOrDefault(f => f is not null);

    public string? GetNameSource(IEnumerable<string> classNames) => Find(NameSources, classNames);

    public IReadOnlyList<string>? GetOwnerName(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(OwnerNames.ContainsKey) is { } className ? OwnerNames[className] : null;

    public bool IsHidden(string? stage, IEnumerable<string> classNames)
        => stage is not null && classNames.Any(c => Hidden.Contains((stage, c)));

    public string? GetTokensTitle(string? stage) => stage is not null && Tokens.TryGetValue(stage, out var title) ? title : null;

    public IReadOnlyList<ReferenceRule> GetReferences(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(References.ContainsKey) is { } className ? References[className] : [];

    public string? GetNamingField(TraceCompileNodeType type) => Nodes.Find(n => n.Type == type && n.NamingField is not null)?.NamingField;

    public (string Type, string Details)? GetTypeFields(IEnumerable<string> classNames)
        => classNames.Where(Types.ContainsKey).Select(c => ((string, string)?)Types[c]).FirstOrDefault();

    public string? GetVariantField(IEnumerable<string> classNames) => Find(Variants, classNames);

    public IEnumerable<string> GetValueFields(IEnumerable<string> classNames) => GetValues(classNames).Where(v => !IsTemplate(v));

    public string? GetValueText(IEnumerable<string> classNames, Func<string, string?> getKey)
        => GetValues(classNames).Where(IsTemplate).Select(t => Format(t, getKey)).FirstOrDefault(t => t.Length > 0);

    public (string Title, string Detail) GetText(TraceCompileNodeType type, IEnumerable<string> classNames)
        => type is TraceCompileNodeType.LinkedObject or TraceCompileNodeType.EmbeddedObject
           && classNames.FirstOrDefault(ClassTexts.ContainsKey) is { } className
            ? ClassTexts[className]
            : Texts.GetValueOrDefault(type, (string.Empty, string.Empty));

    public static string Format(string template, Func<string, string?> getKey)
    {
        var parts = new List<string>();

        foreach (var part in template.Split(PartSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (FormatPart(part, getKey) is { } text)
            {
                parts.Add(text);
            }
        }

        return string.Join(DetailSeparator, parts);
    }

    internal static TraceCompileDefinition Read(TextReader reader)
    {
        var nodes = new List<NodeRule>();

        var levels = new Dictionary<TraceCompileNodeType, int>();

        var parents = new Dictionary<TraceCompileNodeType, (string Field, string Label)>();

        var execution = new HashSet<TraceCompileNodeType>();

        var classTexts = new Dictionary<string, (string Title, string Detail)>(StringComparer.Ordinal);

        int? linkDepth = null;

        var shown = new Dictionary<string, HashSet<TraceCompileNodeType>>(StringComparer.Ordinal);

        var roots = new Dictionary<string, HashSet<TraceCompileNodeType>>(StringComparer.Ordinal);

        var used = new Dictionary<string, HashSet<TraceCompileNodeType>>(StringComparer.Ordinal);

        var interfaces = new Dictionary<string, InterfaceRule>(StringComparer.Ordinal);

        var runValues = new Dictionary<string, RunValuesRule>(StringComparer.Ordinal);

        var links = new HashSet<(string Class, string Field)>();

        var rowCalls = new List<GlobPattern>();

        var headings = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var currents = new Dictionary<string, string>(StringComparer.Ordinal);

        var owned = new HashSet<(string Class, string Field)>();

        var wrappers = new HashSet<(string Class, string Field)>();

        var folds = new HashSet<(string Class, string Field)>();

        var outputs = new Dictionary<string, List<OutputRule>>(StringComparer.Ordinal);

        var panels = new Dictionary<(string Class, string Field), PanelRule>();

        var aligns = new Dictionary<string, string>(StringComparer.Ordinal);

        var stacks = new Dictionary<string, string>(StringComparer.Ordinal);

        var fillValues = new Dictionary<string, FillValuesRule>(StringComparer.Ordinal);

        var references = new Dictionary<string, List<ReferenceRule>>(StringComparer.Ordinal);

        var skipped = new HashSet<(string Class, string Field, string? Stage)>();

        var replacements = new Dictionary<(string Class, string Field), string>();

        var nameSources = new Dictionary<string, string>(StringComparer.Ordinal);

        var ownerNames = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var hidden = new HashSet<(string Stage, string Class)>();

        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);

        var sections = new List<(string Name, string Stage)>();

        var roles = new Dictionary<(string Operator, int Index), string>();

        var directions = new Dictionary<string, TraceCompileDirection>(StringComparer.Ordinal);

        var properties = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        var lists = new HashSet<string>(StringComparer.Ordinal);

        var detached = new HashSet<string>(StringComparer.Ordinal);

        var containers = new HashSet<string>(StringComparer.Ordinal);

        var containerFields = new HashSet<(string Class, string Field)>();

        var nests = new Dictionary<(string Class, string Field), string>();

        var names = new List<NameRule>();

        var fills = new List<FillRule>();

        var types = new Dictionary<string, (string Type, string Details)>(StringComparer.Ordinal);

        var variants = new Dictionary<string, string>(StringComparer.Ordinal);

        var values = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        var embedded = new HashSet<string>(StringComparer.Ordinal);

        var texts = new Dictionary<TraceCompileNodeType, (string Title, string Detail)>();

        var referenceValues = new HashSet<string>(StringComparer.Ordinal);

        var arguments = new List<ArgumentsRule>();

        var reads = new Dictionary<string, string>(StringComparer.Ordinal);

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

                case LinkDepthKey when columns.Length == KeyColumnCount:
                    linkDepth = int.Parse(columns[1], CultureInfo.InvariantCulture);
                    break;

                case ParentKey when columns.Length == ParentColumnCount:
                    parents[ReadType(line, columns[1]) ?? throw Refuse(line)] = (columns[2], columns[3]);
                    break;

                case ExecutionKey when columns.Length == KeyColumnCount:
                    execution.Add(ReadType(line, columns[1]) ?? throw Refuse(line));
                    break;

                case EmbedKey when columns.Length == KeyColumnCount:
                    embedded.Add(columns[1]);
                    break;

                case ShowKey when columns.Length == StageRuleColumnCount:
                    AddStageRule(shown, columns[1], ReadType(line, columns[2]) ?? throw Refuse(line));
                    break;

                case RootKey when columns.Length == StageRuleColumnCount:
                    AddStageRule(roots, columns[1], ReadType(line, columns[2]) ?? throw Refuse(line));
                    break;

                case UsedKey when columns.Length == StageRuleColumnCount:
                    AddStageRule(used, columns[1], ReadType(line, columns[2]) ?? throw Refuse(line));
                    break;

                case InterfaceKey when columns.Length == InterfaceColumnCount:
                    interfaces[columns[1]] = new InterfaceRule(columns[2], columns[3], columns[4], columns[5]);
                    break;

                case RunValuesKey when columns.Length == RunValuesColumnCount:
                    runValues[columns[1]] = new RunValuesRule(columns[2], columns[3], columns[4]);
                    break;

                case LinkKey when columns.Length == FieldColumnCount:
                    links.Add((columns[1], columns[2]));
                    break;

                case FirstRowKey when columns.Length == KeyColumnCount:
                    rowCalls.Add(GlobPattern.Parse(columns[1]));
                    break;

                case HeadingsKey when columns.Length is HeadingsColumnCount or HeadingsColumnCount + 1:
                    headings[columns[1]] = [.. columns.Skip(2)];
                    break;

                case CurrentKey when columns.Length == FieldColumnCount:
                    currents[columns[1]] = columns[2];
                    break;

                case OwnKey when columns.Length == FieldColumnCount:
                    owned.Add((columns[1], columns[2]));
                    break;

                case WrapperKey when columns.Length == FieldColumnCount:
                    wrappers.Add((columns[1], columns[2]));
                    break;

                case FoldKey when columns.Length == FieldColumnCount:
                    folds.Add((columns[1], columns[2]));
                    break;

                case AlignKey when columns.Length == FieldColumnCount:
                    aligns[columns[1]] = columns[2];
                    break;

                case StackKey when columns.Length == FieldColumnCount:
                    stacks[columns[1]] = columns[2];
                    break;

                case FillValuesKey when columns.Length == FillValuesColumnCount:
                    fillValues[columns[1]] = new FillValuesRule(columns[2], Convert.ToInt32(columns[3], 16));
                    break;

                case PanelKey when columns.Length == PanelColumnCount:
                    panels[(columns[1], columns[2])] = new PanelRule(columns[3], columns[4]);
                    break;

                case OutputKey when columns.Length == OutputColumnCount:
                    outputs.TryAdd(columns[1], []);

                    outputs[columns[1]].Add(new OutputRule(columns[2], GlobPattern.Parse(columns[3])));
                    break;

                case SkipKey when columns.Length is StageRuleColumnCount or SkipStageColumnCount:
                    skipped.Add((columns[1], columns[2], columns.Length == SkipStageColumnCount ? columns[3] : null));
                    break;

                case NameFromKey when columns.Length == StageRuleColumnCount:
                    nameSources[columns[1]] = columns[2];
                    break;

                case OwnerNameKey when columns.Length == FieldColumnCount:
                    ownerNames[columns[1]] = columns[2].Split(PathSeparator);
                    break;

                case HideKey when columns.Length == StageRuleColumnCount:
                    hidden.Add((columns[1], columns[2]));
                    break;

                case RoleKey when columns.Length == RoleColumnCount:
                    roles[(columns[1], int.Parse(columns[2], CultureInfo.InvariantCulture))] = columns[3];
                    break;

                case PropertyKey when columns.Length is FieldColumnCount or ReplacingPropertyColumnCount:
                    properties.TryAdd(columns[1], []);

                    properties[columns[1]].Add(columns[2]);

                    if (columns.Length == ReplacingPropertyColumnCount)
                    {
                        replacements[(columns[1], columns[2])] = columns[3];
                    }

                    break;

                case ListKey when columns.Length == KeyColumnCount:
                    lists.Add(columns[1]);
                    break;

                case DetachKey when columns.Length == KeyColumnCount:
                    detached.Add(columns[1]);
                    break;

                case ContainerKey when columns.Length == KeyColumnCount:
                    containers.Add(columns[1]);
                    break;

                case ContainerFieldKey when columns.Length == FieldColumnCount:
                    containerFields.Add((columns[1], columns[2]));
                    break;

                case NestKey when columns.Length == NestColumnCount:
                    nests[(columns[1], columns[2])] = columns[3];
                    break;

                case DirectionKey when columns.Length == StageRuleColumnCount:
                    directions[columns[1]] = ReadDirection(line, columns[2]);
                    break;

                case SectionKey when columns.Length == StageRuleColumnCount:
                    sections.Add((columns[1], columns[2]));
                    break;

                case TokensKey when columns.Length == StageRuleColumnCount:
                    tokens[columns[1]] = columns[2];
                    break;

                case NameKey when columns.Length == NameColumnCount:
                    names.Add(new NameRule(GlobPattern.Parse(columns[1]),
                                           int.Parse(columns[2], CultureInfo.InvariantCulture),
                                           int.Parse(columns[3], CultureInfo.InvariantCulture)));
                    break;

                case FillKey when columns.Length == FillColumnCount:
                    fills.Add(new FillRule(GlobPattern.Parse(columns[1]),
                                           int.Parse(columns[2], CultureInfo.InvariantCulture),
                                           int.Parse(columns[3], CultureInfo.InvariantCulture)));
                    break;

                case ReferenceKey when columns.Length == ReferenceColumnCount && columns[6] is AllIndex or RemainingIndex:
                    references.TryAdd(columns[1], []);

                    references[columns[1]].Add(new ReferenceRule(columns[2],
                                                                 columns[3],
                                                                 columns[4],
                                                                 GlobPattern.Parse(columns[5]),
                                                                 columns[6] == RemainingIndex));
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
                    values.TryAdd(columns[1], []);

                    values[columns[1]].Add(columns[2]);
                    break;

                case BindingKey when columns.Length == BindingColumnCount:
                    binding = new BindingRule(GlobPattern.Parse(columns[1]),
                                              int.Parse(columns[2], CultureInfo.InvariantCulture),
                                              columns[3],
                                              columns[4],
                                              columns[5],
                                              columns[6]);
                    break;

                case TextKey when columns.Length == TextColumnCount:
                    texts[ReadType(line, columns[1]) ?? throw Refuse(line)] = (columns[2], columns[3]);
                    break;

                case ClassTextKey when columns.Length == TextColumnCount:
                    classTexts[columns[1]] = (columns[2], columns[3]);
                    break;

                case ReferenceValueKey when columns.Length == KeyColumnCount:
                    referenceValues.Add(columns[1]);
                    break;

                case ArgumentsKey when columns.Length == FieldColumnCount:
                    arguments.Add(new ArgumentsRule(GlobPattern.Parse(columns[1]),
                                                    columns[2].Split(PartSeparator, StringSplitOptions.TrimEntries)));
                    break;

                case ReadKey when columns.Length == FieldColumnCount:
                    reads[columns[1]] = columns[2];
                    break;

                default:
                    throw Refuse(line);
            }
        }

        return new TraceCompileDefinition(stageType ?? throw Refuse(StagesKey),
                                          linkDepth ?? throw Refuse(LinkDepthKey),
                                          shown,
                                          roots,
                                          used,
                                          interfaces,
                                          runValues,
                                          links,
                                          rowCalls,
                                          headings,
                                          currents,
                                          owned,
                                          wrappers,
                                          folds,
                                          outputs,
                                          panels,
                                          aligns,
                                          stacks,
                                          fillValues,
                                          references,
                                          skipped,
                                          replacements,
                                          nameSources,
                                          ownerNames,
                                          hidden,
                                          tokens,
                                          sections,
                                          roles,
                                          directions,
                                          properties,
                                          lists,
                                          detached,
                                          containers,
                                          containerFields,
                                          nests,
                                          names,
                                          fills,
                                          nodes,
                                          levels,
                                          parents,
                                          execution,
                                          embedded,
                                          types,
                                          variants,
                                          values,
                                          binding ?? throw Refuse(BindingKey),
                                          texts,
                                          classTexts)
        {
            ReferenceValues = referenceValues,
            Arguments = arguments,
            Reads = reads
        };
    }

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

    private static void AddStageRule(Dictionary<string, HashSet<TraceCompileNodeType>> rules, string stage, TraceCompileNodeType type)
    {
        rules.TryAdd(stage, []);

        rules[stage].Add(type);
    }

    private static string? GetPart(string key, Func<string, string?> getKey)
        => key.Length > 1 && key[0] == LiteralMark && key[^1] == LiteralMark ? key[1..^1] : getKey(key);

    private IEnumerable<string> GetValues(IEnumerable<string> classNames)
        => classNames.Where(Values.ContainsKey).SelectMany(c => Values[c]);

    private static bool IsTemplate(string text) => text.Contains(PlaceholderStart);

    private static TraceCompileNodeType? ReadType(string line, string text)
        => text.Length == 0
            ? null
            : Enum.TryParse<TraceCompileNodeType>(text.Replace(WordSeparator, string.Empty, StringComparison.Ordinal), out var type)
                ? type
                : throw Refuse(line);

    private static TraceCompileDirection ReadDirection(string line, string text)
        => Enum.TryParse<TraceCompileDirection>(text.Replace(WordSeparator, string.Empty, StringComparison.Ordinal), out var direction)
            ? direction
            : throw Refuse(line);

    private static string? GetOptional(string text) => text.Length == 0 ? null : text;

    private static InvalidDataException Refuse(string line)
        => new($"{DefinitionFile.GetFileName(TreeKind)} has a line it cannot read: {line}");

    private static TraceCompileDefinition ReadDefault()
    {
        using var reader = DefinitionFile.Open(TreeKind);

        return Read(reader);
    }

    private static string? FormatPart(string part, Func<string, string?> getKey)
    {
        var isComplete = true;

        var text = Token().Replace(part, m =>
        {
            if (m.Groups[OptionalGroup].Success)
            {
                return FormatPart(m.Groups[OptionalGroup].Value, k => getKey(k) is { } v && !IsZeroOrLess(v) ? v : null) ?? string.Empty;
            }

            if (m.Groups[KeyGroup].Value is [AbsentMark, .. var absent])
            {
                isComplete &= getKey(absent.Trim()) is not { Length: > 0 };

                return string.Empty;
            }

            var value = m.Groups[KeyGroup].Value.Split(AlternativeSeparator)
                                                .Select(k => GetPart(k.Trim(), getKey))
                                                .FirstOrDefault(v => v is { Length: > 0 });

            isComplete &= value is not null;

            return value ?? string.Empty;
        });

        return isComplete ? text : null;
    }

    private static bool IsZeroOrLess(string value)
        => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number <= 0;

    [GeneratedRegex(@"\[([^\]]*)\]|\{([^}]+)\}")]
    private static partial Regex Token();

    internal sealed record NodeRule(GlobPattern Class, TraceCompileNodeType? Type, string? NamingField);

    internal sealed record InterfaceRule(string OwnerClass, string OffsetClass, string OffsetField, string Label);

    internal sealed record RunValuesRule(string ProgramField, string ValuesField, string OperandsField);

    internal sealed record NameRule(GlobPattern Function, int ObjectSlot, int NameSlot);

    internal sealed record FillRule(GlobPattern Function, int ObjectSlot, int TargetSlot);

    internal sealed record OutputRule(string Field, GlobPattern Condition);

    internal sealed record PanelRule(string Name, string EndField);

    internal sealed record FillValuesRule(string TypeField, int Stride);

    internal sealed record ArgumentsRule(GlobPattern Function, string[] Names);

    internal sealed record ReferenceRule(string Field, string ArrayField, string ConditionField, GlobPattern Condition, bool IsRemaining);

    internal sealed record BindingRule(GlobPattern Function,
                                       int ThisSlot,
                                       string ThisClass,
                                       string ThisField,
                                       string ReferenceClass,
                                       string Field);
}
