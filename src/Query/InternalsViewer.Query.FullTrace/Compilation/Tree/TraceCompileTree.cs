using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Timeline;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed class TraceCompileTree
{
    private const int TopLevelDepth = 1;

    private const int NoStage = -1;

    private const string ExpressionClass = "COptExpr";

    private const string MemoClass = "CMemo";

    private const string GroupClass = "CGroup";

    private const string GroupExpressionClass = "CGroupExpr";

    private const string PlanObjectPrefix = "CXte";

    private const string PlanTemplatePrefix = "CQte";

    private const string BuilderSuffix = "Builder";

    private const string ValuePrefix = "CVal";

    private const string ReferencePrefix = "CValRef";

    private const string InterfaceClass = "CValComp";

    private static readonly HashSet<string> CompiledExpressionClasses = ["CEsComp", "CEsCompFull"];

    private TraceCompileTree(MemoryHistoryStore store,
                             Func<ulong, TracePosition, string?> getClass,
                             uint threadId,
                             TracePosition fromPosition,
                             TracePosition toPosition,
                             List<TraceStage> stages,
                             List<TraceCompileTreeObject> objects,
                             List<TraceCompileChange> changes,
                             IReadOnlyDictionary<ulong, ulong> references)
    {
        Store = store;

        References = references;

        GetClass = getClass;

        ThreadId = threadId;

        FromPosition = fromPosition;

        ToPosition = toPosition;

        Stages = stages;

        Objects = objects;

        Changes = changes;

        StageParents = [.. stages.Select((s, i) => FindStage(stages, s.Span.From.Position, i))];

        StageDepths = [.. stages.Select((_, i) => GetDepth(i))];
    }

    public uint ThreadId { get; }

    public TracePosition FromPosition { get; }

    public TracePosition ToPosition { get; }

    public IReadOnlyList<TraceStage> Stages { get; }

    public IReadOnlyList<TraceCompileTreeObject> Objects { get; }

    public IReadOnlyList<TraceCompileChange> Changes { get; }

    internal MemoryHistoryStore Store { get; }

    internal Func<ulong, TracePosition, string?> GetClass { get; }

    private IReadOnlyDictionary<ulong, ulong> References { get; }

    private int[] StageParents { get; }

    private int[] StageDepths { get; }

    public static TraceCompileTree Build(MemoryHistoryStore store,
                                         TraceStage compile,
                                         IReadOnlyList<TraceStage> stages,
                                         IEnumerable<(ulong Address, string ClassName, uint Thread, TracePosition Position)> constructions,
                                         Func<ulong, TracePosition, string?> getClass,
                                         IReadOnlyDictionary<ulong, ulong>? references = null)
    {
        var thread = compile.ThreadId;

        var from = GetStart(compile, stages);

        var execution = GetExecution(compile, stages);

        var to = execution?.Span.To.Position ?? compile.Span.To.Position;

        var bindFrom = execution?.Span.From.Position ?? to;

        var windowStages = stages.Where(s => s.ThreadId == thread && from <= s.Span.From.Position && s.Span.To.Position <= to)
                                 .OrderBy(s => s.Span.From.Position)
                                 .ThenByDescending(s => s.Span.To.Position)
                                 .ToList();

        var inWindow = constructions.Where(c => c.Thread == thread && from <= c.Position && c.Position < to)
                                    .Where(c => c.Position >= bindFrom || GetNodeType(c.ClassName) != TraceCompileNodeType.BoundValue)
                                    .OrderBy(c => c.Position)
                                    .ToList();

        var writes = new Dictionary<int, MemoryHistoryWrite>();

        var objects = TraceCompileObjectReader.Read(store, inWindow, GetNodeType, writes);

        var changes = writes.Values
                            .Where(w => from <= w.Position && w.Position < to)
                            .GroupBy(w => (w.ReplayNodeIndex, w.CallIndex))
                            .Select(g => g.MinBy(w => w.Position))
                            .Select(w => new TraceCompileChange(store.GetPoint(w.Index), w.ReplayNodeIndex, w.CallIndex))
                            .OrderBy(c => c.Point.Position)
                            .ToList();

        return new TraceCompileTree(store, getClass, thread, from, to, windowStages, objects, changes, references ?? new Dictionary<ulong, ulong>());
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

    public bool IsTopLevel(int stage) => StageDepths[stage] <= TopLevelDepth;

    public int GetStage(TracePosition position)
    {
        var found = NoStage;

        for (var index = 0; index < Stages.Count; index++)
        {
            if (Stages[index].Span.From.Position <= position && position < Stages[index].Span.To.Position)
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
            if (IsTopLevel(index) && Stages[index].Span.From.Position <= position && position <= Stages[index].Span.To.Position)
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
            if (IsTopLevel(index))
            {
                found = index;
            }
        }

        return found < 0 && Stages.Count > 0 ? 0 : found;
    }

    public bool IsInUnit(int stage, int unit)
    {
        for (var current = stage; current >= 0; current = GetStageParent(current))
        {
            if (current == unit)
            {
                return true;
            }

            if (IsTopLevel(current))
            {
                return false;
            }
        }

        return false;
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
            if (latest < 0 || Stages[index].Span.To.Position >= Stages[latest].Span.To.Position)
            {
                latest = index;
            }
        }

        return latest < 0 && Stages.Count > 0 ? 0 : latest;
    }

    public TracePosition Clamp(TracePosition position)
        => position < FromPosition ? FromPosition : position > ToPosition ? ToPosition : position;

    public TraceCompileSnapshot GetSnapshot(TracePosition position) => new TraceCompileSnapshotBuilder(this, Clamp(position)).Build();

    internal ulong GetReference(ulong value) => References.GetValueOrDefault(value);

    internal static TraceCompileNodeType? GetNodeType(string className)
    {
        if (className == ExpressionClass)
        {
            return TraceCompileNodeType.Expression;
        }

        if (className == MemoClass)
        {
            return TraceCompileNodeType.Memo;
        }

        if (className == GroupClass)
        {
            return TraceCompileNodeType.Group;
        }

        if (className == GroupExpressionClass)
        {
            return TraceCompileNodeType.GroupExpression;
        }

        if (className.EndsWith(BuilderSuffix, StringComparison.Ordinal))
        {
            return null;
        }

        if (className.StartsWith(PlanObjectPrefix, StringComparison.Ordinal))
        {
            return TraceCompileNodeType.PlanObject;
        }

        if (className.StartsWith(PlanTemplatePrefix, StringComparison.Ordinal))
        {
            return TraceCompileNodeType.PlanTemplate;
        }

        if (className.StartsWith(ValuePrefix, StringComparison.Ordinal)
            && !className.StartsWith(ReferencePrefix, StringComparison.Ordinal)
            && className != InterfaceClass)
        {
            return TraceCompileNodeType.BoundValue;
        }

        return CompiledExpressionClasses.Contains(className) ? TraceCompileNodeType.CompiledExpression : null;
    }

    private static TraceStage? GetExecution(TraceStage compile, IReadOnlyList<TraceStage> stages)
    {
        var next = stages.Where(s => s.ThreadId == compile.ThreadId
                                     && s.Span.From.Position >= compile.Span.To.Position
                                     && s.Name is TraceStage.ExecutionSetupName or TraceStage.CompilationName or TraceStage.ParseName)
                         .MinBy(s => s.Span.From.Position);

        return next?.Name == TraceStage.ExecutionSetupName ? next : null;
    }

    private static TracePosition GetStart(TraceStage compile, IReadOnlyList<TraceStage> stages)
        => stages.Where(s => s.Name == TraceStage.ParseName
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
            if (stages[index].Span.From.Position <= position && position < stages[index].Span.To.Position)
            {
                found = index;
            }
        }

        return found;
    }

    private int GetDepth(int stage)
    {
        var depth = 0;

        for (var parent = StageParents[stage]; parent >= 0; parent = StageParents[parent])
        {
            depth++;
        }

        return depth;
    }
}
