using System.Collections.Concurrent;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed partial class TraceCompileTree : IMemoryNameLookup
{
    public const int AllStages = -1;

    private const int NoStage = -1;

    private TraceCompileTree(MemoryHistoryStore store,
                             Func<ulong, TracePosition, string?> getClass,
                             Func<ulong, string?> getSymbol,
                             TraceCompilation compilation,
                             IReadOnlyDictionary<ulong, string> names,
                             IReadOnlyList<(ulong Source, ulong Target, TracePosition Position, string? Label)> fills,
                             uint threadId,
                             TracePosition fromPosition,
                             TracePosition toPosition,
                             List<TraceStage> stages,
                             List<TraceCompileTreeObject> objects,
                             List<TraceCompileChange> changes,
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

    public IReadOnlyList<TraceCompileTreeObject> Objects { get; }

    public IReadOnlyList<TraceCompileChange> Changes { get; }

    internal MemoryHistoryStore Store { get; }

    internal Func<ulong, TracePosition, string?> GetClass { get; }

    internal Func<ulong, string?> GetSymbol { get; }

    internal TraceCompilation Compilation { get; }

    internal IReadOnlyList<(ulong Source, ulong Target, TracePosition Position, string? Label)> Fills { get; }

    internal Func<ulong, TracePosition, string?> GetRecord { get; private init; } = (_, _) => null;

    internal Func<ulong, int, TracePosition, string?> GetBufferRecord { get; private init; } = (_, _, _) => null;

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

    private Dictionary<(ulong Owner, string Field), TraceCompileLocal[]> Locals { get; init; } = [];

    private Dictionary<(ulong Owner, string Field), TraceCompileCall[]> Calls { get; init; } = [];

    internal IReadOnlyDictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)> IteratorWrappers { get; private init; }
        = new Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>();

    private IReadOnlyDictionary<ulong, string> Names { get; }

    internal TraceCompileDefinition Definition => FixedDefinition ?? TraceCompileDefinition.Default;

    private IReadOnlyDictionary<ulong, ulong> References { get; }

    private IReadOnlyDictionary<ulong, (ulong Value, TracePosition Position)> BoundValues { get; }

    private Dictionary<ulong, ulong> BoundReferences
        => field ??= BoundValues.GroupBy(b => b.Value.Value).ToDictionary(g => g.Key, g => g.MinBy(b => b.Value.Position).Key);

    private int[] StageParents { get; }

    private ConcurrentDictionary<ulong, string?> VtableClasses { get; } = new();

    private ConcurrentDictionary<(ulong Target, string WriterClass), bool> WrittenTargets { get; } = new();

    private ConcurrentDictionary<string, IReadOnlyList<string>> RuleClasses { get; } = new();

    private TraceCompileDefinition? FixedDefinition { get; init; }

    private TraceCompileDefinition? CacheDefinition { get; set; }

    internal static TraceCompileTree Build(MemoryHistoryStore store,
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
                                           TraceCompileDefinition? definition = null,
                                           Func<ulong, string?>? getVtableClass = null,
                                           List<TraceCompileLocal>? locals = null,
                                           List<TraceCompileCall>? calls = null)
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

        var rules = definition ?? TraceCompileDefinition.Default;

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

        var objects = TraceCompileObjectReader.Read(store, inWindow, rules.GetNodeType, rules.IsExecution, writes);

        var changes = writes.Values
                            .Where(w => from <= w.Position && w.Position < to)
                            .GroupBy(w => (w.ReplayNodeIndex, w.CallIndex))
                            .Select(g => g.MinBy(w => w.Position))
                            .Select(w => new TraceCompileChange(store.GetPoint(w.Index), w.ReplayNodeIndex, w.CallIndex))
                            .OrderBy(c => c.Point.Position)
                            .ToList();

        return new TraceCompileTree(store,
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
            Calls = (calls ?? []).GroupBy(c => (c.Owner, c.Field))
                                 .ToDictionary(g => g.Key, g => g.OrderBy(c => c.From.Position).ToArray()),
            GetVtableClassName = getVtableClass ?? (v => getSymbol?.Invoke(v) is { } symbol ? VtableResolver.GetClassName(symbol) : null)
        };
    }

    public int GetStageParent(int stage) => StageParents[stage];

    public TraceCompileChange? GetLatestChange(TracePosition position)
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

    public static TraceCompileTree? GetRunTree(IReadOnlyList<TraceCompileTree> trees, TracePosition? position)
    {
        var runs = trees.Where(t => t.Stages.Any(s => s.Role == TraceStageRole.Run)).ToList();

        return position is { } at ? runs.Find(t => at <= t.ToPosition) ?? runs.LastOrDefault() : runs.FirstOrDefault();
    }

    public bool IsUnit(int stage) => Stages[stage].IsUnit;

    public TraceCompileDirection GetDirection(int root)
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

    public TraceCompileSnapshot GetSnapshot(TracePosition position,
                                            int root = AllStages,
                                            TraceCompileFields? fields = null,
                                            MemoryHistoryLabelResolver? labels = null,
                                            TracePosition? flowsAfter = null)
        => CreateBuilder(Clamp(position, root), root, fields ?? TraceCompileFields.Default, labels ?? Labels, flowsAfter, position).Build();

    public IReadOnlyList<string> GetRuleClasses(string className)
        => RuleClasses.GetOrAdd(className, c => [c, .. Store.Layout.GetClassNames(c).Where(n => n != c)]);

    public IReadOnlyList<TraceCompileFieldChoice> GetFieldChoices(string className, int root = AllStages)
    {
        var classes = GetRuleClasses(className);

        var stage = root == AllStages ? null : Stages[root].Name;

        var properties = Definition.GetProperties(classes).ToHashSet();

        var current = Definition.GetCurrentField(classes);

        var isHiddenType = Definition.IsHiddenType(stage, className);

        var headings = Definition.GetHeadings(classes);

        var names = new HashSet<string>(headings);

        var choices = headings.Skip(1).Select(h => new TraceCompileFieldChoice(h, true)).ToList();

        foreach (var structure in Store.Layout.GetClassNames(className).Select(Store.Layout.GetStructure))
        {
            foreach (var field in structure.Fields.Where(f => !f.IsText && names.Add(f.Name)))
            {
                var isFollowed = Definition.GetLinkField(classes, field).Target is not null
                                 || Definition.IsLinkOnly(classes, field.Name)
                                 || (Store.Layout.IsClass(className, Store.Layout.RowsetIterator.ClassName)
                                     && field.Name == Store.Layout.RowsetIterator.RowBufferField.Name);

                var isDefault = field.Name == TraceCompileFields.ValueField
                                || (isFollowed
                                        ? !isHiddenType
                                          && !Definition.IsSkipped(stage, classes, field.Name)
                                          && !Definition.IsOptional(classes, field.Name)
                                          && !Definition.IsStartedOff(stage, classes, field.Name)
                                        : properties.Contains(field.Name) || field.Name == current);

                choices.Add(new TraceCompileFieldChoice(field.Name, isDefault));
            }
        }

        foreach (var local in Definition.GetLocals(classes).Where(l => names.Add(l.Field)))
        {
            var isDefault = !isHiddenType
                            && !Definition.IsSkipped(stage, classes, local.Field)
                            && !Definition.IsOptional(classes, local.Field)
                            && !Definition.IsStartedOff(stage, classes, local.Field);

            choices.Add(new TraceCompileFieldChoice(local.Field, isDefault));
        }

        foreach (var call in Definition.GetCalls(classes).Where(c => names.Add(c.Field)))
        {
            var isDefault = !isHiddenType
                            && !Definition.IsSkipped(stage, classes, call.Field)
                            && !Definition.IsOptional(classes, call.Field)
                            && !Definition.IsStartedOff(stage, classes, call.Field);

            choices.Add(new TraceCompileFieldChoice(call.Field, isDefault));
        }

        return choices;
    }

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
        => WrittenTargets.GetOrAdd((target, writerClass),
                                   k => Writers.Where(w => w.Target == k.Target)
                                               .DistinctBy(w => w.Writer)
                                               .Any(w => GetClass(w.Writer, w.Position) is { } className
                                                         && k.WriterClass.Split(',').Any(c => Store.Layout.IsClass(className, c))));

    internal static TraceCompileNodeType? GetNodeType(string className) => TraceCompileDefinition.Default.GetNodeType(className);

    private void ClearStaleCaches()
    {
        if (ReferenceEquals(CacheDefinition, Definition))
        {
            return;
        }

        CacheDefinition = Definition;

        Starts.Clear();

        RunMaps.Clear();

        RunObjects.Clear();

        RunLoadedValues.Clear();
    }

    private TraceCompileSnapshotBuilder CreateBuilder(TracePosition position,
                                                      int root,
                                                      TraceCompileFields fields,
                                                      MemoryHistoryLabelResolver labels,
                                                      TracePosition? flowsAfter,
                                                      TracePosition playhead)
        => root != AllStages && Definition.GetStart(Stages[root].Name) is not null
            ? new TraceCompileSnapshotBuilder.ExecutionBuilder(this,
                                                               position,
                                                               root,
                                                               fields,
                                                               labels,
                                                               GetRunMap(root, fields),
                                                               flowsAfter,
                                                               playhead: playhead)
            : new TraceCompileSnapshotBuilder.CompilationBuilder(this, position, root, fields, labels);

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
