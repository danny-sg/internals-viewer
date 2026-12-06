using System.Globalization;
using System.Text.RegularExpressions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Symbols.Categories;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

internal sealed partial class TraceCompileDefinition
{
    private const string TreeFileType = "CompilationTree";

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


    private const string HeadingsKey = "Headings";

    private const string CurrentKey = "Current";

    private const string OwnKey = "Own";

    private const string CollapseKey = "Collapse";

    private const string OptionalKey = "Optional";

    private const string NoRowKey = "No Row";

    private const string InputKey = "Input";

    private const string RightKey = "Right";

    private const string NoFillLineKey = "No Fill Line";

    private const string ObjectLinkKey = "Object Link";

    private const string OriginKey = "Origin";

    private const string BottomRightKey = "Bottom Right";

    private const string OutputKey = "Output";

    private const string PanelKey = "Panel";

    private const string AlignKey = "Align";

    private const string FillValuesKey = "Fill Values";

    private const string FieldKey = "Field";

    private const string FillWriterKey = "Fill Writer";

    private const int HeadingsColumnCount = 4;

    private const int TextHeadingsColumnCount = 6;

    private const int FillValuesColumnCount = 4;

    private const int DetailedFillValuesColumnCount = 5;

    private const int FieldRuleColumnCount = 4;

    private const int FillWriterColumnCount = 5;

    private const string InsideFillKey = "Fill Inside";

    private const int InsideFillColumnCount = 5;

    private const int LabelledInsideFillColumnCount = 6;

    private const char RuleValueSeparator = ':';

    private const string ReferenceKey = "Reference";

    private const string SkipKey = "Skip";

    private const string HideKey = "Hide";

    private const string TokensKey = "Tokens";

    private const string StartKey = "Start";

    private const string SectionKey = "Section";

    private const string RoleKey = "Role";

    private const string DirectionKey = "Direction";

    private const string PropertyKey = "Property";

    private const string ListKey = "List";

    private const string StackKey = "Stack";

    private const string StepKey = "Step";

    private const string OnKey = "On";

    private const string ListedFieldsKey = "Listed Fields";

    private const string EvaluationStackKey = "Evaluation Stack";

    private const int EvaluationStackColumnCount = 5;

    private const int ThirdHeading = 2;

    private const int OptionalGroup = 1;

    private const int KeyGroup = 2;

    private const string DetachKey = "Detach";

    private const string HoldsKey = "Holds";

    private const string SendsToKey = "Sends To";

    private const string ContainerKey = "Container";

    private const int StyledContainerColumnCount = 5;

    private const char ColourMark = '#';

    private const int ColourDigitCount = 6;

    private const string NestKey = "Nest";

    private const int RoleColumnCount = 4;

    private const string NameKey = "Name";

    private const int NameColumnCount = 4;

    private const string FillKey = "Fill";

    private const int FillColumnCount = 4;

    private const int LabelledFillColumnCount = 5;

    private const string NoFillKey = "No Fill";

    private const int NoFillColumnCount = 3;

    private const string NameFromKey = "Name From";

    private const string OwnerNameKey = "Owner Name";

    private const string ValueFromKey = "Value From";

    private const char PathSeparator = '.';

    private const string TypeKey = "Type";

    private const string VariantKey = "Variant";

    private const string ValueKey = "Value";

    private const string BindingKey = "Binding";

    private const string TextKey = "Text";

    private const string ClassTextKey = "Class Text";

    private const string ReferenceValueKey = "Reference Value";

    private const string LoadedValueKey = "Loaded Value";

    private const string CachedValueKey = "Cached Value";

    private const string ArgumentsKey = "Arguments";

    private const string ReadKey = "Read";

    private const string WrittenByKey = "Written By";

    private const string HoBtNameKey = "HoBt Name";

    private const string ObjectNameKey = "Object Name";

    private const string ColumnNameKey = "Column Name";

    private const string SameColumnKey = "Same Column";

    private const string HashTableKey = "Hash Table";

    private const string SortTableKey = "Sort Table";

    private const string SortInsertKey = "Sort Insert";

    private const string NamedValueKey = "Named Value";

    private const string PathKey = "Path";

    private const string IdleKey = "Idle";

    private const string RecordKey = "Record";

    private const string HashRowKey = "Hash Row";

    private const string JumpKey = "Jump";

    private const string MatchKey = "Match";

    private const string NoResultKey = "No Result";

    private const int StagesColumnCount = 2;

    private const int KeyColumnCount = 2;

    private const int ParentColumnCount = 4;

    private const int StageRuleColumnCount = 3;

    private const int InterfaceColumnCount = 6;

    private const int RunValuesColumnCount = 5;

    private const int DirectRunValuesColumnCount = 6;

    private const int ReferenceColumnCount = 7;

    private const int MarkedReferenceColumnCount = 8;

    private const int JumpColumnCount = 6;

    private const int MatchColumnCount = 6;

    private const int NoResultColumnCount = 4;

    private const int PathColumnCount = 5;

    private const int CachedValueColumnCount = 5;

    private const int ColumnNameColumnCount = 5;

    private const int SlotRecordColumnCount = 4;

    private const string AllIndex = "All";

    private const string RemainingIndex = "Remaining";

    private const char LiteralMark = '\'';

    private const char AbsentMark = '!';

    private const int NodeColumnCount = 4;

    private const int LevelColumnCount = 3;

    private const int TypeColumnCount = 4;

    private const int FieldColumnCount = 3;

    private const int BindingColumnCount = 7;

    private const int TextColumnCount = 4;

    private const string WordSeparator = " ";

    private const char PartSeparator = ',';

    private const char AlternativeSeparator = '?';

    private const char PlaceholderStart = '{';

    private const string DetailSeparator = " · ";

