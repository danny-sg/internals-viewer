using System.Collections.Concurrent;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.Helpers;

namespace InternalsViewer.Query.FullTrace.Tree;

public sealed partial class TraceTree
{
    public const int AllStages = -1;

    private const int NoStage = -1;

    private const string ReturnValueName = "Return Value";

    private const string ArgumentName = "Argument";

    private const string ScopeSeparator = "::";

    private TraceTree(ITraceRepository repository,
                      uint threadId,
                      TracePosition fromPosition,
                      TracePosition toPosition,
                      List<TraceStage> stages,
                      List<TraceTreeObject> objects,
                      List<TraceTreeChange> changes,
                      IReadOnlyList<TracePoint> rowPoints)
    {
        Repository = repository;

        Store = repository.MemoryHistory;

        RowPoints = rowPoints;

        ThreadId = threadId;

        FromPosition = fromPosition;

        ToPosition = toPosition;

        Stages = stages;

        Objects = objects;

        Changes = changes;

        StageParents = [.. stages.Select((s, i) => FindStage(stages, s.Span.From.Position, i))];

    }

    internal uint ThreadId { get; }

    public TracePosition FromPosition { get; }

    public TracePosition ToPosition { get; }

    internal TracePoint? RunPoint => RowPoints.Count > 0 ? RowPoints[0] : null;

    public IReadOnlyList<TracePoint> RowPoints { get; }

    public IReadOnlyList<TraceStage> Stages { get; }

    internal IReadOnlyList<TraceTreeObject> Objects { get; }

    public IReadOnlyList<TraceTreeChange> Changes { get; }

    internal ITraceRepository Repository { get; }

    internal MemoryHistoryStore Store { get; }

    private ConcurrentDictionary<(ulong Owner, string ClassName), TracePageProbe[]> Probes { get; } = new();

    private ConcurrentDictionary<(ulong Owner, string ClassName), TraceTreeStackCall[]> CallReturns { get; } = new();

    internal MemoryHistoryLabelResolver Labels => field ??= new MemoryHistoryLabelResolver(Store, null, 0);

    internal ConcurrentDictionary<TraceHashPartitionKey, TraceHashPartition> HashPartitions { get; } = new();

    internal ConcurrentDictionary<ulong, List<(int Block, TraceSortPartType Type)>> SortPages { get; } = new();

    private Dictionary<(ulong Owner, string Field), TraceTreeLocal[]> Locals
        => field ??= Repository.Locals.GroupBy(l => (l.Owner, l.Field)).ToDictionary(g => g.Key, g => g.OrderBy(l => l.From).ToArray());

    internal TraceTreeDefinition Definition => FixedDefinition ?? TraceTreeDefinition.Default;

    private Dictionary<ulong, ulong> BoundReferences
        => field ??= Repository.BoundValues
                               .GroupBy(b => b.Value.Value)
                               .ToDictionary(g => g.Key, g => g.MinBy(b => b.Value.Position).Key);

    private int[] StageParents { get; }

    private ConcurrentDictionary<ulong, string?> VtableClasses { get; } = new();

    private ConcurrentDictionary<(ulong Target, string WriterClass), bool> WrittenTargets { get; } = new();

    private ConcurrentDictionary<string, IReadOnlyList<string>> RuleClasses { get; } = new();

    private ConcurrentDictionary<(string LayoutClass, string Name), List<string>> NodeClasses { get; } = new();

    private ConcurrentDictionary<(string ClassName, int Root), HashSet<string>> DefaultFields { get; } = new();

    private ConcurrentDictionary<string, List<(string Field, string Function)>> CallFields { get; } = new();

    private ConcurrentDictionary<string, List<MemoryField>> LinkFields { get; } = new();

    private ConcurrentDictionary<string, Dictionary<string, int>> FieldOffsets { get; } = new();

    private ConcurrentDictionary<string, Dictionary<string, int>> FieldLengths { get; } = new();

    private int FieldsChangeCount { get; set; }

    private Lock RunImagesLock { get; } = new();

    private MemoryHistoryImageCache RunImages => field ??= MemoryHistoryImageCache.Forward(Store);

    private ConcurrentDictionary<(string Signature, string ClassName), TraceTreeTemplateFields> TemplateFields { get; } = new();

