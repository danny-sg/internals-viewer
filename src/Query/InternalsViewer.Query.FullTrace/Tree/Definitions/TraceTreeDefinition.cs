using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Definitions;

internal sealed partial class TraceTreeDefinition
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

    private const string CollapseUnusedKey = "Collapse Unused";

    private const string InterfaceKey = "Interface";

    private const string RunValuesKey = "Run Values";

    private const string RowValueKey = "Row Value";

    private const string WriterRoleKey = "Writer Role";

    private const string ColumnsKey = "Columns";

    private const string CurrentKey = "Current";

    private const string OptionalKey = "Optional";

    private const string OutputKey = "Output";

    private const string PanelKey = "Panel";

    private const string AlignKey = "Align";

    private const string FillValuesKey = "Fill Values";

    private const string FieldKey = "Field";

    private const string FillWriterKey = "Fill Writer";

    private const int ColumnsLineColumnCount = 4;

    private const int TextColumnsLineColumnCount = 6;

    private const int FillValuesColumnCount = 4;

    private const int DetailedFillValuesColumnCount = 5;

    private const int FieldRuleColumnCount = 4;

    private const int FillWriterColumnCount = 5;

    private const string InsideFillKey = "Fill Inside";

    private const string WithinFillKey = "Fill Within";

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

    private const string StackKey = "Stack";

    private const string StepKey = "Step";

    private const string OnKey = "On";

    private const string ListedFieldsKey = "Listed Fields";

    private const string EvaluationStackKey = "Evaluation Stack";

    private const int EvaluationStackColumnCount = 5;

    private const int ThirdHeading = 2;

    private const int OptionalGroup = 1;

    private const int KeyGroup = 2;

    private const string SendsToKey = "Sends To";

    private const string ContainerKey = "Container";

    private const int StyledContainerColumnCount = 5;

    private const int BadgedContainerColumnCount = 7;

    private const string HideBadgeKey = "Hide Badge";

    private const string CurrentCallKey = "Current Call";

    private const string SummaryKey = "Summary";

    private const char ColourMark = '#';

    private const int ColourDigitCount = 6;

    private const string NestKey = "Nest";

    private const string ElementKey = "Element";

    private const string PositionKey = "Position";

    private const string OrdinalKey = "Ordinal";

    private const int RoleColumnCount = 4;

    private const string NameKey = "Name";

    private const int NameColumnCount = 4;

    private const string FillKey = "Fill";

    private const int FillColumnCount = 4;

    private const int LabelledFillColumnCount = 5;

    private const string NoFillKey = "No Fill";

    private const int NoFillColumnCount = 3;

    private const string LocalKey = "Local";

    private const int LocalColumnCount = 4;

    private const int ScopedLocalColumnCount = 5;

    private const string CallKey = "Call";

    private const int CallColumnCount = 4;

    private const string CallerCallKey = "Caller Call";

    private const int CallerCallColumnCount = 3;

    private const string ParameterKey = "Parameter";

    private const int ParameterColumnCount = 4;

    private const int FormattedParameterColumnCount = 5;

    private const char WildcardCharacter = '*';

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

    private const string CachedValueKey = "Cached Value";

    private const string ArgumentsKey = "Arguments";

    private const string ReadKey = "Read";

    private const string WrittenByKey = "Written By";

    private const string HoBtNameKey = "HoBt Name";

    private const string ObjectNameKey = "Object Name";

    private const string ColumnNameKey = "Column Name";

    private const string KeyValueKey = "Key Value";

    private const string SameColumnKey = "Same Column";

    private const string PathKey = "Path";

    private const string IdleKey = "Idle";

    private const string RecordKey = "Record";

    private const string ProbeKey = "Probe";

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

    private const int RowValueColumnCount = 7;

    private const int WriterRoleColumnCount = 5;

    private const int ReferenceColumnCount = 7;

    private const int MarkedReferenceColumnCount = 8;

    private const int JumpColumnCount = 6;

    private const int MatchColumnCount = 6;

    private const int NoResultColumnCount = 4;

    private const int PathColumnCount = 5;

    private const int CachedValueColumnCount = 5;

    private const int ColumnNameColumnCount = 5;

    private const int KeyValueColumnCount = 7;

    private const int InlineKeyValueColumnCount = 5;

    private const int SlotRecordColumnCount = 4;

    private const int NamedRecordColumnCount = 5;

    private const int NamedProbeColumnCount = 4;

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

    private TraceTreeDefinition()
    {
    }

    public static TraceTreeDefinition Default => User ?? DefaultLazy.Value;

    public static string FileName { get; } = DefinitionFile.GetFileName(TreeFileType);

    public string StageType { get; private set; } = string.Empty;

    public int LinkDepth { get; private set; }

    public BindingRule Binding { get; private set; } = null!;

    public List<(string Name, string Stage)> Sections { get; } = [];

    public List<NameRule> Names { get; } = [];

    public List<FillRule> Fills { get; } = [];

    public List<FillWriterRule> FillWriters { get; } = [];

    public List<InsideFillRule> InsideFills { get; } = [];

    public List<LocalRule> Locals { get; } = [];

    public List<CallRule> Calls { get; } = [];

    public List<CallerCallRule> CallerCalls { get; } = [];

    public List<PathRule> Paths { get; } = [];

    private static Lazy<TraceTreeDefinition> DefaultLazy { get; } = new(ReadDefault);

    private static TraceTreeDefinition? User { get; set; }

    private static ConcurrentDictionary<string, List<List<TemplateToken>>> Templates { get; } = new();

    private List<NodeRule> Nodes { get; } = [];

    private Dictionary<TraceTreeNodeType, int> Levels { get; } = [];

    private Dictionary<TraceTreeNodeType, (string Field, string Label)> Parents { get; } = [];

    private HashSet<TraceTreeNodeType> Execution { get; } = [];

    private Dictionary<string, TraceTreeClassFlags> ClassFlags { get; } = [];

    private Dictionary<(string Class, string Field), TraceTreeFieldFlags> FieldFlags { get; } = [];

    private HashSet<string> FlaggedFields { get; } = [];

    private Dictionary<string, HashSet<TraceTreeNodeType>> Shown { get; } = [];

    private Dictionary<string, HashSet<TraceTreeNodeType>> Roots { get; } = [];

    private Dictionary<string, HashSet<TraceTreeNodeType>> Used { get; } = [];

    private Dictionary<string, InterfaceRule> Interfaces { get; } = [];

    private Dictionary<string, RunValuesRule> RunValues { get; } = [];

    private Dictionary<string, RowValueRule> RowValues { get; } = [];

    private Dictionary<string, List<WriterRoleRule>> WriterRoles { get; } = [];

    private Dictionary<string, HeadingRule> Headings { get; } = [];

    private Dictionary<string, CurrentRule> Currents { get; } = [];

    private Dictionary<string, List<OutputRule>> Outputs { get; } = [];

    private Dictionary<(string Class, string Field), PanelRule> Panels { get; } = [];

    private Dictionary<string, string> Aligns { get; } = [];

    private Dictionary<string, string> Stacks { get; } = [];

    private Dictionary<string, FillValuesRule> FillValues { get; } = [];

    private Dictionary<string, List<ReferenceRule>> References { get; } = [];

    private HashSet<(string Class, string Field, string? Stage)> Skipped { get; } = [];

    private Dictionary<(string Class, string Field), string> Replacements { get; } = [];

    private Dictionary<(string Class, string Field), string> ReplacedBy { get; } = [];

    private Dictionary<string, string> NameSources { get; } = [];

    private Dictionary<string, string[]> OwnerNames { get; } = [];

    private Dictionary<string, string[]> ValuePaths { get; } = [];

    private HashSet<(string Stage, string Class)> Hidden { get; } = [];

    private HashSet<string> HiddenBadges { get; } = [];

    private List<GlobPattern> CurrentCallClasses { get; } = [];

    private List<GlobPattern> SummaryClasses { get; } = [];

    private Dictionary<string, string> Tokens { get; } = [];

    private Dictionary<string, TraceTreeNodeType> Starts { get; } = [];

    private Dictionary<(string Operator, int Index), string> Roles { get; } = [];

    private Dictionary<string, TraceTreeDirection> Directions { get; } = [];

    private Dictionary<string, List<string>> Properties { get; } = [];

    private Dictionary<string, ContainerRule> Containers { get; } = [];

    private Dictionary<(string Class, string Field), string> Nests { get; } = [];

    private Dictionary<(string Class, string Field), string> ElementNames { get; } = [];

    private Dictionary<(string Class, string Field), TraceTreeNodePosition> NodePositions { get; } = [];

    private Dictionary<(string Class, string Field), int> Ordinals { get; } = [];

    private Dictionary<(string Class, string Field), TraceTreeFieldDisplayType> DisplayTypes { get; } = [];

    private Dictionary<(string Class, string Field), TraceTreeFieldDirection> FieldDirections { get; } = [];

    private Dictionary<string, (string Type, string Details)> Types { get; } = [];

    private Dictionary<string, string> Variants { get; } = [];

    private Dictionary<string, List<string>> Values { get; } = [];

    private Dictionary<TraceTreeNodeType, (string Title, string Detail)> Texts { get; } = [];

    private Dictionary<string, (string Title, string Detail)> ClassTexts { get; } = [];

    private Dictionary<string, CachedValueRule> CachedValues { get; } = [];

    private List<ArgumentsRule> Arguments { get; } = [];

    private Dictionary<string, string> Reads { get; } = [];

    private Dictionary<string, string> Writers { get; } = [];

    private Dictionary<string, string> HoBtNames { get; } = [];

    private Dictionary<string, string> ObjectNames { get; } = [];

    private Dictionary<string, ColumnNameRule> ColumnNames { get; } = [];

    private Dictionary<string, ColumnNameRule> SameColumns { get; } = [];

    private Dictionary<(string Class, string Field), KeyValueRule> KeyValues { get; } = [];

    private Dictionary<string, RecordRule> Records { get; } = [];

    private Dictionary<string, ProbeRule> Probes { get; } = [];

    private Dictionary<(string Function, string Parameter), ParameterRule> Parameters { get; } = [];

    private List<ParameterPatternRule> ParameterPatterns { get; } = [];

    private Dictionary<string, string> HashRows { get; } = [];

    private Dictionary<string, List<JumpRule>> Jumps { get; } = [];

    private Dictionary<string, List<MatchRule>> MatchRules { get; } = [];

    private Dictionary<string, List<NoResultRule>> NoResults { get; } = [];

    private List<NoFillRule> NoFills { get; } = [];

    private HashSet<(string Class, string Field, string? Stage)> CollapseUnusedFields { get; } = [];

    private HashSet<string> Senders { get; } = [];

    private Dictionary<(string Class, string Field), string> IdleFields { get; } = [];

    private Dictionary<string, StepRule> Steps { get; } = [];

    private HashSet<string> ListedStages { get; } = [];

    private HashSet<(string Class, string Field)> NamedFields { get; } = [];

    private Dictionary<string, EvaluationStackRule> EvaluationStacks { get; } = [];

    private Dictionary<string, NodeRule?> Matches { get; } = new(StringComparer.Ordinal);

    public TraceTreeNodeType? GetNodeType(string? className) => className is null ? null : GetRule(className)?.Type;

    public int? GetLevel(TraceTreeNodeType type) => Levels.TryGetValue(type, out var level) ? level : null;

    public (string Field, string Label)? GetParent(TraceTreeNodeType type)
        => Parents.TryGetValue(type, out var parent) ? parent : null;

    public bool IsExecution(TraceTreeNodeType? type) => type is { } found && Execution.Contains(found);

    public bool IsEmbedded(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Embed);

    public bool IsEmbedded(IEnumerable<string> classNames, string field)
        => GetDisplayType(classNames, field) is TraceTreeFieldDisplayType.Embed or TraceTreeFieldDisplayType.Table
           || GetLocal(classNames, field) is not null;

    public TraceTreeFieldDisplayType? GetDisplayType(IEnumerable<string> classNames, string field)
        => Find(DisplayTypes, classNames, field);

    public TraceTreeFieldDirection? GetFieldDirection(IEnumerable<string> classNames, string field)
        => Find(FieldDirections, classNames, field);

    public IEnumerable<string> GetProperties(IEnumerable<string> classNames)
    {
        var list = AsList(classNames);

        List<string> properties = [];

        for (var index = 0; index < list.Count; index++)
        {
            if (Properties.TryGetValue(list[index], out var names))
            {
                AddDistinct(properties, names);
            }
        }

        return properties;
    }

    public bool IsList(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.List);

    public bool IsDetached(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Detach);

    public bool IsHolder(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Holds);

    public bool IsShared(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Shared);

    public bool HasContainerFields(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.ContainerFields);

    public bool IsOutside(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Outside);

    public bool IsContainer(IEnumerable<string> classNames) => Find(Containers, classNames) is not null;

    public bool IsBadgeHidden(string badge) => HiddenBadges.Contains(badge);

    public bool IsCurrentCallOn(IEnumerable<string> classNames) => classNames.Any(c => CurrentCallClasses.Exists(p => p.Matches(c)));

    public bool IsSummary(IEnumerable<string> classNames) => classNames.Any(c => SummaryClasses.Exists(p => p.Matches(c)));

    public ContainerRule? GetContainer(IEnumerable<string> classNames) => Find(Containers, classNames);

    public bool IsContainerField(IEnumerable<string> classNames, string field)
        => Has(classNames, field, TraceTreeFieldFlags.Container);

    public string? GetNest(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Nests.GetValueOrDefault((c, field))).FirstOrDefault(l => l is not null);

    public string? GetElementName(IEnumerable<string> classNames, string field)
        => classNames.Select(c => ElementNames.GetValueOrDefault((c, field))).FirstOrDefault(n => n is not null);

    public TraceTreeDirection GetDirection(string? stage)
        => stage is not null && Directions.TryGetValue(stage, out var direction) ? direction : TraceTreeDirection.TopDown;

    public bool IsShown(string? stage, TraceTreeNodeType type)
        => stage is null || !Shown.TryGetValue(stage, out var types) || types.Contains(type);

    public bool IsHiddenType(string? stage, string? className)
        => GetNodeType(className) is { } type and not (TraceTreeNodeType.Memo or TraceTreeNodeType.Group) && !IsShown(stage, type);

    public bool IsRoot(string? stage, TraceTreeNodeType type)
        => stage is null || type == TraceTreeNodeType.Stage || !Roots.TryGetValue(stage, out var types) || types.Contains(type);

    public bool IsUsedOnly(string? stage, TraceTreeNodeType type)
        => stage is not null && Used.TryGetValue(stage, out var types) && types.Contains(type);

    public string? GetRole(IEnumerable<string> operatorClasses, int index)
        => operatorClasses.Select(c => Roles.GetValueOrDefault((c, index))).FirstOrDefault(r => r is not null);

    public InterfaceRule? GetInterface(IEnumerable<string> classNames) => Find(Interfaces, classNames);

    public IEnumerable<InterfaceRule> GetInterfaceRules() => Interfaces.Values;

    public RunValuesRule? GetRunValues(IEnumerable<string> classNames) => Find(RunValues, classNames);

    public RowValueRule? GetRowValue(IEnumerable<string> classNames) => Find(RowValues, classNames);

    public List<WriterRoleRule> GetWriterRoles(IEnumerable<string> classNames, string field)
        => [.. (Find(WriterRoles, classNames) ?? []).Where(r => r.Field == field)];

    public IReadOnlyDictionary<string, int> GetWriterRoleLengths(IEnumerable<string> classNames)
        => Find(WriterRoles, classNames) is { } roles
            ? roles.GroupBy(r => r.Field).ToDictionary(g => g.Key, g => g.Max(r => r.Label.Length))
            : ReadOnlyDictionary<string, int>.Empty;

    public bool IsLinkOnly(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Link);

    public MemoryField GetLinkField(IEnumerable<string> classNames, MemoryField field)
        => field is { Structure: { } structure } && IsObjectField(classNames, field.Name) ? field with { Target = structure } : field;

    public string? GetCurrentField(IEnumerable<string> classNames) => Find(Currents, classNames)?.Field;

    public string? GetCurrentList(IEnumerable<string> classNames) => Find(Currents, classNames)?.List;

    internal CurrentRule? GetCurrentRule(IEnumerable<string> classNames) => Find(Currents, classNames);

    public bool IsOwned(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Own);

    public bool IsOwned(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Own);

    public bool IsCollapsed(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Collapse);

    public bool IsCollapsed(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Collapse);

    public bool IsOptional(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Optional);

    public string? GetAlign(IEnumerable<string> classNames) => Find(Aligns, classNames);

    public string? GetStackField(IEnumerable<string> classNames) => Find(Stacks, classNames);

    public StepRule? GetStep(IEnumerable<string> classNames) => Find(Steps, classNames);

    public EvaluationStackRule? GetEvaluationStack(IEnumerable<string> classNames) => Find(EvaluationStacks, classNames);

    public bool IsEvaluationStack(IEnumerable<string> classNames, string field) => GetEvaluationStack(classNames)?.StackField == field;

    public bool IsStartedOff(string? stage, IEnumerable<string> classNames, string field)
    {
        if (stage is null || !ListedStages.Contains(stage))
        {
            return false;
        }

        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if (NamedFields.Contains((list[index], field)))
            {
                return false;
            }
        }

        return true;
    }

    public FillValuesRule? GetFillValues(IEnumerable<string> classNames) => Find(FillValues, classNames);

    public bool IsNoFill(string function, ulong returnValue)
        => NoFills.Exists(r => r.ReturnValue == returnValue && r.Function.Matches(function));

    public bool IsReferenceValue(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.ReferenceValue);

    public bool IsLoadedValue(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.LoadedValue);

    public CachedValueRule? GetCachedValue(IEnumerable<string> classNames) => Find(CachedValues, classNames);

    public IReadOnlyList<string>? GetArguments(string? handler)
        => handler is null ? null : Arguments.Find(a => a.Function.Matches(handler))?.Names;

    public string? GetRead(IEnumerable<string> classNames) => Find(Reads, classNames);

    public string? GetWriterClass(IEnumerable<string> classNames) => Find(Writers, classNames);

    public string? GetHoBtNameField(IEnumerable<string> classNames) => Find(HoBtNames, classNames);

    public string? GetObjectNameField(IEnumerable<string> classNames) => Find(ObjectNames, classNames);

    public ColumnNameRule? GetColumnName(IEnumerable<string> classNames) => Find(ColumnNames, classNames);

    public ColumnNameRule? GetSameColumn(IEnumerable<string> classNames) => Find(SameColumns, classNames);

    public KeyValueRule? GetKeyValue(IEnumerable<string> classNames, string field)
        => classNames.Select(c => KeyValues.GetValueOrDefault((c, field))).FirstOrDefault(r => r is not null);

    public KeyValueRule? GetPointerKeyValue(IEnumerable<string> classNames)
    {
        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            foreach (var (key, rule) in KeyValues)
            {
                if (rule.LengthField is not null && key.Class == list[index])
                {
                    return rule;
                }
            }
        }

        return null;
    }

    public bool IsHashTable(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.HashTable);

    public bool IsSortTable(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.SortTable);

    public bool IsSortInsert(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.SortInsert);

    public bool IsNamedValue(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.NamedValue);

    public string? GetIdlePath(IEnumerable<string> classNames, string field)
        => classNames.Select(c => IdleFields.GetValueOrDefault((c, field))).FirstOrDefault(p => p is not null);

    public string? GetHashRowField(IEnumerable<string> classNames) => Find(HashRows, classNames);

    public RecordRule? GetRecord(IEnumerable<string> classNames) => Find(Records, classNames);

    public ProbeRule? GetProbe(IEnumerable<string> classNames) => Find(Probes, classNames);

    public List<string> GetProbeClasses(GlobPattern function)
        => [.. Probes.Where(p => p.Value.Function.Text == function.Text).Select(p => p.Key)];

    public IReadOnlyList<JumpRule> GetJumps(IEnumerable<string> classNames) => Find(Jumps, classNames) ?? [];

    public IReadOnlyList<MatchRule> GetMatches(IEnumerable<string> classNames) => Find(MatchRules, classNames) ?? [];

    public IReadOnlyList<NoResultRule> GetNoResults(IEnumerable<string> classNames) => Find(NoResults, classNames) ?? [];

    public PanelRule? GetPanel(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Panels.GetValueOrDefault((c, field))).FirstOrDefault(p => p is not null);

    public IReadOnlyList<OutputRule> GetOutputs(IEnumerable<string> classNames) => Find(Outputs, classNames) ?? [];

    public IReadOnlyList<string> GetHeadings(IEnumerable<string> classNames) => Find(Headings, classNames)?.Names ?? [];

    public string? GetThirdText(IEnumerable<string> classNames) => Find(Headings, classNames)?.Text;

    public bool IsSkipped(string? stage, IEnumerable<string> classNames, string field) => IsStageRule(Skipped, stage, classNames, field);

    public bool IsFromHeader(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.NoRow);

    public bool IsInput(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Input);

    public bool IsRight(IEnumerable<string> classNames, string field)
        => GetFieldDirection(classNames, field) == TraceTreeFieldDirection.Right;

    public bool IsLeft(IEnumerable<string> classNames, string field)
        => GetFieldDirection(classNames, field) == TraceTreeFieldDirection.Left;

    public bool IsFillLineHidden(IEnumerable<string> classNames, string field)
        => Has(classNames, field, TraceTreeFieldFlags.NoFillLine);

    public bool IsObjectLink(IEnumerable<string> classNames, string field)
        => Has(classNames, field, TraceTreeFieldFlags.ObjectLink);

    public bool IsCopy(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Copy);

    public bool IsDisplay(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Display);

    public bool IsOrigin(IEnumerable<string> classNames, string field) => Has(classNames, field, TraceTreeFieldFlags.Origin);

    public bool IsBottomRight(IEnumerable<string> classNames, string field)
        => Has(classNames, field, TraceTreeFieldFlags.BottomRight);

    public bool IsBottomRight(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.BottomRight);

    public bool IsNested(IEnumerable<string> classNames) => Has(classNames, TraceTreeClassFlags.Nest);

    public TraceTreeNodePosition GetNodePosition(IEnumerable<string> classNames, string field)
    {
        foreach (var className in classNames)
        {
            if (NodePositions.TryGetValue((className, field), out var position))
            {
                return position;
            }
        }

        return TraceTreeNodePosition.Bottom;
    }

    public int? GetOrdinal(IEnumerable<string> classNames, string field)
    {
        foreach (var className in classNames)
        {
            if (Ordinals.TryGetValue((className, field), out var ordinal))
            {
                return ordinal;
            }
        }

        return null;
    }

    public bool IsSender(IEnumerable<string> classNames)
    {
        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if (Senders.Contains(list[index]))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsCollapseUnusedField(string? stage, IEnumerable<string> classNames, string field)
        => IsStageRule(CollapseUnusedFields, stage, classNames, field);

    public string? GetReplaced(IEnumerable<string> classNames, string field)
        => classNames.Select(c => Replacements.GetValueOrDefault((c, field))).FirstOrDefault(r => r is not null);

    public string? GetReplacement(IEnumerable<string> classNames, string replaced)
        => classNames.Select(c => ReplacedBy.GetValueOrDefault((c, replaced))).FirstOrDefault(f => f is not null);

    public string? GetNameSource(IEnumerable<string> classNames) => Find(NameSources, classNames);

    public IReadOnlyList<string>? GetOwnerName(IEnumerable<string> classNames) => Find(OwnerNames, classNames);

    public IReadOnlyList<string>? GetValuePath(IEnumerable<string> classNames) => Find(ValuePaths, classNames);

    public bool IsHidden(string? stage, IEnumerable<string> classNames)
    {
        if (stage is null || Hidden.Count == 0)
        {
            return false;
        }

        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if (Hidden.Contains((stage, list[index])))
            {
                return true;
            }
        }

        return false;
    }

    public string? GetTokensTitle(string? stage) => stage is not null && Tokens.TryGetValue(stage, out var title) ? title : null;

    public TraceTreeNodeType? GetStart(string? stage) => stage is not null && Starts.TryGetValue(stage, out var type) ? type : null;

    public IReadOnlyList<ReferenceRule> GetReferences(IEnumerable<string> classNames) => Find(References, classNames) ?? [];

    public List<LocalRule> GetLocals(IEnumerable<string> classNames) => Locals.FindAll(l => classNames.Contains(l.OwnerClass));

    public LocalRule? GetLocal(IEnumerable<string> classNames, string field)
    {
        if (Locals.Count == 0)
        {
            return null;
        }

        var list = AsList(classNames);

        foreach (var local in Locals)
        {
            if (local.Field != field)
            {
                continue;
            }

            for (var index = 0; index < list.Count; index++)
            {
                if (list[index] == local.OwnerClass)
                {
                    return local;
                }
            }
        }

        return null;
    }

    public string? GetCallField(IEnumerable<string> classNames, string function)
        => Calls.Find(c => c.Function == function && classNames.Contains(c.OwnerClass))?.Field;

    public bool IsCallerCall(string function) => CallerCalls.Exists(c => c.Function.Matches(function));

    public string? GetCallerCallField(string function) => CallerCalls.Find(c => c.Function.Matches(function))?.Field;

    public ParameterRule? GetParameter(string function, string parameter)
        => Parameters.TryGetValue((function, parameter), out var rule) ? rule : FindParameter(function, parameter);

    public string? GetNamingField(TraceTreeNodeType type) => Nodes.Find(n => n.Type == type && n.NamingField is not null)?.NamingField;

    public (string Type, string Details)? GetTypeFields(IEnumerable<string> classNames)
    {
        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if (Types.TryGetValue(list[index], out var fields))
            {
                return fields;
            }
        }

        return null;
    }

    public string? GetVariantField(IEnumerable<string> classNames) => Find(Variants, classNames);

    public IEnumerable<string> GetValueFields(IEnumerable<string> classNames) => GetValues(classNames).Where(v => !IsTemplate(v));

    public string? GetValueText(IEnumerable<string> classNames, Func<string, string?> getKey)
        => GetValues(classNames).Where(IsTemplate).Select(t => Format(t, getKey)).FirstOrDefault(t => t.Length > 0);

    public (string Title, string Detail) GetText(TraceTreeNodeType type, IEnumerable<string> classNames)
    {
        if (type is TraceTreeNodeType.LinkedObject or TraceTreeNodeType.EmbeddedObject)
        {
            var list = AsList(classNames);

            for (var index = 0; index < list.Count; index++)
            {
                if (ClassTexts.TryGetValue(list[index], out var text))
                {
                    return text;
                }
            }
        }

        return Texts.GetValueOrDefault(type, DefaultText);
    }

    public static string Format(string template, Func<string, string?> getKey)
    {
        var parts = new List<string>();

        foreach (var part in GetTemplate(template))
        {
            if (FormatPart(part, getKey) is { } text)
            {
                parts.Add(text);
            }
        }

        return string.Join(DetailSeparator, parts);
    }

    internal static void SetUser(TraceTreeDefinition? user) => User = user;

    internal static string GetEmbedLine(string className, string field)
        => string.Join(DefinitionFile.Separator, FieldKey, className, field, EmbedKey);

    internal static bool IsEmbedLine(string line) => line.Split(DefinitionFile.Separator) is [FieldKey, _, _, EmbedKey];

    internal static TraceTreeDefinition Read(TextReader reader)
    {
        var definition = new TraceTreeDefinition();

        string? stageType = null;

        int? linkDepth = null;

        BindingRule? binding = null;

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

                case BindingKey when columns.Length == BindingColumnCount:
                    binding = new BindingRule(GlobPattern.Parse(columns[1]),
                                              int.Parse(columns[2], CultureInfo.InvariantCulture),
                                              columns[3],
                                              columns[4],
                                              columns[5],
                                              columns[6]);
                    break;

                default:
                    definition.AddLine(line, columns);
                    break;
            }
        }

        definition.StageType = stageType ?? throw Refuse(StagesKey);

        definition.LinkDepth = linkDepth ?? throw Refuse(LinkDepthKey);

        definition.Binding = binding ?? throw Refuse(BindingKey);

        foreach (var ((className, field), replaced) in definition.Replacements)
        {
            definition.ReplacedBy.Add((className, replaced), field);
        }

        return definition;
    }

    private void AddLine(string line, string[] columns)
    {
        switch (columns[0])
        {
            case ParentKey when columns.Length == ParentColumnCount:
                Parents[ReadType(line, columns[1]) ?? throw Refuse(line)] = (columns[2], columns[3]);
                break;

            case ExecutionKey when columns.Length == KeyColumnCount:
                Execution.Add(ReadType(line, columns[1]) ?? throw Refuse(line));
                break;

            case ShowKey when columns.Length == StageRuleColumnCount:
                AddStageRule(Shown, columns[1], ReadType(line, columns[2]) ?? throw Refuse(line));
                break;

            case RootKey when columns.Length == StageRuleColumnCount:
                AddStageRule(Roots, columns[1], ReadType(line, columns[2]) ?? throw Refuse(line));
                break;

            case UsedKey when columns.Length == StageRuleColumnCount:
                AddStageRule(Used, columns[1], ReadType(line, columns[2]) ?? throw Refuse(line));
                break;

            case InterfaceKey when columns.Length == InterfaceColumnCount:
                Interfaces[columns[1]] = new InterfaceRule(columns[2], columns[3], columns[4], columns[5]);
                break;

            case RunValuesKey when columns.Length is RunValuesColumnCount or DirectRunValuesColumnCount:
                RunValues[columns[1]] = new RunValuesRule(columns[2],
                                                          columns[3],
                                                          columns[4],
                                                          columns.Length == DirectRunValuesColumnCount ? columns[5] : null);

                NamedFields.Add((columns[1], columns[2]));

                NamedFields.Add((columns[1], columns[3]));
                break;

            case RowValueKey when columns.Length == RowValueColumnCount:
                RowValues[columns[1]] = new RowValueRule(columns[2],
                                                         columns[3].Length == 0 ? null : columns[3],
                                                         columns[4],
                                                         columns[5],
                                                         columns[6]);
                break;

            case ListedFieldsKey when columns.Length == KeyColumnCount:
                ListedStages.Add(columns[1]);
                break;

            case ColumnsKey when columns.Length is ColumnsLineColumnCount or ColumnsLineColumnCount + 1:
                Headings[columns[1]] = new HeadingRule([.. columns.Skip(2)], null);
                break;

            case ColumnsKey when columns.Length == TextColumnsLineColumnCount:
                Headings[columns[1]] = new HeadingRule([.. columns.Skip(2).Take(ThirdHeading + 1)], columns[^1]);
                break;

            case EvaluationStackKey when columns.Length == EvaluationStackColumnCount:
                EvaluationStacks[columns[1]] = new EvaluationStackRule(columns[2], columns[3], columns[4]);
                break;

            case FieldKey when columns.Length == FieldRuleColumnCount:
                var rules = columns[3].Split(PartSeparator, StringSplitOptions.TrimEntries);

                foreach (var rule in rules)
                {
                    AddFieldRule(line, columns[1], columns[2], rule.Split(RuleValueSeparator, StringSplitOptions.TrimEntries));
                }

                if (rules.Any(r => r.Split(RuleValueSeparator)[0] is not (SkipKey or OptionalKey)))
                {
                    NamedFields.Add((columns[1], columns[2]));
                }

                break;

            case AlignKey when columns.Length == FieldColumnCount:
                Aligns[columns[1]] = columns[2];
                break;

            case FillValuesKey when columns.Length is FillValuesColumnCount or DetailedFillValuesColumnCount:
                FillValues[columns[1]] = new FillValuesRule(columns[2],
                                                            Convert.ToInt32(columns[3], 16),
                                                            columns.Length == DetailedFillValuesColumnCount ? columns[4] : null);
                break;

            case OwnerNameKey when columns.Length == FieldColumnCount:
                OwnerNames[columns[1]] = columns[2].Split(PathSeparator);
                break;

            case ValueFromKey when columns.Length == FieldColumnCount:
                ValuePaths[columns[1]] = columns[2].Split(PathSeparator);
                break;

            case HideKey when columns.Length == StageRuleColumnCount:
                Hidden.Add((columns[1], columns[2]));
                break;

            case RoleKey when columns.Length == RoleColumnCount:
                Roles[(columns[1], int.Parse(columns[2], CultureInfo.InvariantCulture))] = columns[3];
                break;

            case ContainerKey when columns.Length == KeyColumnCount:
                Containers[columns[1]] = new ContainerRule(null, null, null);
                break;

            case ContainerKey when columns.Length == StyledContainerColumnCount:
                Containers[columns[1]] = new ContainerRule(GetOptional(columns[2]),
                                                           ReadColour(line, columns[3]),
                                                           GetOptional(columns[4]));
                break;

            case ContainerKey when columns.Length == BadgedContainerColumnCount:
                Containers[columns[1]] = new ContainerRule(GetOptional(columns[2]),
                                                           ReadColour(line, columns[3]),
                                                           GetOptional(columns[4]),
                                                           ReadBadge(line, columns[5], columns[6]));
                break;

            case HideBadgeKey when columns.Length == KeyColumnCount && columns[1].Length > 0:
                HiddenBadges.Add(columns[1]);
                break;

            case CurrentCallKey when columns.Length == KeyColumnCount && columns[1].Length > 0:
                CurrentCallClasses.Add(GlobPattern.Parse(columns[1]));
                break;

            case SummaryKey when columns.Length == KeyColumnCount && columns[1].Length > 0:
                SummaryClasses.Add(GlobPattern.Parse(columns[1]));
                break;

            case DirectionKey when columns.Length == StageRuleColumnCount:
                Directions[columns[1]] = ReadDirection(line, columns[2]);
                break;

            case SectionKey when columns.Length == StageRuleColumnCount:
                Sections.Add((columns[1], columns[2]));
                break;

            case TokensKey when columns.Length == StageRuleColumnCount:
                Tokens[columns[1]] = columns[2];
                break;

            case StartKey when columns.Length == StageRuleColumnCount:
                Starts[columns[1]] = ReadType(line, columns[2]) ?? throw Refuse(line);
                break;

            case NameKey when columns.Length == NameColumnCount:
                Names.Add(new NameRule(GlobPattern.Parse(columns[1]),
                                       int.Parse(columns[2], CultureInfo.InvariantCulture),
                                       int.Parse(columns[3], CultureInfo.InvariantCulture)));
                break;

            case FillKey when columns.Length is FillColumnCount or LabelledFillColumnCount:
                Fills.Add(new FillRule(GlobPattern.Parse(columns[1]),
                                       int.Parse(columns[2], CultureInfo.InvariantCulture),
                                       int.Parse(columns[3], CultureInfo.InvariantCulture),
                                       columns.Length == LabelledFillColumnCount ? columns[4] : null));
                break;

            case SendsToKey when columns.Length == KeyColumnCount:
                Senders.Add(columns[1]);
                break;

            case FillWriterKey when columns.Length == FillWriterColumnCount:
                FillWriters.Add(new FillWriterRule(GlobPattern.Parse(columns[1]),
                                                   int.Parse(columns[2], CultureInfo.InvariantCulture),
                                                   GlobPattern.Parse(columns[3]),
                                                   ReadSlot(columns[4])));
                break;

            case InsideFillKey or WithinFillKey when columns.Length is InsideFillColumnCount or LabelledInsideFillColumnCount:
                InsideFills.Add(new InsideFillRule(GlobPattern.Parse(columns[1]),
                                                   int.Parse(columns[2], CultureInfo.InvariantCulture),
                                                   GlobPattern.Parse(columns[3]),
                                                   ReadSlot(columns[4]),
                                                   columns.Length == LabelledInsideFillColumnCount ? columns[5] : null)
                {
                    IsDirect = columns[0] == InsideFillKey
                });
                break;

            case LocalKey when columns.Length is LocalColumnCount or ScopedLocalColumnCount:
                Locals.RemoveAll(l => l.OwnerClass == columns[1] && l.Field == columns[2]);

                Locals.Add(new LocalRule(columns[1],
                                         columns[2],
                                         columns[3],
                                         columns.Length == ScopedLocalColumnCount && columns[4].Length > 0
                                             ? GlobPattern.Parse(columns[4])
                                             : null));

                NamedFields.Add((columns[1], columns[2]));
                break;

            case CallKey when columns.Length == CallColumnCount:
                Calls.RemoveAll(c => c.OwnerClass == columns[1] && c.Field == columns[2]);

                Calls.Add(new CallRule(columns[1], columns[2], columns[3]));
                break;

            case CallerCallKey when columns.Length == CallerCallColumnCount && columns[1].Length > 0 && columns[2].Length > 0:
                CallerCalls.RemoveAll(c => c.Function.Text == columns[1]);

                CallerCalls.Add(new CallerCallRule(GlobPattern.Parse(columns[1]), columns[2]));
                break;

            case ParameterKey when columns.Length is ParameterColumnCount or FormattedParameterColumnCount:
                AddParameter(columns[1],
                             columns[2],
                             new ParameterRule(columns[3],
                                               columns.Length == FormattedParameterColumnCount ? MemoryFieldFormat.Parse(columns[4]) : null));
                break;

            case NoFillKey when columns.Length == NoFillColumnCount:
                NoFills.Add(new NoFillRule(GlobPattern.Parse(columns[1]), Convert.ToUInt64(columns[2], 16)));
                break;

            case ReferenceKey when columns.Length is ReferenceColumnCount or MarkedReferenceColumnCount
                                   && columns[6] is AllIndex or RemainingIndex:
                References.TryAdd(columns[1], []);

                NamedFields.Add((columns[1], columns[2]));

                References[columns[1]].Add(new ReferenceRule(columns[2],
                                                             columns[3],
                                                             columns[4],
                                                             GlobPattern.Parse(columns[5]),
                                                             columns[6] == RemainingIndex,
                                                             columns.Length == MarkedReferenceColumnCount ? columns[7] : null));
                break;

            case NodeKey when columns.Length == NodeColumnCount:
                Nodes.Add(new NodeRule(GlobPattern.Parse(columns[1]), ReadType(line, columns[2]), GetOptional(columns[3])));
                break;

            case LevelKey when columns.Length == LevelColumnCount:
                Levels[ReadType(line, columns[1]) ?? throw Refuse(line)] = int.Parse(columns[2], CultureInfo.InvariantCulture);
                break;

            case TypeKey when columns.Length == TypeColumnCount:
                Types[columns[1]] = (columns[2], columns[3]);
                break;

            case ValueKey when columns.Length == FieldColumnCount:
                Values.TryAdd(columns[1], []);

                Values[columns[1]].Add(columns[2]);
                break;

            case TextKey when columns.Length == TextColumnCount:
                Texts[ReadType(line, columns[1]) ?? throw Refuse(line)] = (columns[2], columns[3]);
                break;

            case ClassTextKey when columns.Length == TextColumnCount:
                ClassTexts[columns[1]] = (columns[2], columns[3]);
                break;

            case CachedValueKey when columns.Length == CachedValueColumnCount:
                CachedValues[columns[1]] = new CachedValueRule(columns[2], columns[3], columns[4]);
                break;

            case ArgumentsKey when columns.Length == FieldColumnCount:
                Arguments.Add(new ArgumentsRule(GlobPattern.Parse(columns[1]),
                                                columns[2].Split(PartSeparator, StringSplitOptions.TrimEntries)));
                break;

            case HoBtNameKey when columns.Length == FieldColumnCount:
                HoBtNames[columns[1]] = columns[2];
                break;

            case ObjectNameKey when columns.Length == FieldColumnCount:
                ObjectNames[columns[1]] = columns[2];
                break;

            case ColumnNameKey when columns.Length == ColumnNameColumnCount:
                ColumnNames[columns[1]] = new ColumnNameRule(columns[2], columns[3], columns[4]);
                break;

            case SameColumnKey when columns.Length == ColumnNameColumnCount:
                SameColumns[columns[1]] = new ColumnNameRule(columns[2], columns[3], columns[4]);
                break;

            case KeyValueKey when columns.Length == KeyValueColumnCount:
                KeyValues[(columns[1], columns[2])] = new KeyValueRule(columns[2], columns[3], columns[4], columns[5], columns[6]);
                break;

            case KeyValueKey when columns.Length == InlineKeyValueColumnCount:
                KeyValues[(columns[1], columns[2])] = new KeyValueRule(columns[2], null, null, columns[3], columns[4]);
                break;

            case PathKey when columns.Length == PathColumnCount:
                Paths.Add(new PathRule(columns[1], columns[2], columns[3].Split(PathSeparator), columns[4]));
                break;

            case RecordKey when columns.Length is FieldColumnCount or SlotRecordColumnCount or NamedRecordColumnCount:
                Records[columns[1]] = new RecordRule(columns[2],
                                                     columns.Length >= SlotRecordColumnCount && columns[3].Length > 0 ? columns[3] : null,
                                                     columns.Length == NamedRecordColumnCount && columns[4].Length > 0 ? columns[4] : null);

                NamedFields.Add((columns[1], columns[2]));
                break;

            case ProbeKey when columns.Length is FieldColumnCount or NamedProbeColumnCount && columns[2].Length > 0:
                Probes[columns[1]] = new ProbeRule(GlobPattern.Parse(columns[2]),
                                                   columns.Length == NamedProbeColumnCount && columns[3].Length > 0 ? columns[3] : null);
                break;

            case HashRowKey when columns.Length == FieldColumnCount:
                HashRows[columns[1]] = columns[2];

                NamedFields.Add((columns[1], columns[2]));
                break;

            case ReadKey when columns.Length == FieldColumnCount:
                Reads[columns[1]] = columns[2];
                break;

            case WrittenByKey when columns.Length == FieldColumnCount:
                Writers[columns[1]] = columns[2];
                break;

            case WriterRoleKey when columns.Length == WriterRoleColumnCount:
                WriterRoles.TryAdd(columns[1], []);

                WriterRoles[columns[1]].Add(new WriterRoleRule(columns[2], GlobPattern.Parse(columns[3]), columns[4]));
                break;

            case JumpKey when columns.Length == JumpColumnCount:
                Jumps.TryAdd(columns[1], []);

                Jumps[columns[1]].Add(new JumpRule(columns[2], columns[3], GlobPattern.Parse(columns[4]), columns[5]));
                break;

            case MatchKey when columns.Length == MatchColumnCount && MemoryFieldFormat.IsFormat(columns[5]):
                MatchRules.TryAdd(columns[1], []);

                MatchRules[columns[1]].Add(new MatchRule(columns[2],
                                                         columns[3],
                                                         GlobPattern.Parse(columns[4]),
                                                         MemoryFieldFormat.Parse(columns[5])));
                break;

            case NoResultKey when columns.Length == NoResultColumnCount:
                NoResults.TryAdd(columns[1], []);

                NoResults[columns[1]].Add(new NoResultRule(columns[2], GlobPattern.Parse(columns[3]), columns[3] is [AbsentMark]));
                break;

            case var key when columns.Length == KeyColumnCount && TryReadFlag(key, out TraceTreeClassFlags flag):
                ClassFlags[columns[1]] = ClassFlags.GetValueOrDefault(columns[1]) | flag;
                break;

            default:
                throw Refuse(line);
        }
    }

    private void AddFieldRule(string line, string className, string field, string[] rule)
    {
        switch (rule)
        {
            case [SkipKey]:
                Skipped.Add((className, field, null));
                break;

            case [SkipKey, var stage]:
                Skipped.Add((className, field, stage));
                break;

            case [CollapseUnusedKey]:
                CollapseUnusedFields.Add((className, field, null));
                break;

            case [CollapseUnusedKey, var stage]:
                CollapseUnusedFields.Add((className, field, stage));
                break;

            case [IdleKey, var path]:
                IdleFields[(className, field)] = path;
                break;

            case [ValueKey, var replaced]:
                AddValue(className, field);

                Replacements[(className, field)] = replaced;
                break;

            case [var key] when TryReadFlag(key, out TraceTreeFieldDisplayType displayType):
                if (displayType == TraceTreeFieldDisplayType.Value)
                {
                    AddValue(className, field);
                }

                DisplayTypes[(className, field)] = displayType;

                FlaggedFields.Add(field);
                break;

            case [var key] when TryReadFlag(key, out TraceTreeFieldDirection direction):
                FieldDirections[(className, field)] = direction;

                FlaggedFields.Add(field);
                break;

            case [CurrentKey]:
                Currents[className] = new CurrentRule(field, null);
                break;

            case [CurrentKey, var list]:
                Currents[className] = new CurrentRule(field, list);
                break;

            case [CurrentKey, var list, var startField]:
                Currents[className] = new CurrentRule(field, list, startField);
                break;

            case [StackKey]:
                Stacks[className] = field;
                break;

            case [StepKey]:
                Steps[className] = new StepRule(field, null);
                break;

            case [OnKey]:
                break;

            case [StepKey, var turnedOn]:
                Steps[className] = new StepRule(field, turnedOn);
                break;

            case [VariantKey]:
                Variants[className] = field;
                break;

            case [NameFromKey]:
                NameSources[className] = field;
                break;

            case [NestKey, var label]:
                Nests[(className, field)] = label;
                break;

            case [ElementKey, var name]:
                ElementNames[(className, field)] = name;
                break;

            case [OutputKey, var pattern]:
                Outputs.TryAdd(className, []);

                Outputs[className].Add(new OutputRule(field, GlobPattern.Parse(pattern)));
                break;

            case [PanelKey, var name, var endField]:
                Panels[(className, field)] = new PanelRule(name, endField);
                break;

            case [PositionKey, var side] when TryReadFlag(side, out TraceTreeNodePosition position):
                NodePositions[(className, field)] = position;
                break;

            case [OrdinalKey, var number] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal):
                Ordinals[(className, field)] = ordinal;
                break;

            case [var key] when TryReadFlag(key, out TraceTreeFieldFlags flag):
                FieldFlags[(className, field)] = FieldFlags.GetValueOrDefault((className, field)) | flag;

                FlaggedFields.Add(field);
                break;

            default:
                throw Refuse(line);
        }
    }

    private void AddValue(string className, string field)
    {
        Properties.TryAdd(className, []);

        Properties[className].Add(field);

        DisplayTypes[(className, field)] = TraceTreeFieldDisplayType.Value;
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

    private static IReadOnlyList<string> AsList(IEnumerable<string> classNames) => classNames as IReadOnlyList<string> ?? [.. classNames];

    private static void AddDistinct(List<string> list, List<string> items)
    {
        foreach (var item in items)
        {
            if (!list.Contains(item))
            {
                list.Add(item);
            }
        }
    }

    private static bool IsStageRule(HashSet<(string Class, string Field, string? Stage)> rules,
                                    string? stage,
                                    IEnumerable<string> classNames,
                                    string field)
    {
        if (rules.Count == 0)
        {
            return false;
        }

        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if (rules.Contains((list[index], field, null)) || (stage is not null && rules.Contains((list[index], field, stage))))
            {
                return true;
            }
        }

        return false;
    }

    private bool Has(IEnumerable<string> classNames, TraceTreeClassFlags flag)
    {
        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if ((ClassFlags.GetValueOrDefault(list[index]) & flag) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private bool Has(IEnumerable<string> classNames, string field, TraceTreeFieldFlags flag)
    {
        if (!FlaggedFields.Contains(field))
        {
            return false;
        }

        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if ((FieldFlags.GetValueOrDefault((list[index], field)) & flag) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static T? Find<T>(Dictionary<(string Class, string Field), T> rules, IEnumerable<string> classNames, string field)
        where T : struct
    {
        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if (rules.TryGetValue((list[index], field), out var rule))
            {
                return rule;
            }
        }

        return null;
    }

    private bool IsObjectField(IEnumerable<string> classNames, string field)
    {
        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            var key = (list[index], field);

            if (Nests.ContainsKey(key)
                || Panels.ContainsKey(key)
                || NodePositions.ContainsKey(key)
                || FieldFlags.ContainsKey(key)
                || FieldDirections.ContainsKey(key)
                || DisplayTypes.GetValueOrDefault(key, TraceTreeFieldDisplayType.Value) != TraceTreeFieldDisplayType.Value)
            {
                return true;
            }
        }

        return false;
    }

    private void AddParameter(string function, string parameter, ParameterRule rule)
    {
        if (!function.Contains(WildcardCharacter))
        {
            Parameters[(function, parameter)] = rule;

            return;
        }

        ParameterPatterns.RemoveAll(p => p.Function.Text == function && p.Parameter == parameter);

        ParameterPatterns.Add(new ParameterPatternRule(GlobPattern.Parse(function), parameter, rule));
    }

    private ParameterRule? FindParameter(string function, string parameter)
    {
        ParameterPatternRule? found = null;

        foreach (var pattern in ParameterPatterns)
        {
            if (pattern.Parameter == parameter
                && pattern.Function.Matches(function)
                && (found is null || pattern.Function.Score > found.Function.Score))
            {
                found = pattern;
            }
        }

        return found?.Rule;
    }

    private static T? Find<T>(Dictionary<string, T> rules, IEnumerable<string> classNames) where T : class
    {
        if (rules.Count == 0)
        {
            return null;
        }

        var list = AsList(classNames);

        for (var index = 0; index < list.Count; index++)
        {
            if (rules.TryGetValue(list[index], out var rule) && rule is not null)
            {
                return rule;
            }
        }

        return null;
    }

    private static void AddStageRule(Dictionary<string, HashSet<TraceTreeNodeType>> rules, string stage, TraceTreeNodeType type)
    {
        rules.TryAdd(stage, []);

        rules[stage].Add(type);
    }

    private static string? GetPart(string key, Func<string, string?> getKey)
        => key.Length > 1 && key[0] == LiteralMark && key[^1] == LiteralMark ? key[1..^1] : getKey(key);

    private List<string> GetValues(IEnumerable<string> classNames)
    {
        var list = AsList(classNames);

        List<string> values = [];

        for (var index = 0; index < list.Count; index++)
        {
            if (Values.TryGetValue(list[index], out var fields))
            {
                values.AddRange(fields);
            }
        }

        return values;
    }

    private static bool IsTemplate(string text) => text.Contains(PlaceholderStart);

    private static TraceTreeNodeType? ReadType(string line, string text)
        => text.Length == 0
            ? null
            : Enum.TryParse<TraceTreeNodeType>(text.Replace(WordSeparator, string.Empty, StringComparison.Ordinal), out var type)
                ? type
                : throw Refuse(line);

    private static TraceTreeDirection ReadDirection(string line, string text)
        => Enum.TryParse<TraceTreeDirection>(text.Replace(WordSeparator, string.Empty, StringComparison.Ordinal), out var direction)
            ? direction
            : throw Refuse(line);

    private static bool TryReadFlag<T>(string text, out T flag) where T : struct, Enum
    {
        flag = default;

        return text is [var first, ..]
               && char.IsLetter(first)
               && Enum.TryParse(text.Replace(WordSeparator, string.Empty, StringComparison.Ordinal), out flag)
               && Enum.IsDefined(flag);
    }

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

    private static ObjectBadge ReadBadge(string line, string name, string stage)
        => name.Length > 0 && TryReadFlag(stage, out ObjectStage value)
            ? ObjectCategoryTable.Default.GetBadge(name, value)
            : throw Refuse(line);

    private static InvalidDataException Refuse(string line)
        => new($"{DefinitionFile.GetFileName(TreeFileType)} has a line it cannot read: {line}");

    private static TraceTreeDefinition ReadDefault() => DefinitionFile.Read(TreeFileType, Read);

    private static List<List<TemplateToken>> GetTemplate(string template)
        => Templates.TryGetValue(template, out var parts)
            ? parts
            : Templates.GetOrAdd(template,
                                 [.. template.Split(PartSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                                             .Select(ParsePart)]);

    private static List<TemplateToken> ParsePart(string part)
    {
        var tokens = new List<TemplateToken>();

        var start = 0;

        foreach (Match match in Token().Matches(part))
        {
            if (match.Index > start)
            {
                tokens.Add(new TemplateToken(part[start..match.Index], null, null, null));
            }

            if (match.Groups[OptionalGroup].Success)
            {
                tokens.Add(new TemplateToken(null, ParsePart(match.Groups[OptionalGroup].Value), null, null));
            }
            else if (match.Groups[KeyGroup].Value is [AbsentMark, .. var absent])
            {
                tokens.Add(new TemplateToken(null, null, absent.Trim(), null));
            }
            else
            {
                var keys = match.Groups[KeyGroup].Value.Split(AlternativeSeparator, StringSplitOptions.TrimEntries);

                tokens.Add(new TemplateToken(null, null, null, keys));
            }

            start = match.Index + match.Length;
        }

        if (start < part.Length)
        {
            tokens.Add(new TemplateToken(part[start..], null, null, null));
        }

        return tokens;
    }

    private static string? FormatPart(List<TemplateToken> tokens, Func<string, string?> getKey)
    {
        var isComplete = true;

        var text = new StringBuilder();

        foreach (var token in tokens)
        {
            if (token.Text is { } literal)
            {
                text.Append(literal);
            }
            else if (token.Optional is { } optional)
            {
                text.Append(FormatPart(optional, k => getKey(k) is { } v && !IsZeroOrLess(v) ? v : null));
            }
            else if (token.Absent is { } absent)
            {
                isComplete &= getKey(absent) is not { Length: > 0 };
            }
            else
            {
                var value = GetFirstPart(token.Keys!, getKey);

                isComplete &= value is not null;

                text.Append(value);
            }
        }

        return isComplete ? text.ToString() : null;
    }

    private static string? GetFirstPart(string[] keys, Func<string, string?> getKey)
    {
        foreach (var key in keys)
        {
            if (GetPart(key, getKey) is { Length: > 0 } value)
            {
                return value;
            }
        }

        return null;
    }

    private static bool IsZeroOrLess(string value)
        => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number <= 0;

    [GeneratedRegex(@"\[([^\]]*)\]|\{([^}]+)\}")]
    private static partial Regex Token();

    internal sealed record NodeRule(GlobPattern Class, TraceTreeNodeType? Type, string? NamingField);

    internal sealed record InterfaceRule(string OwnerClass, string OffsetClass, string OffsetField, string Label);

    internal sealed record RunValuesRule(string ProgramField, string ValuesField, string OperandsField, string? DirectField);

    internal sealed record RowValueRule(string SlotField, string? IndexField, string RowsField, string ValueClass, string Label);

    internal sealed record WriterRoleRule(string Field, GlobPattern Writer, string Label);

    internal sealed record NameRule(GlobPattern Function, int ObjectSlot, int NameSlot);

    internal sealed record FillRule(GlobPattern Function, int ObjectSlot, int TargetSlot, string? Label);

    internal sealed record FillWriterRule(GlobPattern Function, int TargetSlot, GlobPattern Caller, FillSlot CallerSlot);

    /// <summary>
    /// A Fill Inside rule, or a Fill Within rule when IsDirect is false: the call to Function can then be made at any
    /// depth inside the call to Caller.
    /// </summary>
    internal sealed record InsideFillRule(GlobPattern Function, int TargetSlot, GlobPattern Caller, FillSlot CallerSlot, string? Label)
    {
        internal bool IsDirect { get; init; } = true;
    }

    internal sealed record FillSlot(int Slot, string? Field);

    internal sealed record LocalRule(string OwnerClass, string Field, string ClassName, GlobPattern? OwnerFunction = null);

    internal sealed record CallRule(string OwnerClass, string Field, string Function);

    internal sealed record CallerCallRule(GlobPattern Function, string Field);

    internal sealed record ParameterRule(string Name, MemoryFieldFormat? Format);

    internal sealed record PathRule(string Name, string Class, string[] FieldPath, string Value);

    internal sealed record NoFillRule(GlobPattern Function, ulong ReturnValue);

    internal sealed record OutputRule(string Field, GlobPattern Condition);

    internal sealed record PanelRule(string Name, string EndField);

    internal sealed record ContainerRule(string? Title, string? Colour, string? Icon, ObjectBadge? Badge = null);

    internal sealed record FillValuesRule(string TypeField, int Stride, string? DetailsField = null);

    internal sealed record ArgumentsRule(GlobPattern Function, string[] Names);

    internal sealed record JumpRule(string Field, string ConditionField, GlobPattern Condition, string Text);

    internal sealed record MatchRule(string Field, string ConditionField, GlobPattern Condition, MemoryFieldFormat Format);

    internal sealed record ColumnNameRule(string OrdinalField, string OwnerClass, string HoBtField);

    internal sealed record KeyValueRule(string ValueField, string? LengthField, string? CountField, string OwnerClass, string HoBtField);

    internal sealed record RecordRule(string Field, string? SlotField, string? Name = null);

    internal sealed record ProbeRule(GlobPattern Function, string? Name = null);

    internal sealed record CachedValueRule(string VariantField, string TypeField, string ValueField);

    internal sealed record EvaluationStackRule(string StackField, string ProgramField, string DepthField);

    internal sealed record StepRule(string Field, string? TurnedOn);

    internal sealed record HeadingRule(string[] Names, string? Text);

    internal sealed record CurrentRule(string Field, string? List, string? StartField = null)
    {
        public string[] ListPath { get; } = List?.Split(PathSeparator) ?? [];
    }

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

    private sealed record ParameterPatternRule(GlobPattern Function, string Parameter, ParameterRule Rule);

    private sealed record TemplateToken(string? Text, List<TemplateToken>? Optional, string? Absent, string[]? Keys);
}
