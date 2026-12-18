using System.Collections.Concurrent;
using InternalsViewer.Query.Helpers;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Tree;

public sealed partial class TraceTree
{
    private const int SurveyCount = 8;

    private const int StructureSpreadCount = 32;

    private const int StructureLeadingRows = 3;

    private const int StructureRepeatCount = 2;

    private const int MaximumListLinks = 64;

    private ConcurrentDictionary<int, List<TraceTreeObject>> Starts { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset), List<(TracePosition Position, ulong Address)>> RunAddresses { get; }
        = new();

    private ConcurrentDictionary<(int Root, string Fields), TraceTreeRunMap> RunMaps { get; } = new();

    private ConcurrentDictionary<(int Root, string Fields), TraceTreeRunStructure> RunStructures { get; } = new();

    private ConcurrentDictionary<int, TraceTreeStageWriteList> StageWrites { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset, int Length, bool IsZeroUnset), bool> RunValues { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset, int Length), bool> RunLoadedValues { get; } = new();

    private ConcurrentDictionary<(int Root, string Fields, string Path, string ClassName, ulong Address), bool> RunObjects { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset), (TracePosition Position, ulong Value)[]> RunPointers { get; } = new();

    private ConcurrentDictionary<(ulong Address, TracePosition Position, string? Target, bool IsKnown), (ulong Address, string? ClassName)>
        RunObjectStarts { get; } = new();

    internal List<TraceTreeObject> GetStarts(int root)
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