    private ConcurrentDictionary<(string ClassName, string Field), string?> CallFunctions { get; } = new();

    private ConcurrentDictionary<(string ClassName, int Root), List<List<string>>> CallChains { get; } = new();

    private ConcurrentDictionary<(string Function, string Parameter), string> ParameterNames { get; } = new();

    private ConcurrentDictionary<(string OwnerPath, string Field), string> ObjectPaths { get; } = new();

    private TraceTreeDefinition? FixedDefinition { get; init; }

    private TraceTreeDefinition? CacheDefinition { get; set; }

    internal static TraceTree Build(ITraceRepository repository,
                                    TraceStage compile,
                                    IReadOnlyList<TraceStage> stages,
                                    TraceTreeDefinition? definition = null)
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
            ? repository.GetRowPoints(thread, runStage.Span.From.Position, runStage.Span.To.Position)
            : [];

        var rules = definition ?? TraceTreeDefinition.Default;

        foreach (var (name, stageName) in rules.Sections)
        {
            if (windowStages.FindIndex(s => s.Name == stageName) is >= 0 and var index)
            {
                windowStages.Insert(index, windowStages[index] with { Name = name, Role = TraceStageRole.None, IsSection = true });
            }
        }

        var inWindow = repository.Constructions
                                 .Where(c => c.Thread == thread && from <= c.Position && c.Position < to)
                                 .Where(c => c.Position >= bindFrom || !rules.IsExecution(rules.GetNodeType(c.ClassName)))
                                    .OrderBy(c => c.Position)
                                    .ToList();

        var writes = new Dictionary<int, MemoryHistoryWrite>();

        var objects = TraceTreeObjectReader.Read(repository.MemoryHistory, inWindow, rules.GetNodeType, rules.IsExecution, writes);

        var changes = writes.Values
                            .Where(w => from <= w.Position && w.Position < to)
                            .GroupBy(w => (w.ReplayNodeIndex, w.CallIndex))
                            .Select(g => g.MinBy(w => w.Position))
                            .Select(w => new TraceTreeChange(repository.MemoryHistory.GetPoint(w.Index), w.ReplayNodeIndex, w.CallIndex))
                            .OrderBy(c => c.Point.Position)
                            .ToList();

        return new TraceTree(repository, thread, from, to, windowStages, objects, changes, rowPoints) { FixedDefinition = definition };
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

    internal bool IsUnit(int stage) => Stages[stage].IsUnit;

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

    internal int GetUnit(TracePosition position)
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

    internal bool IsWithin(int stage, int root)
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

    internal int GetLatestStage(TracePosition position)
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

    internal TracePosition Clamp(TracePosition position)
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

        var snapshot = BuildSnapshot(position, root, shown, labels ?? Labels, flowsAfter);

