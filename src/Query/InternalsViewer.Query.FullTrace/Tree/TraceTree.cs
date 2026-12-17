using System.Collections.Concurrent;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Query.FullTrace.Compilation;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.Helpers;

namespace InternalsViewer.Query.FullTrace.Tree;

public sealed partial class TraceTree : IMemoryNameLookup
{
    public const int AllStages = -1;

    private const int NoStage = -1;

    private const string ReturnValueName = "Return Value";

    private const string ArgumentName = "Argument";

    private const string ScopeSeparator = "::";

    private TraceTree(MemoryHistoryStore store,
                      Func<ulong, TracePosition, string?> getClass,
                      Func<ulong, string?> getSymbol,
                      TraceCompilation compilation,
                      IReadOnlyDictionary<ulong, string> names,
                      IReadOnlyList<(ulong Source, ulong Target, TracePosition Position, string? Label)> fills,
                      uint threadId,
                      TracePosition fromPosition,
                      TracePosition toPosition,
                      List<TraceStage> stages,
                      List<TraceTreeObject> objects,
                      List<TraceTreeChange> changes,
                      IReadOnlyDictionary<ulong, ulong> references,
                      IReadOnlyDictionary<ulong, (ulong Value, TracePosition Position)> boundValues,
                      IReadOnlyList<TracePoint> rowPoints)
    {
        Store = store;

        RowPoints = rowPoints;

        References = references;

        BoundValues = boundValues;

        GetClass = getClass;

        GetSymbol = getSymbol;

        Compilation = compilation;

        Names = names;

        Fills = fills;

        ThreadId = threadId;

        FromPosition = fromPosition;

        ToPosition = toPosition;

        Stages = stages;

        Objects = objects;

        Changes = changes;

        StageParents = [.. stages.Select((s, i) => FindStage(stages, s.Span.From.Position, i))];

    }

    public uint ThreadId { get; }

    public TracePosition FromPosition { get; }

    public TracePosition ToPosition { get; }

    public TracePoint? RunPoint => RowPoints.Count > 0 ? RowPoints[0] : null;

    public IReadOnlyList<TracePoint> RowPoints { get; }

    public IReadOnlyList<TraceStage> Stages { get; }

    public IReadOnlyList<TraceTreeObject> Objects { get; }

    public IReadOnlyList<TraceTreeChange> Changes { get; }

    internal MemoryHistoryStore Store { get; }

    internal Func<ulong, TracePosition, string?> GetClass { get; }

    internal Func<ulong, string?> GetSymbol { get; }

    internal TraceCompilation Compilation { get; }

    internal IReadOnlyList<(ulong Source, ulong Target, TracePosition Position, string? Label)> Fills { get; }

    internal Func<ulong, TracePosition, string?> GetRecord { get; private init; } = (_, _) => null;

    internal Func<ulong, int, TracePosition, string?> GetBufferRecord { get; private init; } = (_, _, _) => null;

    internal Func<TraceSpan, GlobPattern, Func<TraceSpan, bool>, List<TracePageProbe>> GetSpanProbes { get; private init; }
        = (_, _, _) => [];

    private ConcurrentDictionary<(ulong Owner, string ClassName), TracePageProbe[]> Probes { get; } = new();

    internal MemoryHistoryLabelResolver Labels => field ??= new MemoryHistoryLabelResolver(Store, null, 0);

    internal ConcurrentDictionary<TraceHashPartitionKey, TraceHashPartition> HashPartitions { get; } = new();

    internal ConcurrentDictionary<ulong, List<(int Block, TraceSortPartType Type)>> SortPages { get; } = new();

    internal Func<ulong, List<(int Block, TraceSortPartType Type)>> GetSortPages { get; private init; } = _ => [];

    internal Func<ulong, string?> GetHoBtName { get; private init; } = _ => null;

    internal Func<int, string?> GetObjectName { get; private init; } = _ => null;

    internal Func<ulong, int, string?> GetColumnName { get; private init; } = (_, _) => null;

    internal Func<ulong, int, TypeInfo?> GetKeyType { get; private init; } = (_, _) => null;

    internal Func<ulong, bool> IsCompressed { get; private init; } = _ => false;

    internal Func<ulong, string?> GetStaticClass { get; private init; } = _ => null;

    internal Func<ulong, string?> GetVtableClassName { get; private init; } = _ => null;

    internal IReadOnlyList<(ulong Writer, ulong Target, TracePosition Position)> Writers { get; private init; } = [];

    private Dictionary<(ulong Owner, string Field), TraceTreeLocal[]> Locals { get; init; } = [];