        return RunAddresses.TryGetValue((root, block, offset), out var addresses)
            ? addresses
            : RunAddresses.GetOrAdd((root, block, offset), FindRunAddresses(root, slot, block, offset));
    }

    internal TracePosition? GetReleasePosition(int root, ulong slot, TracePosition at)
    {
        if (GetRunPointers(root, slot, at) is not { } values)
        {
            return null;
        }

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

    internal bool HoldsOtherObject(int root, ulong slot, ulong originSlot, TracePosition at)
    {
        if (GetRunPointers(root, slot, at) is not { } values || GetRunPointers(root, originSlot, at) is not { } origins)
        {
            return false;
        }

        foreach (var position in values.Select(v => v.Position).Concat(origins.Select(o => o.Position)))
        {
            if (GetRunPointer(values, position) is not 0 and var value
                && GetRunPointer(origins, position) is not 0 and var origin
                && !IsSameObject(value, origin, position))
            {
                return true;
            }
        }

        return false;
    }

    internal List<TracePosition> GetLongestListPositions(int root, ulong head, int nextOffset, TracePosition at)
    {
        if (GetRunPointers(root, head, at) is not { } heads)
        {
            return [];
        }

        var links = new Dictionary<ulong, (TracePosition Position, ulong Value)[]> { [head] = heads };

        var pending = new Queue<(TracePosition Position, ulong Value)[]>([heads]);

        while (pending.TryDequeue(out var values) && links.Count < MaximumListLinks)
        {
            foreach (var (position, link) in values)
            {
                if (link > (ulong)nextOffset
                    && !links.ContainsKey(link)
                    && links.Count < MaximumListLinks
                    && GetRunPointers(root, link, position) is { } next)
                {
                    links[link] = next;

                    pending.Enqueue(next);
                }
            }
        }

        var lengths = links.Values.SelectMany(v => v.Select(p => p.Position))
                           .Distinct()
                           .Order()
                           .Select(p => (Position: p, Length: GetListLength(links, head, p)))
                           .ToList();

        var longest = lengths.Count > 0 ? lengths.Max(l => l.Length) : 0;

        if (longest == 0)
        {
            return [];
        }

        var found = lengths.Where(l => l.Length == longest).Select(l => l.Position).ToList();

        return [.. found.Take(StructureRepeatCount).Append(found[^1]).Distinct()];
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

    internal TraceTreeCall? GetCall(ulong owner, string function, TracePosition at)
        => GetLatestCall(owner, function, at) is { } call && at <= call.To.Position ? call : null;

    internal TraceTreeCall? GetCall(TraceTreeStackCall call)
        => call.Function.Length > 0
            ? Array.Find(Repository.CallMap.GetCalls(call.Instance, call.Function), c => c.From.Position == call.Span.From.Position)
            : null;

    internal TracePosition? GetCallRelease(int root, ulong owner, string function, TracePosition at)
        => GetLatestCall(owner, function, at) is { } call
           && Stages[root].Span.From.Position < call.To.Position
           && call.To.Position < at
            ? call.To.Position
            : null;

    internal List<TraceTreeCall> GetRunCalls(int root, ulong owner, string function)
    {
        var (from, to) = (Stages[root].Span.From.Position, Stages[root].Span.To.Position);

        return [.. Repository.CallMap.GetCalls(owner, function).Where(c => from <= c.From.Position && c.From.Position <= to)];
    }

    internal TracePosition? GetFreePosition(int root, ulong address, TracePosition at)
        => Store.GetBlock(address, at) < 0 && Store.GetFreedBlock(address, at) is >= 0 and var block
            ? GetFreePosition(root, block, at)
            : null;

    internal TracePosition? GetFreePosition(int root, int block, TracePosition at)
        => Store.Blocks[block].ToPosition is var freed && Stages[root].Span.From.Position < freed && freed <= at
            ? freed
            : null;

    internal (ulong Address, string? ClassName) GetRunObject(ulong address,
                                                          TracePosition position,
                                                          string? target,
                                                          bool isKnown,
                                                          Func<(ulong Address, TracePosition Position, string? Target, bool IsKnown),
                                                              (ulong Address, string? ClassName)> find)
        => RunObjectStarts.TryGetValue((address, position, target, isKnown), out var found)
            ? found
            : RunObjectStarts.GetOrAdd((address, position, target, isKnown), find);

    internal TraceTreeRunMap GetRunMap(int root, TraceTreeFields fields)
    {
        ClearStaleCaches();

        return RunMaps.GetOrAdd((root, fields.Signature), _ => Survey(root, fields));
    }

    internal TraceTreeRunStructure GetRunStructure(int root, TraceTreeFields fields)
    {
        ClearStaleCaches();

        return RunStructures.GetOrAdd((root, fields.Signature), _ => MapStructure(root, fields));
    }

    internal TraceTreeStageWriteList GetStageWrites(int root) => StageWrites.GetOrAdd(root, FindStageWrites);

    internal bool HasRunValue(int root, ulong slot, MemoryField field, TracePosition at)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return false;
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        var isZeroUnset = IsZeroUnset(field);

        return RunValues.TryGetValue((root, block, offset, field.Length, isZeroUnset), out var hasValue)
            ? hasValue
            : RunValues.GetOrAdd((root, block, offset, field.Length, isZeroUnset),
                                 FindRunValue(root, slot, block, offset, field.Length, isZeroUnset));
    }

    internal bool HasRunValue(int root, ulong slot, int length, TracePosition at, Func<MemoryHistoryReader, bool> isSet)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return false;
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        return RunLoadedValues.TryGetValue((root, block, offset, length), out var hasValue)
            ? hasValue
            : RunLoadedValues.GetOrAdd((root, block, offset, length), FindLoadedValue(root, block, offset, length, isSet));
    }

    internal bool TryGetUsedInRun(int root, TraceTreeFields fields, string path, string className, ulong address, out bool isUsed)
        => RunObjects.TryGetValue((root, fields.Signature, path, className, address), out isUsed);

    internal bool SetUsedInRun(int root, TraceTreeFields fields, string path, string className, ulong address, bool isUsed)
        => RunObjects.GetOrAdd((root, fields.Signature, path, className, address), isUsed);

    private TraceTreeRunMap Survey(int root, TraceTreeFields fields)
    {
        var map = new TraceTreeRunMap();

        var (images, frameImages) = (MemoryHistoryImageCache.Forward(Store), MemoryHistoryImageCache.Fixed(Store));

        foreach (var position in GetSurveyPositions(root))
        {
            new TraceTreeSnapshotBuilder.ExecutionBuilder(this,
                                                          position,
                                                          root,
                                                          fields,
                                                          Labels,
                                                          TraceTreeRunMap.Empty,
                                                          survey: map,
                                                          images: images,
                                                          frameImages: frameImages)
                .Survey();
        }

        map.RemoveOwnSlotCopies();

        return map;
    }

    private TraceTreeStageWriteList FindStageWrites(int root)
    {
        if (root < 0)
        {
            return new TraceTreeStageWriteList([]);
        }

        var span = Stages[root].Span;

        return new TraceTreeStageWriteList([.. Repository.Writers.Where(w => w.Position >= span.From.Position
                                                                            && w.Position <= span.To.Position)]);
    }

    private TraceTreeRunStructure MapStructure(int root, TraceTreeFields fields)
    {
        var runMap = GetRunMap(root, fields);

        var structure = new TraceTreeRunStructure(fields);

        var (images, frameImages) = (MemoryHistoryImageCache.Forward(Store), MemoryHistoryImageCache.Fixed(Store));

        TraceTreeSnapshotBuilder.ExecutionBuilder CreateBuilder(TracePosition position)
            => new(this, position, root, fields, Labels, runMap, images: images, frameImages: frameImages);

        foreach (var position in GetStructurePositions(root, runMap))
        {
            structure.Add(CreateBuilder(position).Build().Nodes);
        }

        foreach (var position in GetMeasurePositions(root))
        {
            structure.Measure(CreateBuilder(position).Build().Nodes);
        }

        return structure;
    }

    internal List<TracePosition> GetStructurePositions(int root, TraceTreeRunMap runMap)
    {
        var from = Stages[root].Span.From.Position;

        var to = Stages[root].Span.To.Position;

        bool IsInRun(TracePosition position) => from <= position && position <= to;

        var locals = Locals.Values.SelectMany(l => l)
                           .Where(l => IsInRun(l.From))
                           .SelectMany(l => new[] { l.From, l.To.Previous, l.To });

        var candidates = RowPoints.Select(p => p.Position)
                                  .Concat(GetStructureChanges(from, to))
                                  .Concat(runMap.CallPositions)
                                  .Concat(locals)
                                  .Prepend(GetReferencePosition(root))
                                  .Prepend(from)
                                  .Append(to)
                                  .Where(IsInRun)
                                  .Distinct()
                                  .Order()
                                  .ToList();

        var leading = RowPoints.Count > StructureLeadingRows ? RowPoints[StructureLeadingRows].Position : to;

        var trailing = RowPoints.Count > 1 ? RowPoints[^2].Position : from;

        var middle = candidates.Where(p => leading < p && p <= trailing).ToList();

        return [.. candidates.Where(p => p <= leading || p > trailing)
                             .Concat(GetSpread(middle))
                             .Concat(runMap.ListPositions.Where(IsInRun))
                             .Distinct()
                             .Order()];
    }

    private IEnumerable<TracePosition> GetStructureChanges(TracePosition from, TracePosition to)
    {
        var changes = Changes.Where(c => from <= c.Point.Position && c.Point.Position <= to).ToList();

        var unknown = changes.Where(c => c.ReplayNodeIndex < 0);

        var repeated = changes.Where(c => c.ReplayNodeIndex >= 0)
                              .GroupBy(c => c.ReplayNodeIndex)
                              .SelectMany(g => g.Take(StructureRepeatCount).Append(g.Last()));

        return unknown.Concat(repeated).Select(c => c.Point.Position);
    }

    private List<TracePosition> GetMeasurePositions(int root)
    {
        var from = Stages[root].Span.To.Position;

        var to = GetEnd(root);

        var after = Changes.Select(c => c.Point.Position).Where(p => from < p && p < to).Distinct().Order().ToList();

        return from < to ? [.. GetSpread(after).Append(to)] : [];
    }

    private static IEnumerable<TracePosition> GetSpread(List<TracePosition> positions)
    {
        var count = Math.Min(positions.Count, StructureSpreadCount);

        return Enumerable.Range(0, count).Select(i => positions[(2 * i + 1) * positions.Count / (2 * count)]);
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

    private List<TraceTreeObject> FindStarts(int root)
    {
        var stage = Stages[root].Name;

        if (Definition.GetStart(stage) is not { } type)
        {
            return [];
        }

        var at = GetReferencePosition(root);

        var state = Repository.At(at);

        var live = Objects.Where(o => o.IsLive(at)).OrderBy(o => o.FromPosition).ToList();

        var candidates = live.Where(o => o.Type == type).ToList();

        return candidates.Find(c => IsLeading(c, state)) is { } start
            ? [start]
            : [.. candidates.Take(1),
               .. live.Where(o => o.Type is not (TraceTreeNodeType.Statement or TraceTreeNodeType.CompiledExpression)
                                  && Definition.IsRoot(stage, o.Type))];
    }

    private TracePosition GetReferencePosition(int root) => RunPoint?.Position ?? Stages[root].Span.From.Position;

    private bool IsLeading(TraceTreeObject item, TraceState state)
        => Store.Layout.GetFields(item.ClassName)
                       .Exists(f => f is { Target: not null, IsPointer: true }
                                    && state.TryRead(item.Address, f, out ulong pointer)
                                    && pointer != 0
                                    && Definition.GetNodeType(Repository.GetClass(pointer, state.Position) ?? f.Target)
                                       == TraceTreeNodeType.Iterator);

    private List<(TracePosition Position, ulong Address)> FindRunAddresses(int root, ulong slot, int block, int offset)
    {
        var found = new HashSet<ulong>();

        var addresses = new List<(TracePosition Position, ulong Address)>();

        foreach (var (position, value) in GetRunValues(root, slot, block, offset, sizeof(ulong)))
        {
            if (value is not null && BitConverter.ToUInt64(value) is not 0 and var address && found.Add(address))
            {
                addresses.Add((position, address));
            }
        }

        return addresses;
    }

    private TraceTreeCall? GetLatestCall(ulong owner, string function, TracePosition at)
        => Repository.CallMap.GetCalls(owner, function) is var calls
           && SortedSearch.FirstAfter(calls, at, c => c.From.Position) - 1 is >= 0 and var index
            ? calls[index]
            : null;

    private TraceTreeLocal? GetLatestLocal(ulong owner, string field, TracePosition at)
        => Locals.TryGetValue((owner, field), out var locals) && SortedSearch.FirstAfter(locals, at, l => l.From) - 1 is >= 0 and var index
            ? locals[index]
            : null;

    private (TracePosition Position, ulong Value)[]? GetRunPointers(int root, ulong slot, TracePosition at)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return null;
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        return RunPointers.TryGetValue((root, block, offset), out var found)
            ? found
            : RunPointers.GetOrAdd((root, block, offset), FindRunPointers(root, slot, block, offset));
    }

    private static ulong GetRunPointer((TracePosition Position, ulong Value)[] values, TracePosition position)
        => SortedSearch.FirstAfter(values, position, v => v.Position) - 1 is >= 0 and var index ? values[index].Value : 0;

    private static int GetListLength(Dictionary<ulong, (TracePosition Position, ulong Value)[]> links,
                                     ulong head,
                                     TracePosition position)
    {
        var length = 0;

        var link = GetRunPointer(links[head], position);

        while (link != head && length < MaximumListLinks && links.TryGetValue(link, out var next))
        {
            length++;

            link = GetRunPointer(next, position);
        }

        return length;
    }

    private bool IsSameObject(ulong address, ulong other, TracePosition position)
        => address == other || (Store.GetBlock(address, position) is >= 0 and var block && block == Store.GetBlock(other, position));

    private (TracePosition Position, ulong Value)[] FindRunPointers(int root, ulong slot, int block, int offset)
        => [.. GetRunValues(root, slot, block, offset, sizeof(ulong), GetEnd(root))
                .Select(v => (v.Position, v.Value is { } value ? BitConverter.ToUInt64(value) : 0UL))];

    private List<(TracePosition Position, byte[]? Value)> GetRunValues(int root,
                                                                       ulong slot,
                                                                       int block,
                                                                       int offset,
                                                                       int length,
                                                                       TracePosition? to = null)
    {
        var span = Stages[root].Span;

        var values = Store.GetRangeValues(block, offset, length, span.From.Position, to ?? span.To.Position);

        for (var index = 0; index < values.Count; index++)
        {
            var position = values[index].Position;

            if (Store.GetBlock(slot, position) != block)
            {
                values[index] = (position, ReadValue(slot, length, position));
            }
        }

        return values;
    }

    private byte[]? ReadValue(ulong slot, int length, TracePosition position)
    {
        var value = new byte[length];

        return Repository.At(position).Read(slot, value) == length ? value : null;
    }

    private IEnumerable<TracePosition> GetRunPositions(int root, int block, int offset, int length, TracePosition? to = null)
    {
        var span = Stages[root].Span;

        return Store.GetWrites(block, offset, length, span.From.Position, to ?? span.To.Position)
                    .Select(w => w.Position)
                    .Prepend(span.From.Position);
    }

    private bool FindLoadedValue(int root, int block, int offset, int length, Func<MemoryHistoryReader, bool> isSet)
        => GetRunPositions(root, block, offset, length).Any(p => isSet(new MemoryHistoryReader(Store, p)));

    private bool FindRunValue(int root, ulong slot, int block, int offset, int length, bool isZeroUnset)
        => GetRunValues(root, slot, block, offset, length)
            .Exists(v => v.Value is { } value && (!isZeroUnset || value.AsSpan().ContainsAnyExcept((byte)0)));

    private static bool IsZeroUnset(MemoryField field)
        => field.Target is not null
           || field.IsPointer
           || field.IsFunction
           || field.IsText
           || field.IsLiteral
           || field.Format is { IsPage: true } or { IsId: true };
}
