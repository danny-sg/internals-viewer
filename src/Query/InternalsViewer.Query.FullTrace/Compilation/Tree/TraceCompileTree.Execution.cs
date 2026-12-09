using System.Collections.Concurrent;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.Helpers;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed partial class TraceCompileTree
{
    private const int SurveyCount = 8;

    private ConcurrentDictionary<int, List<TraceCompileTreeObject>> Starts { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset), List<(TracePosition Position, ulong Address)>> RunAddresses { get; }
        = new();

    private ConcurrentDictionary<(int Root, string Fields), TraceCompileRunMap> RunMaps { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset, int Length, bool IsZeroUnset), bool> RunValues { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset, int Length), bool> RunLoadedValues { get; } = new();

    private ConcurrentDictionary<(int Root, string Fields, string Path, string ClassName, ulong Address), bool> RunObjects { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset), (TracePosition Position, ulong Value)[]> RunPointers { get; } = new();

    internal List<TraceCompileTreeObject> GetStarts(int root)
    {
        ClearStaleCaches();

        return root == AllStages ? [] : Starts.GetOrAdd(root, FindStarts);
    }

    internal List<(TracePosition Position, ulong Address)> GetRunAddresses(int root, ulong slot, TracePosition at)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return [];
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        return RunAddresses.GetOrAdd((root, block, offset), k => FindRunAddresses(k.Root, slot, k.Block, k.Offset));
    }

    internal TracePosition? GetReleasePosition(int root, ulong slot, TracePosition at)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return null;
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        var values = RunPointers.GetOrAdd((root, block, offset), k => FindRunPointers(k.Root, slot, k.Block, k.Offset));

        var index = SortedSearch.FirstAfter(values, at, v => v.Position) - 1;

        if (index < 0 || values[index].Value != 0)
        {
            return null;
        }

        while (index > 0 && values[index - 1].Value == 0)
        {
            index--;
        }

        return index > 0 ? values[index].Position : null;
    }

    internal ulong GetLocal(ulong owner, string field, TracePosition at)
        => GetLatestLocal(owner, field, at) is { } local && at < local.To ? local.Address : 0;

    internal TracePosition? GetLocalRelease(int root, ulong owner, string field, TracePosition at)
        => GetLatestLocal(owner, field, at) is { } local && Stages[root].Span.From.Position < local.To && local.To <= at
            ? local.To
            : null;

    internal List<(TracePosition Position, ulong Address)> GetLocalRunAddresses(int root, ulong owner, string field)
    {
        var span = Stages[root].Span;

        return Locals.TryGetValue((owner, field), out var locals)
            ? [.. locals.Where(l => span.From.Position <= l.From && l.From <= span.To.Position).Select(l => (l.From, l.Address))]
            : [];
    }

    internal TraceCompileCall? GetCall(ulong owner, string field, TracePosition at)
        => GetLatestCall(owner, field, at) is { } call && at <= call.To.Position ? call : null;

    internal TracePosition? GetCallRelease(int root, ulong owner, string field, TracePosition at)
        => GetLatestCall(owner, field, at) is { } call
           && Stages[root].Span.From.Position < call.To.Position
           && call.To.Position < at
            ? call.To.Position
            : null;

    internal List<TraceCompileCall> GetRunCalls(int root, ulong owner, string field)
    {
        var span = Stages[root].Span;

        return Calls.TryGetValue((owner, field), out var calls)
            ? [.. calls.Where(c => span.From.Position <= c.From.Position && c.From.Position <= span.To.Position)]
            : [];
    }

    internal TracePosition? GetFreePosition(int root, ulong address, TracePosition at)
        => Store.GetBlock(address, at) < 0 && Store.GetFreedBlock(address, at) is >= 0 and var block
            ? GetFreePosition(root, block, at)
            : null;

    internal TracePosition? GetFreePosition(int root, int block, TracePosition at)
        => Store.Blocks[block].ToPosition is var freed && Stages[root].Span.From.Position < freed && freed <= at
            ? freed
            : null;

    internal TraceCompileRunMap GetRunMap(int root, TraceCompileFields fields)
    {
        ClearStaleCaches();

        return RunMaps.GetOrAdd((root, fields.Signature), _ => Survey(root, fields));
    }

    internal bool HasRunValue(int root, ulong slot, MemoryField field, TracePosition at)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return false;
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        return RunValues.GetOrAdd((root, block, offset, field.Length, IsZeroUnset(field)),
                                  k => FindRunValue(k.Root, slot, k.Block, k.Offset, k.Length, k.IsZeroUnset));
    }

    internal bool HasRunValue(int root, ulong slot, int length, TracePosition at, Func<MemoryHistoryReader, bool> isSet)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return false;
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        return RunLoadedValues.GetOrAdd((root, block, offset, length),
                                        k => GetRunPositions(k.Root, k.Block, k.Offset, k.Length)
                                            .Any(p => isSet(new MemoryHistoryReader(Store, p))));
    }

    internal bool IsUsedInRun(int root, TraceCompileFields fields, string path, string className, ulong address, Func<bool> findUse)
        => RunObjects.GetOrAdd((root, fields.Signature, path, className, address), _ => findUse());

    private TraceCompileRunMap Survey(int root, TraceCompileFields fields)
    {
        var map = new TraceCompileRunMap();

        foreach (var position in GetSurveyPositions(root))
        {
            new TraceCompileSnapshotBuilder.ExecutionBuilder(this, position, root, fields, Labels, TraceCompileRunMap.Empty, survey: map)
                .Survey();
        }

        return map;
    }

    private List<TracePosition> GetSurveyPositions(int root)
    {
        var span = Stages[root].Span;

        var changes = Changes.Select(c => c.Point.Position)
                             .Where(p => span.From.Position <= p && p <= span.To.Position)
                             .ToList();

        var spread = Enumerable.Range(0, changes.Count == 0 ? 0 : SurveyCount)
                               .Select(i => changes[(2 * i + 1) * changes.Count / (2 * SurveyCount)]);

        return [.. spread.Prepend(GetReferencePosition(root)).Distinct()];
    }

    private List<TraceCompileTreeObject> FindStarts(int root)
    {
        var stage = Stages[root].Name;

        if (Definition.GetStart(stage) is not { } type)
        {
            return [];
        }

        var at = GetReferencePosition(root);

        var memory = new MemoryHistoryReader(Store, at);

        var live = Objects.Where(o => o.IsLive(at)).OrderBy(o => o.FromPosition).ToList();

        var candidates = live.Where(o => o.Type == type).ToList();

        return candidates.Find(c => IsLeading(c, memory, at)) is { } start
            ? [start]
            : [.. candidates.Take(1),
               .. live.Where(o => o.Type is not (TraceCompileNodeType.Statement or TraceCompileNodeType.CompiledExpression)
                                  && Definition.IsRoot(stage, o.Type))];
    }

    private TracePosition GetReferencePosition(int root) => RunPoint?.Position ?? Stages[root].Span.From.Position;

    private bool IsLeading(TraceCompileTreeObject item, MemoryHistoryReader memory, TracePosition at)
        => Store.Layout.GetFields(item.ClassName)
                       .Exists(f => f is { Target: not null, IsPointer: true }
                                    && memory.TryRead(item.Address + (ulong)f.Offset, out ulong pointer)
                                    && pointer != 0
                                    && Definition.GetNodeType(GetClass(pointer, at) ?? f.Target) == TraceCompileNodeType.Iterator);

    private List<(TracePosition Position, ulong Address)> FindRunAddresses(int root, ulong slot, int block, int offset)
    {
        var found = new HashSet<ulong>();

        var addresses = new List<(TracePosition Position, ulong Address)>();

        foreach (var position in GetRunPositions(root, block, offset, sizeof(ulong)))
        {
            if (new MemoryHistoryReader(Store, position).TryRead(slot, out ulong address) && address != 0 && found.Add(address))
            {
                addresses.Add((position, address));
            }
        }

        return addresses;
    }

    private TraceCompileCall? GetLatestCall(ulong owner, string field, TracePosition at)
        => Calls.TryGetValue((owner, field), out var calls)
           && SortedSearch.FirstAfter(calls, at, c => c.From.Position) - 1 is >= 0 and var index
            ? calls[index]
            : null;

    private TraceCompileLocal? GetLatestLocal(ulong owner, string field, TracePosition at)
        => Locals.TryGetValue((owner, field), out var locals) && SortedSearch.FirstAfter(locals, at, l => l.From) - 1 is >= 0 and var index
            ? locals[index]
            : null;

    private (TracePosition Position, ulong Value)[] FindRunPointers(int root, ulong slot, int block, int offset)
        => [.. GetRunPositions(root, block, offset, sizeof(ulong), GetEnd(root))
                .Select(p => (p, new MemoryHistoryReader(Store, p).TryRead(slot, out ulong value) ? value : 0UL))];

    private IEnumerable<TracePosition> GetRunPositions(int root, int block, int offset, int length, TracePosition? to = null)
    {
        var span = Stages[root].Span;

        return Store.GetWrites(block, offset, length, span.From.Position, to ?? span.To.Position)
                    .Select(w => w.Position)
                    .Prepend(span.From.Position);
    }

    private bool FindRunValue(int root, ulong slot, int block, int offset, int length, bool isZeroUnset)
    {
        var value = new byte[length];

        foreach (var position in GetRunPositions(root, block, offset, length))
        {
            if (new MemoryHistoryReader(Store, position).Read(slot, value) == length
                && (!isZeroUnset || value.AsSpan().ContainsAnyExcept((byte)0)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsZeroUnset(MemoryField field)
        => field.Target is not null
           || field.IsPointer
           || field.IsFunction
           || field.IsText
           || field.IsLiteral
           || field.Format is { IsPage: true } or { IsId: true };
}