    private static readonly (string Title, string Detail) DefaultText = ("{Name}", "{Value?Field}");

    private TraceCompileDefinition(string stageType,
                                   int linkDepth,
                                   Dictionary<string, HashSet<TraceCompileNodeType>> shown,
                                   Dictionary<string, HashSet<TraceCompileNodeType>> roots,
                                   Dictionary<string, HashSet<TraceCompileNodeType>> used,
                                   Dictionary<string, InterfaceRule> interfaces,
                                   Dictionary<string, RunValuesRule> runValues,
                                   HashSet<(string Class, string Field)> links,
                                   Dictionary<string, string[]> headings,
                                   Dictionary<string, string> currents,
                                   HashSet<(string Class, string Field)> owned,
                                   HashSet<(string Class, string Field)> collapsedFields,
                                   HashSet<(string Class, string Field)> optionalFields,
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
                                   Dictionary<string, string[]> valuePaths,
                                   HashSet<(string Stage, string Class)> hidden,
                                   Dictionary<string, string> tokens,
                                   Dictionary<string, TraceCompileNodeType> starts,
                                   List<(string Name, string Stage)> sections,
                                   Dictionary<(string Operator, int Index), string> roles,
                                   Dictionary<string, TraceCompileDirection> directions,
                                   Dictionary<string, List<string>> properties,
                                   HashSet<string> lists,
                                   HashSet<string> detached,
                                   HashSet<string> holders,
                                   Dictionary<string, ContainerRule> containers,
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

        Headings = headings;

        Currents = currents;

        Owned = owned;

        CollapsedFields = collapsedFields;

        OptionalFields = optionalFields;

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

        ValuePaths = valuePaths;

        Hidden = hidden;

        Tokens = tokens;

        Starts = starts;

        Sections = sections;

        Roles = roles;

        Directions = directions;

        Properties = properties;

        Lists = lists;

        Detached = detached;

        Holders = holders;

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

    public static TraceCompileDefinition Default => DefaultLazy.Value;

    public string StageType { get; }

    public int LinkDepth { get; }

    public BindingRule Binding { get; }

    private static Lazy<TraceCompileDefinition> DefaultLazy { get; } = new(ReadDefault);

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

    private Dictionary<string, string[]> Headings { get; }

    private Dictionary<string, string> Currents { get; }

    private HashSet<(string Class, string Field)> Owned { get; }

    private HashSet<(string Class, string Field)> CollapsedFields { get; }

    private HashSet<(string Class, string Field)> OptionalFields { get; }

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

    private Dictionary<string, string[]> ValuePaths { get; }

    private HashSet<(string Stage, string Class)> Hidden { get; }

    private Dictionary<string, string> Tokens { get; }

    private Dictionary<string, TraceCompileNodeType> Starts { get; }

    public IReadOnlyList<(string Name, string Stage)> Sections { get; }

    private Dictionary<(string Operator, int Index), string> Roles { get; }

    private Dictionary<string, TraceCompileDirection> Directions { get; }

    private Dictionary<string, List<string>> Properties { get; }

    private HashSet<string> Lists { get; }

    private HashSet<string> Detached { get; }

    private HashSet<string> Holders { get; }

    private Dictionary<string, ContainerRule> Containers { get; }

    private HashSet<(string Class, string Field)> ContainerFields { get; }

    private Dictionary<(string Class, string Field), string> Nests { get; }

    public IReadOnlyList<NameRule> Names { get; }

    public IReadOnlyList<FillRule> Fills { get; }

    public IReadOnlyList<FillWriterRule> FillWriters { get; private init; } = [];

    public IReadOnlyList<InsideFillRule> InsideFills { get; private init; } = [];

    public List<PathRule> Paths { get; private init; } = [];

    private Dictionary<string, (string Type, string Details)> Types { get; }

    private Dictionary<string, string> Variants { get; }

    private Dictionary<string, List<string>> Values { get; }

    private Dictionary<TraceCompileNodeType, (string Title, string Detail)> Texts { get; }

    private Dictionary<string, (string Title, string Detail)> ClassTexts { get; }

    private HashSet<string> ReferenceValues { get; init; } = [];

    private HashSet<string> LoadedValues { get; init; } = [];

    private Dictionary<string, CachedValueRule> CachedValues { get; init; } = [];

    private List<ArgumentsRule> Arguments { get; init; } = [];

    private Dictionary<string, string> Reads { get; init; } = [];

    private Dictionary<string, string> Writers { get; init; } = [];

    private HashSet<string> OwnedClasses { get; init; } = [];

    private Dictionary<string, string> HoBtNames { get; init; } = [];

    private Dictionary<string, string> ObjectNames { get; init; } = [];

    private Dictionary<string, ColumnNameRule> ColumnNames { get; init; } = [];

    private Dictionary<string, ColumnNameRule> SameColumns { get; init; } = [];

    private HashSet<string> HashTables { get; init; } = [];

    private HashSet<string> SortTables { get; init; } = [];

    private HashSet<string> SortInserts { get; init; } = [];

    private HashSet<string> NamedValues { get; init; } = [];

    private Dictionary<string, RecordRule> Records { get; init; } = [];

    private Dictionary<string, string> HashRows { get; init; } = [];

    private Dictionary<string, List<JumpRule>> Jumps { get; init; } = [];

    private Dictionary<string, List<MatchRule>> MatchRules { get; init; } = [];

    private Dictionary<string, List<NoResultRule>> NoResults { get; init; } = [];

    private List<NoFillRule> NoFills { get; init; } = [];

    private HashSet<(string Class, string Field, string? Stage)> UsedFields { get; init; } = [];

    private Dictionary<string, string?> SendsTo { get; init; } = [];

    private HashSet<(string Class, string Field)> NoRowFields { get; init; } = [];

    private HashSet<(string Class, string Field)> InputFields { get; init; } = [];

    private HashSet<(string Class, string Field)> RightFields { get; init; } = [];

    private HashSet<(string Class, string Field)> NoFillLineFields { get; init; } = [];

    private HashSet<(string Class, string Field)> EmbeddedFields { get; init; } = [];

    private HashSet<(string Class, string Field)> ObjectLinkFields { get; init; } = [];

    private HashSet<(string Class, string Field)> OriginFields { get; init; } = [];

    private HashSet<(string Class, string Field)> BottomRightFields { get; init; } = [];

    private Dictionary<(string Class, string Field), string> IdleFields { get; init; } = [];

    private Dictionary<string, StepRule> Steps { get; init; } = [];

    private Dictionary<string, string> CurrentLists { get; init; } = [];

    private HashSet<string> ListedStages { get; init; } = [];

    private HashSet<(string Class, string Field)> NamedFields { get; init; } = [];

    private Dictionary<string, EvaluationStackRule> EvaluationStacks { get; init; } = [];

    private Dictionary<string, string> HeadingTexts { get; init; } = [];

    private Dictionary<string, NodeRule?> Matches { get; } = new(StringComparer.Ordinal);

    public TraceCompileNodeType? GetNodeType(string? className) => className is null ? null : GetRule(className)?.Type;

    public int? GetLevel(TraceCompileNodeType type) => Levels.TryGetValue(type, out var level) ? level : null;

    public (string Field, string Label)? GetParent(TraceCompileNodeType type)
        => Parents.TryGetValue(type, out var parent) ? parent : null;

    public bool IsExecution(TraceCompileNodeType? type) => type is { } found && Execution.Contains(found);

    public bool IsEmbedded(IEnumerable<string> classNames) => classNames.Any(Embedded.Contains);

    public bool IsEmbedded(IEnumerable<string> classNames, string field) => classNames.Any(c => EmbeddedFields.Contains((c, field)));

    public IEnumerable<string> GetProperties(IEnumerable<string> classNames)
        => classNames.Where(Properties.ContainsKey).SelectMany(c => Properties[c]).Distinct();

    public bool IsList(IEnumerable<string> classNames) => classNames.Any(Lists.Contains);

    public bool IsDetached(IEnumerable<string> classNames) => classNames.Any(Detached.Contains);

    public bool IsHolder(IEnumerable<string> classNames) => classNames.Any(Holders.Contains);

    public bool IsContainer(IEnumerable<string> classNames) => classNames.Any(Containers.ContainsKey);

    public ContainerRule? GetContainer(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Containers.ContainsKey) is { } className ? Containers[className] : null;

    public bool IsContainerField(IEnumerable<string> classNames, string field) => classNames.Any(c => ContainerFields.Contains((c, field)));

    public string? GetNest(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Nests.GetValueOrDefault((c, field))).FirstOrDefault(l => l is not null);

    public TraceCompileDirection GetDirection(string? stage)
        => stage is not null && Directions.TryGetValue(stage, out var direction) ? direction : TraceCompileDirection.TopDown;

    public bool IsShown(string? stage, TraceCompileNodeType type)
        => stage is null || !Shown.TryGetValue(stage, out var types) || types.Contains(type);

    public bool IsHiddenType(string? stage, string? className)
        => GetNodeType(className) is { } type and not (TraceCompileNodeType.Memo or TraceCompileNodeType.Group) && !IsShown(stage, type);

    public bool IsRoot(string? stage, TraceCompileNodeType type)
        => stage is null || type == TraceCompileNodeType.Stage || !Roots.TryGetValue(stage, out var types) || types.Contains(type);

    public bool IsUsedOnly(string? stage, TraceCompileNodeType type)
        => stage is not null && Used.TryGetValue(stage, out var types) && types.Contains(type);

    public string? GetRole(IEnumerable<string> operatorClasses, int index)
        => operatorClasses.Select(c => Roles.GetValueOrDefault((c, index))).FirstOrDefault(r => r is not null);

    public InterfaceRule? GetInterface(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Interfaces.ContainsKey) is { } className ? Interfaces[className] : null;

    public IEnumerable<InterfaceRule> GetInterfaceRules() => Interfaces.Values;

    public RunValuesRule? GetRunValues(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(RunValues.ContainsKey) is { } className ? RunValues[className] : null;

    public bool IsLinkOnly(IEnumerable<string> classNames, string field) => classNames.Any(c => Links.Contains((c, field)));

    public string? GetCurrentField(IEnumerable<string> classNames) => Find(Currents, classNames);

    public string? GetCurrentList(IEnumerable<string> classNames) => Find(CurrentLists, classNames);

    public bool IsOwned(IEnumerable<string> classNames, string field) => classNames.Any(c => Owned.Contains((c, field)));

    public bool IsOwned(IEnumerable<string> classNames) => classNames.Any(OwnedClasses.Contains);

    public bool IsCollapsed(IEnumerable<string> classNames, string field) => classNames.Any(c => CollapsedFields.Contains((c, field)));

    public bool IsOptional(IEnumerable<string> classNames, string field) => classNames.Any(c => OptionalFields.Contains((c, field)));

    public string? GetAlign(IEnumerable<string> classNames) => Find(Aligns, classNames);

    public string? GetStackField(IEnumerable<string> classNames) => Find(Stacks, classNames);

    public StepRule? GetStep(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Steps.ContainsKey) is { } className ? Steps[className] : null;

    public EvaluationStackRule? GetEvaluationStack(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(EvaluationStacks.ContainsKey) is { } className ? EvaluationStacks[className] : null;

    public bool IsEvaluationStack(IEnumerable<string> classNames, string field) => GetEvaluationStack(classNames)?.StackField == field;

    public bool IsStartedOff(string? stage, IEnumerable<string> classNames, string field)
        => stage is not null && ListedStages.Contains(stage) && !classNames.Any(c => NamedFields.Contains((c, field)));

    public FillValuesRule? GetFillValues(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(FillValues.ContainsKey) is { } className ? FillValues[className] : null;

    public bool IsNoFill(string function, ulong returnValue)
        => NoFills.Exists(r => r.ReturnValue == returnValue && r.Function.Matches(function));

    public bool IsReferenceValue(IEnumerable<string> classNames) => classNames.Any(ReferenceValues.Contains);

    public bool IsLoadedValue(IEnumerable<string> classNames) => classNames.Any(LoadedValues.Contains);

    public CachedValueRule? GetCachedValue(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(CachedValues.ContainsKey) is { } className ? CachedValues[className] : null;

    public IReadOnlyList<string>? GetArguments(string? handler)
        => handler is null ? null : Arguments.Find(a => a.Function.Matches(handler))?.Names;

    public string? GetRead(IEnumerable<string> classNames) => Find(Reads, classNames);

    public string? GetWriterClass(IEnumerable<string> classNames) => Find(Writers, classNames);

    public string? GetHoBtNameField(IEnumerable<string> classNames) => Find(HoBtNames, classNames);

    public string? GetObjectNameField(IEnumerable<string> classNames) => Find(ObjectNames, classNames);

    public ColumnNameRule? GetColumnName(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(ColumnNames.ContainsKey) is { } className ? ColumnNames[className] : null;

    public ColumnNameRule? GetSameColumn(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(SameColumns.ContainsKey) is { } className ? SameColumns[className] : null;

    public bool IsHashTable(IEnumerable<string> classNames) => classNames.Any(HashTables.Contains);

    public bool IsSortTable(IEnumerable<string> classNames) => classNames.Any(SortTables.Contains);

    public bool IsSortInsert(IEnumerable<string> classNames) => classNames.Any(SortInserts.Contains);

    public bool IsNamedValue(IEnumerable<string> classNames) => classNames.Any(NamedValues.Contains);

    public string? GetIdlePath(IEnumerable<string> classNames, string field)
        => classNames.Select(c => IdleFields.GetValueOrDefault((c, field))).FirstOrDefault(p => p is not null);

    public string? GetHashRowField(IEnumerable<string> classNames) => Find(HashRows, classNames);

    public RecordRule? GetRecord(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Records.ContainsKey) is { } className ? Records[className] : null;

    public IReadOnlyList<JumpRule> GetJumps(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Jumps.ContainsKey) is { } className ? Jumps[className] : [];

    public IReadOnlyList<MatchRule> GetMatches(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(MatchRules.ContainsKey) is { } className ? MatchRules[className] : [];

    public IReadOnlyList<NoResultRule> GetNoResults(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(NoResults.ContainsKey) is { } className ? NoResults[className] : [];

    public PanelRule? GetPanel(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Panels.GetValueOrDefault((c, field))).FirstOrDefault(p => p is not null);

    public IReadOnlyList<OutputRule> GetOutputs(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Outputs.ContainsKey) is { } className ? Outputs[className] : [];

    public IReadOnlyList<string> GetHeadings(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(Headings.ContainsKey) is { } className ? Headings[className] : [];

    public string? GetThirdText(IEnumerable<string> classNames) => Find(HeadingTexts, classNames);

    public bool IsSkipped(string? stage, IEnumerable<string> classNames, string field)
        => classNames.Any(c => Skipped.Contains((c, field, null)) || stage is not null && Skipped.Contains((c, field, stage)));

    public bool IsFromHeader(IEnumerable<string> classNames, string field) => classNames.Any(c => NoRowFields.Contains((c, field)));

    public bool IsInput(IEnumerable<string> classNames, string field) => classNames.Any(c => InputFields.Contains((c, field)));

    public bool IsRight(IEnumerable<string> classNames, string field) => classNames.Any(c => RightFields.Contains((c, field)));

    public bool IsFillLineHidden(IEnumerable<string> classNames, string field)
        => classNames.Any(c => NoFillLineFields.Contains((c, field)));

    public bool IsObjectLink(IEnumerable<string> classNames, string field) => classNames.Any(c => ObjectLinkFields.Contains((c, field)));

    public bool IsOrigin(IEnumerable<string> classNames, string field) => classNames.Any(c => OriginFields.Contains((c, field)));

    public bool IsBottomRight(IEnumerable<string> classNames, string field)
        => classNames.Any(c => BottomRightFields.Contains((c, field)));

    public string? GetSendsTo(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(SendsTo.ContainsKey) is { } className ? SendsTo[className] : null;

    public bool IsSender(IEnumerable<string> classNames) => classNames.Any(SendsTo.ContainsKey);

    public bool IsUsedField(string? stage, IEnumerable<string> classNames, string field)
        => classNames.Any(c => UsedFields.Contains((c, field, null)) || stage is not null && UsedFields.Contains((c, field, stage)));

    public string? GetReplaced(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Replacements.GetValueOrDefault((c, field))).FirstOrDefault(r => r is not null);

    public string? GetReplacement(IEnumerable<string> classNames, string replaced)
        => classNames.Select(c => ReplacedBy.GetValueOrDefault((c, replaced))).FirstOrDefault(f => f is not null);

    public string? GetNameSource(IEnumerable<string> classNames) => Find(NameSources, classNames);

    public IReadOnlyList<string>? GetOwnerName(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(OwnerNames.ContainsKey) is { } className ? OwnerNames[className] : null;

    public IReadOnlyList<string>? GetValuePath(IEnumerable<string> classNames)
        => classNames.FirstOrDefault(ValuePaths.ContainsKey) is { } className ? ValuePaths[className] : null;

    public bool IsHidden(string? stage, IEnumerable<string> classNames)
        => stage is not null && classNames.Any(c => Hidden.Contains((stage, c)));

    public string? GetTokensTitle(string? stage) => stage is not null && Tokens.TryGetValue(stage, out var title) ? title : null;

    public TraceCompileNodeType? GetStart(string? stage) => stage is not null && Starts.TryGetValue(stage, out var type) ? type : null;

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
            : Texts.GetValueOrDefault(type, DefaultText);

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

        var headings = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var currents = new Dictionary<string, string>(StringComparer.Ordinal);

        var currentLists = new Dictionary<string, string>(StringComparer.Ordinal);

        var owned = new HashSet<(string Class, string Field)>();

        var collapsedFields = new HashSet<(string Class, string Field)>();

        var optionalFields = new HashSet<(string Class, string Field)>();

        var outputs = new Dictionary<string, List<OutputRule>>(StringComparer.Ordinal);

        var panels = new Dictionary<(string Class, string Field), PanelRule>();

        var aligns = new Dictionary<string, string>(StringComparer.Ordinal);

        var stacks = new Dictionary<string, string>(StringComparer.Ordinal);

        var steps = new Dictionary<string, StepRule>(StringComparer.Ordinal);

        var evaluationStacks = new Dictionary<string, EvaluationStackRule>(StringComparer.Ordinal);

        var headingTexts = new Dictionary<string, string>(StringComparer.Ordinal);

        var listedStages = new HashSet<string>(StringComparer.Ordinal);

        var namedFields = new HashSet<(string Class, string Field)>();

        var fillValues = new Dictionary<string, FillValuesRule>(StringComparer.Ordinal);

        var references = new Dictionary<string, List<ReferenceRule>>(StringComparer.Ordinal);

        var skipped = new HashSet<(string Class, string Field, string? Stage)>();

        var usedFields = new HashSet<(string Class, string Field, string? Stage)>();

        var noRowFields = new HashSet<(string Class, string Field)>();

        var inputFields = new HashSet<(string Class, string Field)>();

        var rightFields = new HashSet<(string Class, string Field)>();

        var noFillLineFields = new HashSet<(string Class, string Field)>();

        var embeddedFields = new HashSet<(string Class, string Field)>();

        var objectLinkFields = new HashSet<(string Class, string Field)>();

        var originFields = new HashSet<(string Class, string Field)>();

        var bottomRightFields = new HashSet<(string Class, string Field)>();

        var idleFields = new Dictionary<(string Class, string Field), string>();

        var paths = new List<PathRule>();

        var fillWriters = new List<FillWriterRule>();

        var insideFills = new List<InsideFillRule>();

        var noFills = new List<NoFillRule>();

        var sendsTo = new Dictionary<string, string?>(StringComparer.Ordinal);

        var replacements = new Dictionary<(string Class, string Field), string>();

        var nameSources = new Dictionary<string, string>(StringComparer.Ordinal);

        var ownerNames = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var valuePaths = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var hidden = new HashSet<(string Stage, string Class)>();

        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);

        var starts = new Dictionary<string, TraceCompileNodeType>(StringComparer.Ordinal);

        var sections = new List<(string Name, string Stage)>();

        var roles = new Dictionary<(string Operator, int Index), string>();

        var directions = new Dictionary<string, TraceCompileDirection>(StringComparer.Ordinal);

        var properties = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        var lists = new HashSet<string>(StringComparer.Ordinal);

        var detached = new HashSet<string>(StringComparer.Ordinal);

        var holders = new HashSet<string>(StringComparer.Ordinal);

        var containers = new Dictionary<string, ContainerRule>(StringComparer.Ordinal);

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

        var loadedValues = new HashSet<string>(StringComparer.Ordinal);

        var cachedValues = new Dictionary<string, CachedValueRule>(StringComparer.Ordinal);

        var arguments = new List<ArgumentsRule>();

        var reads = new Dictionary<string, string>(StringComparer.Ordinal);

        var writers = new Dictionary<string, string>(StringComparer.Ordinal);

        var ownedClasses = new HashSet<string>(StringComparer.Ordinal);

        var hobtNames = new Dictionary<string, string>(StringComparer.Ordinal);

        var objectNames = new Dictionary<string, string>(StringComparer.Ordinal);

        var columnNames = new Dictionary<string, ColumnNameRule>(StringComparer.Ordinal);

        var sameColumns = new Dictionary<string, ColumnNameRule>(StringComparer.Ordinal);

        var hashTables = new HashSet<string>(StringComparer.Ordinal);

        var sortTables = new HashSet<string>(StringComparer.Ordinal);

        var sortInserts = new HashSet<string>(StringComparer.Ordinal);

        var namedValues = new HashSet<string>(StringComparer.Ordinal);

        var records = new Dictionary<string, RecordRule>(StringComparer.Ordinal);

        var hashRows = new Dictionary<string, string>(StringComparer.Ordinal);

        var jumps = new Dictionary<string, List<JumpRule>>(StringComparer.Ordinal);

        var matches = new Dictionary<string, List<MatchRule>>(StringComparer.Ordinal);

        var noResults = new Dictionary<string, List<NoResultRule>>(StringComparer.Ordinal);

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

                case OwnKey when columns.Length == KeyColumnCount:
                    ownedClasses.Add(columns[1]);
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

                case RunValuesKey when columns.Length is RunValuesColumnCount or DirectRunValuesColumnCount:
                    runValues[columns[1]] = new RunValuesRule(columns[2],
                                                              columns[3],
                                                              columns[4],
                                                              columns.Length == DirectRunValuesColumnCount ? columns[5] : null);

                    namedFields.Add((columns[1], columns[2]));

                    namedFields.Add((columns[1], columns[3]));
                    break;

                case ListedFieldsKey when columns.Length == KeyColumnCount:
                    listedStages.Add(columns[1]);
                    break;

                case HeadingsKey when columns.Length is HeadingsColumnCount or HeadingsColumnCount + 1:
                    headings[columns[1]] = [.. columns.Skip(2)];
                    break;

                case HeadingsKey when columns.Length == TextHeadingsColumnCount:
                    headings[columns[1]] = [.. columns.Skip(2).Take(ThirdHeading + 1)];

                    headingTexts[columns[1]] = columns[^1];
                    break;

                case EvaluationStackKey when columns.Length == EvaluationStackColumnCount:
                    evaluationStacks[columns[1]] = new EvaluationStackRule(columns[2], columns[3], columns[4]);
                    break;

                case FieldKey when columns.Length == FieldRuleColumnCount:
                    var rules = columns[3].Split(PartSeparator, StringSplitOptions.TrimEntries);

                    foreach (var rule in rules)
                    {
                        AddFieldRule(line, columns[1], columns[2], rule.Split(RuleValueSeparator, StringSplitOptions.TrimEntries));
                    }

                    if (rules.Any(r => r.Split(RuleValueSeparator)[0] is not (SkipKey or OptionalKey)))
                    {
                        namedFields.Add((columns[1], columns[2]));
                    }

                    break;

                case AlignKey when columns.Length == FieldColumnCount:
                    aligns[columns[1]] = columns[2];
                    break;

                case FillValuesKey when columns.Length is FillValuesColumnCount or DetailedFillValuesColumnCount:
                    fillValues[columns[1]] = new FillValuesRule(columns[2],
                                                                Convert.ToInt32(columns[3], 16),
                                                                columns.Length == DetailedFillValuesColumnCount ? columns[4] : null);
                    break;

                case OwnerNameKey when columns.Length == FieldColumnCount:
                    ownerNames[columns[1]] = columns[2].Split(PathSeparator);
                    break;

                case ValueFromKey when columns.Length == FieldColumnCount:
                    valuePaths[columns[1]] = columns[2].Split(PathSeparator);
                    break;

                case HideKey when columns.Length == StageRuleColumnCount:
                    hidden.Add((columns[1], columns[2]));
                    break;

                case RoleKey when columns.Length == RoleColumnCount:
                    roles[(columns[1], int.Parse(columns[2], CultureInfo.InvariantCulture))] = columns[3];
                    break;

                case ListKey when columns.Length == KeyColumnCount:
                    lists.Add(columns[1]);
                    break;

                case DetachKey when columns.Length == KeyColumnCount:
                    detached.Add(columns[1]);
                    break;

                case HoldsKey when columns.Length == KeyColumnCount:
                    holders.Add(columns[1]);
                    break;

                case ContainerKey when columns.Length == KeyColumnCount:
                    containers[columns[1]] = new ContainerRule(null, null, null);
                    break;

                case ContainerKey when columns.Length == StyledContainerColumnCount:
                    containers[columns[1]] = new ContainerRule(GetOptional(columns[2]),
                                                               ReadColour(line, columns[3]),
                                                               GetOptional(columns[4]));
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

                case StartKey when columns.Length == StageRuleColumnCount:
                    starts[columns[1]] = ReadType(line, columns[2]) ?? throw Refuse(line);
                    break;

                case NameKey when columns.Length == NameColumnCount:
                    names.Add(new NameRule(GlobPattern.Parse(columns[1]),
                                           int.Parse(columns[2], CultureInfo.InvariantCulture),
                                           int.Parse(columns[3], CultureInfo.InvariantCulture)));
                    break;

                case FillKey when columns.Length is FillColumnCount or LabelledFillColumnCount:
                    fills.Add(new FillRule(GlobPattern.Parse(columns[1]),
                                           int.Parse(columns[2], CultureInfo.InvariantCulture),
                                           int.Parse(columns[3], CultureInfo.InvariantCulture),
                                           columns.Length == LabelledFillColumnCount ? columns[4] : null));
                    break;

                case SendsToKey when columns.Length is KeyColumnCount or FieldColumnCount:
                    sendsTo[columns[1]] = columns.Length == FieldColumnCount ? columns[2] : null;
                    break;

                case FillWriterKey when columns.Length == FillWriterColumnCount:
                    fillWriters.Add(new FillWriterRule(GlobPattern.Parse(columns[1]),
                                                       int.Parse(columns[2], CultureInfo.InvariantCulture),
                                                       GlobPattern.Parse(columns[3]),
                                                       ReadSlot(columns[4])));
                    break;

                case InsideFillKey when columns.Length is InsideFillColumnCount or LabelledInsideFillColumnCount:
                    insideFills.Add(new InsideFillRule(GlobPattern.Parse(columns[1]),
                                                       int.Parse(columns[2], CultureInfo.InvariantCulture),
                                                       GlobPattern.Parse(columns[3]),
                                                       ReadSlot(columns[4]),
                                                       columns.Length == LabelledInsideFillColumnCount ? columns[5] : null));
                    break;

                case NoFillKey when columns.Length == NoFillColumnCount:
                    noFills.Add(new NoFillRule(GlobPattern.Parse(columns[1]), Convert.ToUInt64(columns[2], 16)));
                    break;

                case ReferenceKey when columns.Length is ReferenceColumnCount or MarkedReferenceColumnCount
                                       && columns[6] is AllIndex or RemainingIndex:
                    references.TryAdd(columns[1], []);

                    namedFields.Add((columns[1], columns[2]));

                    references[columns[1]].Add(new ReferenceRule(columns[2],
                                                                 columns[3],
                                                                 columns[4],
                                                                 GlobPattern.Parse(columns[5]),
                                                                 columns[6] == RemainingIndex,
                                                                 columns.Length == MarkedReferenceColumnCount ? columns[7] : null));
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

                case LoadedValueKey when columns.Length == KeyColumnCount:
                    loadedValues.Add(columns[1]);
                    break;

                case CachedValueKey when columns.Length == CachedValueColumnCount:
                    cachedValues[columns[1]] = new CachedValueRule(columns[2], columns[3], columns[4]);
                    break;

                case ArgumentsKey when columns.Length == FieldColumnCount:
                    arguments.Add(new ArgumentsRule(GlobPattern.Parse(columns[1]),
                                                    columns[2].Split(PartSeparator, StringSplitOptions.TrimEntries)));
                    break;

                case HoBtNameKey when columns.Length == FieldColumnCount:
                    hobtNames[columns[1]] = columns[2];
                    break;

                case ObjectNameKey when columns.Length == FieldColumnCount:
                    objectNames[columns[1]] = columns[2];
                    break;

                case ColumnNameKey when columns.Length == ColumnNameColumnCount:
                    columnNames[columns[1]] = new ColumnNameRule(columns[2], columns[3], columns[4]);
                    break;

                case SameColumnKey when columns.Length == ColumnNameColumnCount:
                    sameColumns[columns[1]] = new ColumnNameRule(columns[2], columns[3], columns[4]);
                    break;

                case HashTableKey when columns.Length == KeyColumnCount:
                    hashTables.Add(columns[1]);
                    break;

                case SortTableKey when columns.Length == KeyColumnCount:
                    sortTables.Add(columns[1]);
                    break;

                case SortInsertKey when columns.Length == KeyColumnCount:
                    sortInserts.Add(columns[1]);
                    break;

                case NamedValueKey when columns.Length == KeyColumnCount:
                    namedValues.Add(columns[1]);
                    break;

                case PathKey when columns.Length == PathColumnCount:
                    paths.Add(new PathRule(columns[1], columns[2], columns[3].Split(PathSeparator), columns[4]));
                    break;

                case RecordKey when columns.Length == FieldColumnCount:
                    records[columns[1]] = new RecordRule(columns[2], null);

                    namedFields.Add((columns[1], columns[2]));
                    break;

                case RecordKey when columns.Length == SlotRecordColumnCount:
                    records[columns[1]] = new RecordRule(columns[2], columns[3]);

                    namedFields.Add((columns[1], columns[2]));
                    break;

                case HashRowKey when columns.Length == FieldColumnCount:
                    hashRows[columns[1]] = columns[2];

                    namedFields.Add((columns[1], columns[2]));
                    break;

                case ReadKey when columns.Length == FieldColumnCount:
                    reads[columns[1]] = columns[2];
                    break;

                case WrittenByKey when columns.Length == FieldColumnCount:
                    writers[columns[1]] = columns[2];
                    break;

                case JumpKey when columns.Length == JumpColumnCount:
                    jumps.TryAdd(columns[1], []);

                    jumps[columns[1]].Add(new JumpRule(columns[2], columns[3], GlobPattern.Parse(columns[4]), columns[5]));
                    break;

                case MatchKey when columns.Length == MatchColumnCount && MemoryFieldFormat.IsFormat(columns[5]):
                    matches.TryAdd(columns[1], []);

                    matches[columns[1]].Add(new MatchRule(columns[2],
                                                          columns[3],
                                                          GlobPattern.Parse(columns[4]),
                                                          MemoryFieldFormat.Parse(columns[5])));
                    break;

                case NoResultKey when columns.Length == NoResultColumnCount:
                    noResults.TryAdd(columns[1], []);

                    noResults[columns[1]].Add(new NoResultRule(columns[2], GlobPattern.Parse(columns[3]), columns[3] is [AbsentMark]));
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
                                          headings,
                                          currents,
                                          owned,
                                          collapsedFields,
                                          optionalFields,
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
                                          valuePaths,
                                          hidden,
                                          tokens,
                                          starts,
                                          sections,
                                          roles,
                                          directions,
                                          properties,
                                          lists,
                                          detached,
                                          holders,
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
            LoadedValues = loadedValues,
            CachedValues = cachedValues,
            Arguments = arguments,
            Reads = reads,
            Writers = writers,
            OwnedClasses = ownedClasses,
            HoBtNames = hobtNames,
            ObjectNames = objectNames,
            ColumnNames = columnNames,
            SameColumns = sameColumns,
            HashTables = hashTables,
            SortTables = sortTables,
            SortInserts = sortInserts,
            NamedValues = namedValues,
            Records = records,
            HashRows = hashRows,
            Jumps = jumps,
            MatchRules = matches,
            NoResults = noResults,
            UsedFields = usedFields,
            FillWriters = fillWriters,
            InsideFills = insideFills,
            NoFills = noFills,
            SendsTo = sendsTo,
            NoRowFields = noRowFields,
            InputFields = inputFields,
            RightFields = rightFields,
            NoFillLineFields = noFillLineFields,
            EmbeddedFields = embeddedFields,
            ObjectLinkFields = objectLinkFields,
            OriginFields = originFields,
            BottomRightFields = bottomRightFields,
            IdleFields = idleFields,
            Paths = paths,
            Steps = steps,
            CurrentLists = currentLists,
            EvaluationStacks = evaluationStacks,
            HeadingTexts = headingTexts,
            ListedStages = listedStages,
            NamedFields = namedFields
        };

        void AddFieldRule(string line, string className, string field, string[] rule)
        {
            switch (rule)
            {
                case [OwnKey]:
                    owned.Add((className, field));
                    break;

                case [LinkKey]:
                    links.Add((className, field));
                    break;

                case [SkipKey]:
                    skipped.Add((className, field, null));
                    break;

                case [SkipKey, var stage]:
                    skipped.Add((className, field, stage));
                    break;

                case [UsedKey]:
                    usedFields.Add((className, field, null));
                    break;

                case [UsedKey, var stage]:
                    usedFields.Add((className, field, stage));
                    break;

                case [CollapseKey]:
                    collapsedFields.Add((className, field));
                    break;

                case [OptionalKey]:
                    optionalFields.Add((className, field));
                    break;

                case [NoRowKey]:
                    noRowFields.Add((className, field));
                    break;

                case [InputKey]:
                    inputFields.Add((className, field));
                    break;

                case [RightKey]:
                    rightFields.Add((className, field));
                    break;

                case [NoFillLineKey]:
                    noFillLineFields.Add((className, field));
                    break;

                case [EmbedKey]:
                    embeddedFields.Add((className, field));
                    break;

                case [ObjectLinkKey]:
                    objectLinkFields.Add((className, field));
                    break;

                case [OriginKey]:
                    originFields.Add((className, field));
                    break;

                case [BottomRightKey]:
                    bottomRightFields.Add((className, field));
                    break;

                case [IdleKey, var path]:
                    idleFields[(className, field)] = path;
                    break;

                case [ContainerKey]:
                    containerFields.Add((className, field));
                    break;

                case [PropertyKey]:
                    properties.TryAdd(className, []);

                    properties[className].Add(field);
                    break;

                case [PropertyKey, var replaced]:
                    properties.TryAdd(className, []);

                    properties[className].Add(field);

                    replacements[(className, field)] = replaced;
                    break;

                case [CurrentKey]:
                    currents[className] = field;
                    break;

                case [CurrentKey, var list]:
                    currents[className] = field;

                    currentLists[className] = list;
                    break;

                case [StackKey]:
                    stacks[className] = field;
                    break;

                case [StepKey]:
                    steps[className] = new StepRule(field, null);
                    break;

                case [OnKey]:
                    break;

                case [StepKey, var turnedOn]:
                    steps[className] = new StepRule(field, turnedOn);
                    break;

                case [VariantKey]:
                    variants[className] = field;
                    break;

                case [NameFromKey]:
                    nameSources[className] = field;
                    break;

                case [NestKey, var label]:
                    nests[(className, field)] = label;
                    break;

                case [OutputKey, var pattern]:
                    outputs.TryAdd(className, []);

                    outputs[className].Add(new OutputRule(field, GlobPattern.Parse(pattern)));
                    break;

                case [PanelKey, var name, var endField]:
                    panels[(className, field)] = new PanelRule(name, endField);
                    break;

                default:
                    throw Refuse(line);
            }
        }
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

    private static FillSlot ReadSlot(string text)
        => text.Split(PathSeparator, 2) is [var slot, var field]
            ? new FillSlot(int.Parse(slot, CultureInfo.InvariantCulture), field)
            : new FillSlot(int.Parse(text, CultureInfo.InvariantCulture), null);

    private static string? ReadColour(string line, string text)
        => text.Length == 0
            ? null
            : text is [ColourMark, .. var digits]
              && digits.Length == ColourDigitCount
              && uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)
                ? text
                : throw Refuse(line);

    private static InvalidDataException Refuse(string line)
        => new($"{DefinitionFile.GetFileName(TreeFileType)} has a line it cannot read: {line}");

    private static TraceCompileDefinition ReadDefault() => DefinitionFile.Read(TreeFileType, Read);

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

    internal sealed record RunValuesRule(string ProgramField, string ValuesField, string OperandsField, string? DirectField);

    internal sealed record NameRule(GlobPattern Function, int ObjectSlot, int NameSlot);

    internal sealed record FillRule(GlobPattern Function, int ObjectSlot, int TargetSlot, string? Label);

    internal sealed record FillWriterRule(GlobPattern Function, int TargetSlot, GlobPattern Caller, FillSlot CallerSlot);

    internal sealed record InsideFillRule(GlobPattern Function, int TargetSlot, GlobPattern Caller, FillSlot CallerSlot, string? Label);

    internal sealed record FillSlot(int Slot, string? Field);

    internal sealed record PathRule(string Name, string Class, string[] FieldPath, string Value);

    internal sealed record NoFillRule(GlobPattern Function, ulong ReturnValue);

    internal sealed record OutputRule(string Field, GlobPattern Condition);

    internal sealed record PanelRule(string Name, string EndField);

    internal sealed record ContainerRule(string? Title, string? Colour, string? Icon);

    internal sealed record FillValuesRule(string TypeField, int Stride, string? DetailsField = null);

    internal sealed record ArgumentsRule(GlobPattern Function, string[] Names);

    internal sealed record JumpRule(string Field, string ConditionField, GlobPattern Condition, string Text);

    internal sealed record MatchRule(string Field, string ConditionField, GlobPattern Condition, MemoryFieldFormat Format);

    internal sealed record ColumnNameRule(string OrdinalField, string OwnerClass, string HoBtField);

    internal sealed record RecordRule(string Field, string? SlotField);

    internal sealed record CachedValueRule(string VariantField, string TypeField, string ValueField);

    internal sealed record EvaluationStackRule(string StackField, string ProgramField, string DepthField);

    internal sealed record StepRule(string Field, string? TurnedOn);

    internal sealed record NoResultRule(string ConditionField, GlobPattern Condition, bool IsAbsent)
    {
        public bool Matches(string? text) => IsAbsent ? text is null : text is not null && Condition.Matches(text);
    }

    internal sealed record ReferenceRule(string Field,
                                         string ArrayField,
                                         string ConditionField,
                                         GlobPattern Condition,
                                         bool IsRemaining,
                                         string? MarkField);

    internal sealed record BindingRule(GlobPattern Function,
                                       int ThisSlot,
                                       string ThisClass,
                                       string ThisField,
                                       string ReferenceClass,
                                       string Field);
}