        return IsRunTree(root) ? snapshot with { Nodes = GetRunStructure(root, shown).Apply(snapshot.Nodes) } : snapshot;
    }

    public IReadOnlyList<string> GetRuleClasses(string className)
        => RuleClasses.TryGetValue(className, out var classes)
            ? classes
            : RuleClasses.GetOrAdd(className, ReadRuleClasses(className));

    internal List<string> GetNodeClasses(string layoutClass, string name)
        => NodeClasses.TryGetValue((layoutClass, name), out var classes)
            ? classes
            : NodeClasses.GetOrAdd((layoutClass, name), [.. GetRuleClasses(layoutClass).Union(GetRuleClasses(name))]);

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

    internal List<MemoryField> GetLinkFields(string className)
    {
        ClearStaleCaches();

        ClearStaleFields();

        return LinkFields.TryGetValue(className, out var fields)
            ? fields
            : LinkFields.GetOrAdd(className, [.. ReadLinkFields(className)]);
    }

    internal Dictionary<string, int> GetFieldOffsets(string className)
    {
        ClearStaleFields();

        return FieldOffsets.TryGetValue(className, out var offsets)
            ? offsets
            : FieldOffsets.GetOrAdd(className,
                                    Store.Layout.GetFields(className).DistinctBy(f => f.Name).ToDictionary(f => f.Name, f => f.Offset));
    }

    internal Dictionary<string, int> GetFieldLengths(string className)
    {
        ClearStaleFields();

        return FieldLengths.TryGetValue(className, out var lengths)
            ? lengths
            : FieldLengths.GetOrAdd(className,
                                    Store.Layout.GetFields(className).DistinctBy(f => f.Name).ToDictionary(f => f.Name, f => f.Length));
    }

    public List<TraceTreeCallChoice> GetCallChoices(string className)
        => [.. GetCallFields(className).Select(c => GetCallChoice(c.Field, c.Function))];

    internal string GetParameterName(string function, string parameter)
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

        return Repository.CallMap
                         .GetStack(at)
                         .FindAll(c => address <= c.Instance && c.Instance < end && IsCallOn(c.ClassName, className, classes));
    }

    internal RowIdentifier? GetProbe(ulong address, string className, TracePosition at)
    {
        var probes = GetProbes(address, className);

        var next = SortedSearch.FirstAfter(probes, at, static p => p.Point.Position);

        return next > 0 ? probes[next - 1].Row : null;
    }

    internal TracePageProbe[] GetProbes(ulong owner, string className)
        => Probes.GetOrAdd((owner, className), k => ReadProbes(k.Owner, k.ClassName));

    internal TraceTreeStackCall[] GetCallReturns(ulong owner, string className)
        => CallReturns.GetOrAdd((owner, className), k => ReadCallReturns(k.Owner, k.ClassName));

    public bool IsCallReturned(TraceTreeFrameWatch frame, TracePosition after, TracePosition to)
        => frame.CallReturnClass is { } className && frame.Owners.Exists(o => IsCallReturned(GetCallReturns(o, className), after, to));

    public TraceTreeStackCall? GetNearestCall(ulong address, string className, TracePosition at)
    {
        if (address == 0)
        {
            return null;
        }

        var block = Store.GetBlock(address, at) is >= 0 and var found ? Store.Blocks[found] : null;

        var end = block is null ? address + 1 : block.Address + (ulong)block.Size;

        var classes = GetRuleClasses(className);

        var calls = Repository.CallMap.GetClassCalls(className, c => IsCallOn(c, className, classes));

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

        foreach (var nested in Repository.CallMap.GetNestedCalls(from, to, c => IsCallOn(c, className, classes)))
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

        foreach (var call in Repository.CallMap.GetClassCalls(className, c => IsCallOn(c, className, classes)))
        {
            if ((covered is { } end && call.Span.To.Position <= end) || !IsCallOnOwner(call, owner))
            {
                continue;
            }

            probes.AddRange(Repository.GetProbes(call.Span, rule.Function, s => claims.Contains((s.ReplayNodeIndex, s.From.Position))));

            covered = call.Span.To.Position;
        }

        return [.. probes.DistinctBy(p => p.Point.Position).OrderBy(p => p.Point.Position)];
    }

    private TraceTreeStackCall[] ReadCallReturns(ulong owner, string className)
    {
        if (owner == 0)
        {
            return [];
        }

        var classes = GetRuleClasses(className);

        return [.. Repository.CallMap
                             .GetClassCalls(className, c => IsCallOn(c, className, classes))
                             .Where(c => IsCallOnOwner(c, owner) && HasReturn(c))
                             .OrderBy(c => c.Span.To.Position)];
    }

    private static bool IsCallReturned(TraceTreeStackCall[] calls, TracePosition after, TracePosition to)
        => SortedSearch.FirstAfter(calls, after, static c => c.Span.To.Position) is var next
           && next < calls.Length
           && calls[next].Span.To.Position <= to;

    private bool HasReturn(TraceTreeStackCall call)
        => call.Function.Length > 0 && Repository.CallMap.GetParameters(call.Function).Contains(TraceCallArgumentReader.ReturnParameter);

    private HashSet<(int ReplayNodeIndex, TracePosition From)> GetProbeClaims(ulong owner, GlobPattern function)
        => [.. Definition.GetProbeClasses(function)
                         .SelectMany(c => Repository.CallMap.GetClassCalls(c, n => IsCallOn(n, c, GetRuleClasses(c))))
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

    internal List<string> GetParameters(string function) => Repository.CallMap.GetParameters(function);

    internal ulong GetReference(ulong value) => Repository.References.GetValueOrDefault(value);

    internal ulong GetBoundValue(ulong reference, TracePosition at)
        => Repository.BoundValues.TryGetValue(reference, out var bound)
           && Store.GetBlock(bound.Value, bound.Position) is >= 0 and var block
           && Store.GetBlock(bound.Value, at) == block
            ? bound.Value
            : 0;

    internal ulong GetBoundReference(ulong value, TracePosition at)
        => BoundReferences.TryGetValue(value, out var reference) && GetBoundValue(reference, at) == value ? reference : 0;

    internal string? GetName(ulong address) => Repository.CallNames.GetValueOrDefault(address);

    internal string? GetVtableClass(ulong vtable) => VtableClasses.GetOrAdd(vtable, static (v, r) => r.GetVtableClass(v), Repository);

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

        LinkFields.Clear();

        ParameterNames.Clear();
    }

    private void ClearStaleFields()
    {
        if (FieldsChangeCount == Store.Layout.ChangeCount)
        {
            return;
        }

        FieldsChangeCount = Store.Layout.ChangeCount;

        LinkFields.Clear();

        FieldOffsets.Clear();

        FieldLengths.Clear();
    }

    private TraceTreeSnapshot BuildSnapshot(TracePosition position,
                                            int root,
                                            TraceTreeFields fields,
                                            MemoryHistoryLabelResolver labels,
                                            TracePosition? flowsAfter)
    {
        if (!IsRunTree(root) || !RunImagesLock.TryEnter())
        {
            return CreateBuilder(Clamp(position, root), root, fields, labels, flowsAfter, position, null).Build();
        }

        try
        {
            return CreateBuilder(Clamp(position, root), root, fields, labels, flowsAfter, position, RunImages).Build();
        }
        finally
        {
            RunImagesLock.Exit();
        }
    }

    private TraceTreeSnapshotBuilder CreateBuilder(TracePosition position,
                                                   int root,
                                                   TraceTreeFields fields,
                                                   MemoryHistoryLabelResolver labels,
                                                   TracePosition? flowsAfter,
                                                   TracePosition playhead,
                                                   MemoryHistoryImageCache? images)
        => IsRunTree(root)
            ? new TraceTreeSnapshotBuilder.ExecutionBuilder(this,
                                                            position,
                                                            root,
                                                            fields,
                                                            labels,
                                                            GetRunMap(root, fields),
                                                            flowsAfter,
                                                            playhead: playhead,
                                                            images: images,
                                                            frameImages: MemoryHistoryImageCache.Fixed(Store))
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
        => Repository.Writers.Where(w => w.Target == target)
                  .DistinctBy(w => w.Writer)
                  .Any(w => Repository.GetClass(w.Writer, w.Position) is { } className
                            && writerClass.Split(',').Any(c => Store.Layout.IsClass(className, c)));

    private IEnumerable<MemoryField> ReadLinkFields(string className)
    {
        var classes = GetRuleClasses(className);

        var names = new HashSet<string>();

        var offsets = new HashSet<int>();

        var end = 0;

        foreach (var structure in Store.Layout.GetClassNames(className).Select(Store.Layout.GetStructure))
        {
            foreach (var field in structure.Fields.Where(f => !names.Contains(f.Name) && !offsets.Contains(f.Offset)).ToList())
            {
                names.Add(field.Name);

                offsets.Add(field.Offset);

                end = Math.Max(end, field.Offset + field.Length);

                yield return Definition.GetLinkField(classes, field);
            }
        }

        var offset = (end + PointerSize - 1) / PointerSize * PointerSize;

        foreach (var local in Definition.GetLocals(classes).Where(l => names.Add(l.Field)))
        {
            yield return new MemoryField(local.Field, offset, PointerSize) { Target = local.ClassName };

            offset += PointerSize;
        }

        foreach (var call in GetCallFields(className).Where(c => names.Add(c.Field)))
        {
            yield return new MemoryField(call.Field, offset, PointerSize) { Target = call.Function };

            offset += PointerSize;
        }
    }

    private List<(string Field, string Function)> ReadCallFields(IReadOnlyList<string> classes)
    {
        var names = new HashSet<string>();

        return [.. classes.SelectMany(Repository.CallMap.GetMethods)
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

        return [.. Repository.CallMap.GetParameters(function)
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