    private TraceTreeCallMap Calls { get; init; } = TraceTreeCallMap.Empty;

    internal IReadOnlyDictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)> IteratorWrappers { get; private init; }
        = new Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>();

    private IReadOnlyDictionary<ulong, string> Names { get; }

    internal TraceTreeDefinition Definition => FixedDefinition ?? TraceTreeDefinition.Default;

    private IReadOnlyDictionary<ulong, ulong> References { get; }

    private IReadOnlyDictionary<ulong, (ulong Value, TracePosition Position)> BoundValues { get; }

    private Dictionary<ulong, ulong> BoundReferences
        => field ??= BoundValues.GroupBy(b => b.Value.Value).ToDictionary(g => g.Key, g => g.MinBy(b => b.Value.Position).Key);

    private int[] StageParents { get; }

    private ConcurrentDictionary<ulong, string?> VtableClasses { get; } = new();

    private ConcurrentDictionary<(ulong Target, string WriterClass), bool> WrittenTargets { get; } = new();

    private ConcurrentDictionary<string, IReadOnlyList<string>> RuleClasses { get; } = new();

    private ConcurrentDictionary<(string ClassName, int Root), HashSet<string>> DefaultFields { get; } = new();

    private ConcurrentDictionary<(int Block, int Offset), TracePosition> FirstWrites { get; } = new();

    private ConcurrentDictionary<string, List<(string Field, string Function)>> CallFields { get; } = new();

    private ConcurrentDictionary<(string Signature, string ClassName), TraceTreeTemplateFields> TemplateFields { get; } = new();

    private ConcurrentDictionary<(string ClassName, string Field), string?> CallFunctions { get; } = new();

    private ConcurrentDictionary<(string ClassName, int Root), List<List<string>>> CallChains { get; } = new();

    private ConcurrentDictionary<(string Function, string Parameter), string> ParameterNames { get; } = new();

    private ConcurrentDictionary<(string OwnerPath, string Field), string> ObjectPaths { get; } = new();

    private TraceTreeDefinition? FixedDefinition { get; init; }

    private TraceTreeDefinition? CacheDefinition { get; set; }

    internal static TraceTree Build(MemoryHistoryStore store,
                                    TraceStage compile,
                                    IReadOnlyList<TraceStage> stages,
                                    IEnumerable<(ulong Address, string ClassName, uint Thread, TracePosition Position)> constructions,
                                    Func<ulong, TracePosition, string?> getClass,
                                    IReadOnlyDictionary<ulong, ulong>? references = null,
                                    Func<ulong, string?>? getSymbol = null,
                                    TraceCompilation? compilation = null,
                                    IReadOnlyDictionary<ulong, string>? names = null,
                                    Func<uint, TracePosition, TracePosition, IReadOnlyList<TracePoint>>? getRows = null,
                                    IReadOnlyList<(ulong Source, ulong Target, TracePosition Position, string? Label)>? fills = null,
                                    IReadOnlyDictionary<ulong, (ulong Value, TracePosition Position)>? boundValues = null,
                                    Func<ulong, TracePosition, string?>? getRecord = null,
                                    Func<ulong, int, TracePosition, string?>? getBufferRecord = null,
                                    IReadOnlyList<(ulong Writer, ulong Target, TracePosition Position)>? writers = null,
                                    IReadOnlyDictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>?
                                        iteratorWrappers = null,
                                    Func<ulong, string?>? getHoBtName = null,
                                    Func<int, string?>? getObjectName = null,
                                    Func<ulong, int, string?>? getColumnName = null,
                                    Func<ulong, List<(int Block, TraceSortPartType Type)>>? getSortPages = null,
                                    Func<ulong, string?>? getStaticClass = null,
                                    Func<ulong, int, TypeInfo?>? getKeyType = null,
                                    Func<ulong, bool>? isCompressed = null,
                                    TraceTreeDefinition? definition = null,
                                    Func<ulong, string?>? getVtableClass = null,
                                    List<TraceTreeLocal>? locals = null,
                                    TraceTreeCallMap? calls = null,
                                    Func<TraceSpan, GlobPattern, Func<TraceSpan, bool>, List<TracePageProbe>>? getProbes = null)
    {
        var thread = compile.ThreadId;

        var from = GetStart(compile, stages);

        var execution = GetExecution(compile, stages);

        var shutdown = execution is null ? null : GetShutdown(execution, stages);

        var end = shutdown?.Span.From.Position ?? execution?.Span.To.Position ?? compile.Span.To.Position;

        var to = shutdown?.Span.To.Position ?? end;

        var bindFrom = execution?.Span.From.Position ?? to;

        var windowStages = stages.Where(s => s.ThreadId == thread && from <= s.Span.From.Position && s.Span.To.Position <= end)
                                 .OrderBy(s => s.Span.From.Position)
                                 .ThenByDescending(s => s.Span.To.Position)
                                 .ToList();

        if (shutdown is not null && windowStages.FindIndex(s => s.Role == TraceStageRole.Run) is >= 0 and var run)
        {
            windowStages[run] = windowStages[run] with { Span = windowStages[run].Span with { To = shutdown.Span.From } };
        }

        var rowPoints = windowStages.Find(s => s.Role == TraceStageRole.Run) is { } runStage
            ? getRows?.Invoke(thread, runStage.Span.From.Position, runStage.Span.To.Position) ?? []
            : [];

        var rules = definition ?? TraceTreeDefinition.Default;

        foreach (var (name, stageName) in rules.Sections)
        {
            if (windowStages.FindIndex(s => s.Name == stageName) is >= 0 and var index)
            {
                windowStages.Insert(index, windowStages[index] with { Name = name, Role = TraceStageRole.None, IsSection = true });
            }
        }

        var inWindow = constructions.Where(c => c.Thread == thread && from <= c.Position && c.Position < to)
                                    .Where(c => c.Position >= bindFrom || !rules.IsExecution(rules.GetNodeType(c.ClassName)))
                                    .OrderBy(c => c.Position)
                                    .ToList();

        var writes = new Dictionary<int, MemoryHistoryWrite>();

        var objects = TraceTreeObjectReader.Read(store, inWindow, rules.GetNodeType, rules.IsExecution, writes);

        var changes = writes.Values
                            .Where(w => from <= w.Position && w.Position < to)
                            .GroupBy(w => (w.ReplayNodeIndex, w.CallIndex))
                            .Select(g => g.MinBy(w => w.Position))
                            .Select(w => new TraceTreeChange(store.GetPoint(w.Index), w.ReplayNodeIndex, w.CallIndex))
                            .OrderBy(c => c.Point.Position)
                            .ToList();

        return new TraceTree(store,
                             getClass,
                             getSymbol ?? (_ => null),
                             compilation ?? TraceCompilation.Empty,
                             names ?? new Dictionary<ulong, string>(),
                             fills ?? [],
                             thread,
                             from,
                             to,
                             windowStages,
                             objects,
                             changes,
                             references ?? new Dictionary<ulong, ulong>(),
                             boundValues ?? new Dictionary<ulong, (ulong Value, TracePosition Position)>(),
                             rowPoints)
        {
            GetRecord = getRecord ?? ((_, _) => null),
            GetBufferRecord = getBufferRecord ?? ((_, _, _) => null),
            GetSpanProbes = getProbes ?? ((_, _, _) => []),
            Writers = writers ?? [],
            IteratorWrappers = iteratorWrappers ?? new Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>(),
            GetHoBtName = getHoBtName ?? (_ => null),
            GetObjectName = getObjectName ?? (_ => null),
            GetColumnName = getColumnName ?? ((_, _) => null),
            GetSortPages = getSortPages ?? (_ => []),
            GetStaticClass = getStaticClass ?? (_ => null),
            GetKeyType = getKeyType ?? ((_, _) => null),
            IsCompressed = isCompressed ?? (_ => false),
            FixedDefinition = definition,
            Locals = (locals ?? []).GroupBy(l => (l.Owner, l.Field)).ToDictionary(g => g.Key, g => g.OrderBy(l => l.From).ToArray()),
            Calls = calls ?? TraceTreeCallMap.Empty,
            GetVtableClassName = getVtableClass ?? (v => getSymbol?.Invoke(v) is { } symbol ? VtableResolver.GetClassName(symbol) : null)
        };
    }

    public int GetStageParent(int stage) => StageParents[stage];

    public TraceTreeChange? GetLatestChange(TracePosition position)
    {
        var low = 0;

        var high = Changes.Count;

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (Changes[middle].Point.Position <= position)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low > 0 ? Changes[low - 1] : null;
    }

    public static TraceTree? GetRunTree(IReadOnlyList<TraceTree> trees, TracePosition? position)
    {
        var runs = trees.Where(t => t.Stages.Any(s => s.Role == TraceStageRole.Run)).ToList();

        return position is { } at ? runs.Find(t => at <= t.ToPosition) ?? runs.LastOrDefault() : runs.FirstOrDefault();
    }

    public bool IsUnit(int stage) => Stages[stage].IsUnit;

    public TraceTreeDirection GetDirection(int root)
        => Definition.GetDirection(root == AllStages ? null : Stages[root].Name);

    public bool IsBadgeHidden(string badge) => Definition.IsBadgeHidden(badge);

    public int GetStage(TracePosition position)
    {
        var found = NoStage;

        for (var index = 0; index < Stages.Count; index++)
        {
            if (!Stages[index].IsSection && Stages[index].Span.From.Position <= position && position < Stages[index].Span.To.Position)
            {
                found = index;
            }
        }

        return found;
    }

    public int GetUnit(TracePosition position)
    {
        var found = NoStage;

        for (var index = 0; index < Stages.Count; index++)
        {
            if (IsUnit(index) && Stages[index].Span.From.Position <= position && position <= Stages[index].Span.To.Position)
            {
                found = index;
            }
        }

        if (found >= 0)
        {
            return found;
        }

        for (var index = 0; index < Stages.Count && Stages[index].Span.From.Position <= position; index++)
        {
            if (IsUnit(index))
            {
                found = index;
            }
        }

        return found < 0 && Stages.Count > 0 ? 0 : found;
    }

    public bool IsWithin(int stage, int root)
    {
        if (root == AllStages)
        {
            return true;
        }

        for (var current = stage; current >= 0; current = GetStageParent(current))
        {
            if (current == root)
            {
                return true;
            }
        }

        return false;
    }

    public TracePoint GetResultPoint(int stage)
    {
        if (Stages[stage].Role == TraceStageRole.Run && RunPoint is { } point)
        {
            return point;
        }

        var isExecution = Stages[stage].Role == TraceStageRole.Execution;

        for (var index = stage + 1; index < Stages.Count; index++)
        {
            if (GetStageParent(index) == stage && (!isExecution || Stages[index].Role == TraceStageRole.Run))
            {
                return Stages[index].Span.From;
            }
        }

        return Stages[stage].Span.To;
    }

    public int GetLatestStage(TracePosition position)
    {
        if (GetStage(position) is >= 0 and var stage)
        {
            return stage;
        }

        var latest = NoStage;

        for (var index = 0; index < Stages.Count && Stages[index].Span.From.Position <= position; index++)
        {
            if (!Stages[index].IsSection && (latest < 0 || Stages[index].Span.To.Position >= Stages[latest].Span.To.Position))
            {
                latest = index;
            }
        }

        return latest < 0 && Stages.Count > 0 ? 0 : latest;
    }

    public TracePosition Clamp(TracePosition position)
        => position < FromPosition ? FromPosition : position > ToPosition ? ToPosition : position;

    public TracePosition Clamp(TracePosition position, int root)
    {
        if (root == AllStages)
        {
            return Clamp(position);
        }

        var from = Stages[root].Span.From.Position;

        var to = GetEnd(root);

        return position < from ? from : position > to ? to : position;
    }

    public TracePosition GetEnd(int root) => Stages[root].Role == TraceStageRole.Run ? ToPosition : Stages[root].Span.To.Position;

    public TraceTreeSnapshot GetSnapshot(TracePosition position,
                                         int root = AllStages,
                                         TraceTreeFields? fields = null,
                                         MemoryHistoryLabelResolver? labels = null,
                                         TracePosition? flowsAfter = null)
    {
        var shown = (fields ?? TraceTreeFields.Default).Bind(this);

        var snapshot = CreateBuilder(Clamp(position, root), root, shown, labels ?? Labels, flowsAfter, position).Build();

        return IsRunTree(root) ? snapshot with { Nodes = GetRunStructure(root, shown).Apply(snapshot.Nodes) } : snapshot;
    }

    public IReadOnlyList<string> GetRuleClasses(string className)
        => RuleClasses.TryGetValue(className, out var classes)
            ? classes
            : RuleClasses.GetOrAdd(className, ReadRuleClasses(className));

    public List<TraceTreeFieldDisplayType> GetDisplayTypes(string className, string field)
    {
        var classes = GetRuleClasses(className);

        var found = Store.Layout.GetFields(className).Find(f => f.Name == field);

        var isObject = Definition.GetLocal(classes, field) is not null
                       || (found is not null && Definition.GetLinkField(classes, found).Target is not null);

        var isArray = found is { IsArray: true } or { IsObjectArray: true } or { IsPointerArray: true } or { NextField: not null };

        return
        [
            .. Enum.GetValues<TraceTreeFieldDisplayType>()
                   .Where(t => t switch
                   {
                       TraceTreeFieldDisplayType.Value => true,
                       TraceTreeFieldDisplayType.Table => isObject && isArray,
                       _ => isObject
                   })
        ];
    }

    public IReadOnlyList<TraceTreeFieldChoice> GetFieldChoices(string className, int root = AllStages)
    {
        var classes = GetRuleClasses(className);

        var stage = root == AllStages ? null : Stages[root].Name;

        var properties = Definition.GetProperties(classes).ToHashSet();

        var current = Definition.GetCurrentField(classes);

        var isHiddenType = Definition.IsHiddenType(stage, className);

        var headings = Definition.GetHeadings(classes);

        var names = new HashSet<string>(headings);

        var choices = headings.Skip(1).Select(h => new TraceTreeFieldChoice(h, true)).ToList();

        foreach (var structure in Store.Layout.GetClassNames(className).Select(Store.Layout.GetStructure))
        {
            foreach (var field in structure.Fields.Where(f => !f.IsText && names.Add(f.Name)))
            {
                var isFollowed = Definition.GetLinkField(classes, field).Target is not null
                                 || Definition.IsLinkOnly(classes, field.Name)
                                 || (Store.Layout.IsClass(className, Store.Layout.RowsetIterator.ManagerClassName)
                                     && field.Name == Store.Layout.RowsetIterator.ManagerBufferField.Name);

                var isDefault = field.Name == TraceTreeFields.ValueField
                                || (isFollowed
                                        ? !isHiddenType
                                          && !Definition.IsSkipped(stage, classes, field.Name)
                                          && !Definition.IsOptional(classes, field.Name)
                                          && !Definition.IsStartedOff(stage, classes, field.Name)
                                        : properties.Contains(field.Name) || field.Name == current);

                choices.Add(new TraceTreeFieldChoice(field.Name, isDefault));
            }
        }

        foreach (var local in Definition.GetLocals(classes).Where(l => names.Add(l.Field)))
        {
            var isDefault = !isHiddenType
                            && !Definition.IsSkipped(stage, classes, local.Field)
                            && !Definition.IsOptional(classes, local.Field)
                            && !Definition.IsStartedOff(stage, classes, local.Field);

            choices.Add(new TraceTreeFieldChoice(local.Field, isDefault));
        }

        choices.AddRange(GetParameterChoices(className).Select(c => c.Choice).Where(c => names.Add(c.Name)));

        return choices;
    }

    internal HashSet<string> GetDefaultFields(string className, int root)
    {
        ClearStaleCaches();

        return DefaultFields.TryGetValue((className, root), out var fields)
            ? fields
            : DefaultFields.GetOrAdd((className, root), [.. GetFieldChoices(className, root).Where(c => c.IsDefault).Select(c => c.Name)]);
    }

    internal TracePosition GetFirstWrite(int block, int offset)
        => FirstWrites.TryGetValue((block, offset), out var position)
            ? position
            : FirstWrites.GetOrAdd((block, offset), FindFirstWrite(block, offset));

    public TraceTreeTemplateFields GetTemplateFields(TraceTreeTemplateLayer templates, string className)
        => templates.IsEmpty
            ? TraceTreeTemplateFields.Empty
            : TemplateFields.TryGetValue((templates.Signature, className), out var fields)
                ? fields
                : TemplateFields.GetOrAdd((templates.Signature, className), ReadTemplateFields(templates, className));

    public List<(string Field, string Function)> GetCallFields(string className)
        => CallFields.TryGetValue(className, out var fields)
            ? fields
            : CallFields.GetOrAdd(className, ReadCallFields(GetRuleClasses(className)));

    public List<TraceTreeCallChoice> GetCallChoices(string className)
        => [.. GetCallFields(className).Select(c => GetCallChoice(c.Field, c.Function))];

    public string GetParameterName(string function, string parameter)
    {
        ClearStaleCaches();

        return ParameterNames.TryGetValue((function, parameter), out var name)
            ? name
            : ParameterNames.GetOrAdd((function, parameter), ReadParameterName(function, parameter));
    }

    public List<TraceTreeStackCall> GetCurrentCalls(ulong address, string className, TracePosition at)
    {
        if (address == 0)
        {
            return [];
        }

        var end = Store.GetBlock(address, at) is >= 0 and var block
            ? Store.Blocks[block].Address + (ulong)Store.Blocks[block].Size
            : address + 1;

        var classes = GetRuleClasses(className);

        return Calls.GetStack(at).FindAll(c => address <= c.Instance && c.Instance < end && IsCallOn(c.ClassName, className, classes));
    }

    internal RowIdentifier? GetProbe(ulong address, string className, TracePosition at)
    {
        var probes = GetProbes(address, className);

        var next = SortedSearch.FirstAfter(probes, at, static p => p.Point.Position);

        return next > 0 ? probes[next - 1].Row : null;
    }

    internal TracePageProbe[] GetProbes(ulong owner, string className)
        => Probes.GetOrAdd((owner, className), k => ReadProbes(k.Owner, k.ClassName));

    public TraceTreeStackCall? GetNearestCall(ulong address, string className, TracePosition at)
    {
        if (address == 0)
        {
            return null;
        }

        var block = Store.GetBlock(address, at) is >= 0 and var found ? Store.Blocks[found] : null;

        var end = block is null ? address + 1 : block.Address + (ulong)block.Size;

        var classes = GetRuleClasses(className);

        var calls = Calls.GetClassCalls(className, c => IsCallOn(c, className, classes));

        var next = SortedSearch.FirstAfter(calls, at, static c => c.Span.From.Position);

        for (var index = next - 1; index >= 0 && (block is null || calls[index].Span.From.Position >= block.FromPosition); index--)
        {
            if (address <= calls[index].Instance && calls[index].Instance < end)
            {
                return calls[index];
            }
        }

        for (var index = next; index < calls.Length && (block is null || calls[index].Span.From.Position <= block.ToPosition); index++)
        {
            if (address <= calls[index].Instance && calls[index].Instance < end)
            {
                return calls[index];
            }
        }

        return null;
    }

    public bool IsCurrentCallOn(string className) => Definition.IsCurrentCallOn(GetRuleClasses(className));

    public bool IsSummary(string className) => Definition.IsSummary(GetRuleClasses(className));

    public bool IsSummary(string className, TraceTreeTemplateLayer templates)
        => GetRuleClasses(className) is var classes
           && (Definition.IsSummary(classes) || templates.IsSummary(classes))
           && !templates.IsExpanded(classes);

    public bool IsCopy(string className, string field) => Definition.IsCopy(GetRuleClasses(className), field);

    public bool IsRight(string className, string field) => Definition.IsRight(GetRuleClasses(className), field);

    public bool IsLeft(string className, string field) => Definition.IsLeft(GetRuleClasses(className), field);

    public int? GetOrdinal(string className, string field) => Definition.GetOrdinal(GetRuleClasses(className), field);

    public List<List<string>> GetCallChains(string className, int root)
        => CallChains.TryGetValue((className, root), out var chains)
            ? chains
            : CallChains.GetOrAdd((className, root), ReadCallChains(className, root));

    private List<List<string>> ReadCallChains(string className, int root)
    {
        var classes = GetRuleClasses(className);

        var from = root == AllStages ? FromPosition : Stages[root].Span.From.Position;

        var to = root == AllStages ? ToPosition : GetEnd(root);

        var chains = new List<List<string>>();

        var keys = new HashSet<string>();

        foreach (var nested in Calls.GetNestedCalls(from, to, c => IsCallOn(c, className, classes)))
        {
            var owner = nested.Count > 1 ? GetCallOwner(nested[^1]) : 0;

            List<string> names = nested.Count > 1
                ? [.. nested.Where(c => GetCallOwner(c) == owner).Select(c => c.MethodName)]
                : [nested[0].MethodName];

            if (keys.Add(string.Join('|', names)))
            {
                chains.Add(names);
            }
        }

        return chains;
    }

    private bool IsCallOn(string callClass, string className, IReadOnlyList<string> classes)
        => classes.Contains(callClass) || Store.Layout.IsClass(callClass, className);

    private TracePageProbe[] ReadProbes(ulong owner, string className)
    {
        var classes = GetRuleClasses(className);

        if (owner == 0 || Definition.GetProbe(classes) is not { } rule)
        {
            return [];
        }

        var probes = new List<TracePageProbe>();

        var claims = GetProbeClaims(owner, rule.Function);

        TracePosition? covered = null;

        foreach (var call in Calls.GetClassCalls(className, c => IsCallOn(c, className, classes)))
        {
            if ((covered is { } end && call.Span.To.Position <= end) || !IsCallOnOwner(call, owner))
            {
                continue;
            }

            probes.AddRange(GetSpanProbes(call.Span, rule.Function, s => claims.Contains((s.ReplayNodeIndex, s.From.Position))));

            covered = call.Span.To.Position;
        }

        return [.. probes.DistinctBy(p => p.Point.Position).OrderBy(p => p.Point.Position)];
    }

    private HashSet<(int ReplayNodeIndex, TracePosition From)> GetProbeClaims(ulong owner, GlobPattern function)
        => [.. Definition.GetProbeClasses(function)
                         .SelectMany(c => Calls.GetClassCalls(c, n => IsCallOn(n, c, GetRuleClasses(c))))
                         .Where(c => !IsCallOnOwner(c, owner))
                         .Select(c => (c.Span.ReplayNodeIndex, c.Span.From.Position))];

    private bool IsCallOnOwner(TraceTreeStackCall call, ulong owner)
    {
        if (call.Instance == owner)
        {
            return true;
        }

        return call.Instance > owner
               && Store.GetBlock(owner, call.Span.From.Position) is >= 0 and var block
               && call.Instance < Store.Blocks[block].Address + (ulong)Store.Blocks[block].Size;
    }

    private ulong GetCallOwner(TraceTreeStackCall call)
        => Store.GetBlock(call.Instance, call.Span.From.Position) is >= 0 and var block ? Store.Blocks[block].Address : call.Instance;

    internal string? GetCallFunction(string className, string field)
        => CallFunctions.TryGetValue((className, field), out var function)
            ? function
            : CallFunctions.GetOrAdd((className, field), FindCallFunction(className, field));

    internal string GetObjectPath(string ownerPath, string field)
        => ObjectPaths.TryGetValue((ownerPath, field), out var path)
            ? path
            : ObjectPaths.GetOrAdd((ownerPath, field), TraceTreeFields.GetObjectPath(ownerPath, field));

    internal List<string> GetParameters(string function) => Calls.GetParameters(function);

    internal ulong GetReference(ulong value) => References.GetValueOrDefault(value);

    internal ulong GetBoundValue(ulong reference, TracePosition at)
        => BoundValues.TryGetValue(reference, out var bound)
           && Store.GetBlock(bound.Value, bound.Position) is >= 0 and var block
           && Store.GetBlock(bound.Value, at) == block
            ? bound.Value
            : 0;

    internal ulong GetBoundReference(ulong value, TracePosition at)
        => BoundReferences.TryGetValue(value, out var reference) && GetBoundValue(reference, at) == value ? reference : 0;

    internal string? GetName(ulong address) => Names.GetValueOrDefault(address);

    string? IMemoryNameLookup.GetHoBtName(ulong hobtId) => GetHoBtName(hobtId);

    string? IMemoryNameLookup.GetObjectName(int objectId) => GetObjectName(objectId);

    internal string? GetVtableClass(ulong vtable) => VtableClasses.GetOrAdd(vtable, GetVtableClassName);

    internal bool IsWrittenBy(ulong target, string writerClass)
        => WrittenTargets.TryGetValue((target, writerClass), out var isWritten)
            ? isWritten
            : WrittenTargets.GetOrAdd((target, writerClass), FindWrittenBy(target, writerClass));

    internal static TraceTreeNodeType? GetNodeType(string className) => TraceTreeDefinition.Default.GetNodeType(className);

    private void ClearStaleCaches()
    {
        if (ReferenceEquals(CacheDefinition, Definition))
        {
            return;
        }

        CacheDefinition = Definition;

        Starts.Clear();

        RunMaps.Clear();

        RunStructures.Clear();

        RunObjects.Clear();

        RunLoadedValues.Clear();

        DefaultFields.Clear();

        ParameterNames.Clear();
    }

    private TraceTreeSnapshotBuilder CreateBuilder(TracePosition position,
                                                   int root,
                                                   TraceTreeFields fields,
                                                   MemoryHistoryLabelResolver labels,
                                                   TracePosition? flowsAfter,
                                                   TracePosition playhead)
        => IsRunTree(root)
            ? new TraceTreeSnapshotBuilder.ExecutionBuilder(this,
                                                            position,
                                                            root,
                                                            fields,
                                                            labels,
                                                            GetRunMap(root, fields),
                                                            flowsAfter,
                                                            playhead: playhead)
            : new TraceTreeSnapshotBuilder.CompilationBuilder(this, position, root, fields, labels);

    private bool IsRunTree(int root) => root != AllStages && Definition.GetStart(Stages[root].Name) is not null;

    private TraceTreeTemplateFields ReadTemplateFields(TraceTreeTemplateLayer templates, string className)
    {
        var targets = Store.Layout.GetClassNames(className)
                           .Select(Store.Layout.GetStructure)
                           .SelectMany(s => s.Fields)
                           .Where(f => (f.Target ?? f.Structure) is not null)
                           .Select(f => (f.Name, GetRuleClasses(f.Target ?? f.Structure!)))
                           .ToList();

        return templates.GetFields(GetRuleClasses(className), targets);
    }

    private List<string> ReadRuleClasses(string className)
        => [className, .. Store.Layout.GetClassNames(className).Where(n => n != className)];

    private string ReadParameterName(string function, string parameter)
        => Definition.GetParameter(function, parameter)?.Name
           ?? (parameter == TraceCallArgumentReader.ReturnParameter ? ReturnValueName : $"{ArgumentName} {parameter}");

    private string? FindCallFunction(string className, string field) => GetCallFields(className).Find(c => c.Field == field).Function;

    private bool FindWrittenBy(ulong target, string writerClass)
        => Writers.Where(w => w.Target == target)
                  .DistinctBy(w => w.Writer)
                  .Any(w => GetClass(w.Writer, w.Position) is { } className
                            && writerClass.Split(',').Any(c => Store.Layout.IsClass(className, c)));

    private TracePosition FindFirstWrite(int block, int offset)
    {
        var found = TracePosition.Unknown;

        foreach (var write in Store.GetWrites(block))
        {
            if (write.Type != MemoryHistoryAccessType.Read
                && write.Offset <= offset
                && offset < write.Offset + write.Length
                && (!found.IsKnown || write.Position < found))
            {
                found = write.Position;
            }
        }

        return found;
    }

    private List<(string Field, string Function)> ReadCallFields(IReadOnlyList<string> classes)
    {
        var names = new HashSet<string>();

        return [.. classes.SelectMany(Calls.GetMethods)
                          .Distinct()
                          .Select(f => (Field: Definition.GetCallField(classes, f) ?? Definition.GetCallerCallField(f) ?? GetMethodName(f),
                                        Function: f))
                          .Where(c => names.Add(c.Field))];
    }

    private TraceTreeCallChoice GetCallChoice(string field, string function)
    {
        var choices = GetParameterChoices(function);

        static bool IsReturn(string parameter) => parameter == TraceCallArgumentReader.ReturnParameter;

        return new TraceTreeCallChoice(field,
                                       function,
                                       [.. choices.Where(c => !IsReturn(c.Parameter)).Select(c => c.Choice)],
                                       choices.Find(c => IsReturn(c.Parameter)).Choice);
    }

    private List<(string Parameter, TraceTreeFieldChoice Choice)> GetParameterChoices(string function)
    {
        var properties = Definition.GetProperties([function]).ToHashSet();

        return [.. Calls.GetParameters(function)
                        .Select(p => (Parameter: p, Name: GetParameterName(function, p)))
                        .Select(p => (p.Parameter, new TraceTreeFieldChoice(p.Name, properties.Contains(p.Name))))];
    }

    private static string GetMethodName(string function)
        => SymbolHelper.FindClassMethodSeparator(function) is >= 0 and var separator
            ? function[(separator + ScopeSeparator.Length)..]
            : function;

    private static TraceStage? GetExecution(TraceStage compile, IReadOnlyList<TraceStage> stages)
    {
        var next = stages.Where(s => s.ThreadId == compile.ThreadId
                                     && s.Span.From.Position >= compile.Span.To.Position
                                     && s.Role is TraceStageRole.Execution or TraceStageRole.Compilation or TraceStageRole.Parse)
                         .MinBy(s => s.Span.From.Position);

        return next?.Role == TraceStageRole.Execution ? next : null;
    }

    private static TraceStage? GetShutdown(TraceStage execution, IReadOnlyList<TraceStage> stages)
    {
        var next = stages.Where(s => s.ThreadId == execution.ThreadId
                                     && s.Span.From.Position >= execution.Span.To.Position
                                     && s.Role is TraceStageRole.Shutdown
                                                  or TraceStageRole.Execution
                                                  or TraceStageRole.Compilation
                                                  or TraceStageRole.Parse)
                         .MinBy(s => s.Span.From.Position);

        return next?.Role == TraceStageRole.Shutdown ? next : null;
    }

    private static TracePosition GetStart(TraceStage compile, IReadOnlyList<TraceStage> stages)
        => stages.Where(s => s.Role == TraceStageRole.Parse
                             && s.ThreadId == compile.ThreadId
                             && s.Span.To.Position <= compile.Span.From.Position)
                 .Select(s => s.Span.From.Position)
                 .DefaultIfEmpty(compile.Span.From.Position)
                 .Max();

    private static int FindStage(List<TraceStage> stages, TracePosition position, int before)
    {
        var found = NoStage;

        for (var index = 0; index < before; index++)
        {
            if (!stages[index].IsSection && stages[index].Span.From.Position <= position && position < stages[index].Span.To.Position)
            {
                found = index;
            }
        }

        return found;
    }
}
