using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Tree;

public sealed partial class TraceTree
{
    private const int PointerSize = sizeof(ulong);

    private const int NoWrite = -1;

    private Dictionary<int, List<TracePosition>> FillPositions => field ??= GetFillPositions();

    public bool IsChanged(TraceTreeWatch watch, TracePosition after, TracePosition to)
        => Store.IsWritten(watch.Block, watch.Offset, watch.Length, after, to, isChange: true);

    public bool IsRecordChanged(TraceTreeRecordWatch watch, TracePosition after, TracePosition to)
    {
        var (from, end) = after < to ? (after, to) : (to, after);

        if (!IsRecordTouched(watch, from, end))
        {
            return false;
        }

        var images = MemoryHistoryImageCache.Forward(Store);

        return GetRecordSource(watch, after, images) != GetRecordSource(watch, to, images);
    }

    public TracePoint? GetNextChange(List<TraceTreeWatch> watches, TracePosition after, TracePosition to)
    {
        MemoryHistoryWrite? first = null;

        foreach (var watch in watches)
        {
            foreach (var change in GetChanges(watch, after, first?.Position ?? to))
            {
                first = change;

                break;
            }
        }

        return first is { } found ? Store.GetPoint(found.Index) : null;
    }

    public TracePoint? GetPreviousChange(List<TraceTreeWatch> watches, TracePosition after, TracePosition before)
    {
        MemoryHistoryWrite? last = null;

        foreach (var watch in watches)
        {
            foreach (var change in GetChanges(watch, last?.Position ?? after, before).Where(c => c.Position < before))
            {
                last = change;
            }
        }

        return last is { } found ? Store.GetPoint(found.Index) : null;
    }

    public List<TraceTreeChange> GetSteps(List<TraceTreeWatch> watches, TracePosition after, TracePosition to)
        => [.. watches.SelectMany(w => GetChanges(w, after, to))
                      .DistinctBy(w => w.Position)
                      .OrderBy(w => w.Position)
                      .Select(w => new TraceTreeChange(Store.GetPoint(w.Index), w.ReplayNodeIndex, w.CallIndex))];

    public List<TraceTreeChange> GetProbeSteps(List<(ulong Owner, string ClassName)> probes, TracePosition after, TracePosition to)
        => [.. probes.SelectMany(p => GetProbes(p.Owner, p.ClassName))
                     .Where(p => after < p.Point.Position && p.Point.Position <= to)
                     .DistinctBy(p => p.Point.Position)
                     .OrderBy(p => p.Point.Position)
                     .Select(p => new TraceTreeChange(p.Point, p.ReplayNodeIndex, p.CallIndex))];

    public List<TraceTreeChange> GetCallReturnSteps(List<(ulong Owner, string ClassName)> owners, TracePosition after, TracePosition to)
        => [.. owners.SelectMany(o => GetCallReturns(o.Owner, o.ClassName))
                     .Where(c => after < c.Span.To.Position && c.Span.To.Position <= to)
                     .DistinctBy(c => c.Span.To.Position)
                     .OrderBy(c => c.Span.To.Position)
                     .Select(c => new TraceTreeChange(c.Span.To, c.Span.ReplayNodeIndex, c.Span.CallIndex))];

    public List<TraceTreeChange> GetRecordSteps(List<TraceTreeRecordWatch> records, TracePosition after, TracePosition to)
        => [.. records.Where(r => r.Block >= 0)
                      .SelectMany(r => GetRecordMoves(r, GetPointerWatch(r), after, to))
                      .DistinctBy(m => m.Position)
                      .OrderBy(m => m.Position)
                      .Select(m => m.Write is { } write
                                       ? new TraceTreeChange(Store.GetPoint(write.Index), write.ReplayNodeIndex, write.CallIndex)
                                       : new TraceTreeChange(Store.GetPoint(ThreadId, m.Position),
                                                             Store.GetReplayNodeIndex(ThreadId, m.Position),
                                                             -1))];

    public TraceTreeWatchPath? GetWatchPath(TraceTreeWatchChain chain, TracePosition at)
    {
        if (chain.Frame is { } frame)
        {
            return new TraceTreeWatchPath(default, [], chain.Length) { Frame = frame };
        }

        var path = GetWatchPath(chain.Watches, at);

        if (path is not null && chain.Record is { } record)
        {
            return path with { Record = record };
        }

        return path is not null && chain.Offsets.Length > 0
            ? path with { Offsets = [.. path.Offsets, .. chain.Offsets], Length = chain.Length }
            : path;
    }

    internal TraceTreeWatchPath? GetWatchPath(List<TraceTreeWatch> watches, TracePosition at)
    {
        if (watches.Count == 0)
        {
            return null;
        }

        var reader = new MemoryHistoryReader(Store, at);

        var offsets = new List<long>();

        var root = watches[0];

        var address = GetAddress(root);

        for (var index = 1; index < watches.Count; index++)
        {
            var pointer = GetAddress(watches[index]);

            if (watches[index].Length != PointerSize
                || GetHeldTarget(watches[index], reader, at) is not { } target
                || reader.GetBlock(target) != root.Block)
            {
                break;
            }

            offsets.Add((long)(address - target));

            root = watches[index];

            address = pointer;
        }

        offsets.Reverse();

        return new TraceTreeWatchPath(root, [.. offsets], watches[0].Length);
    }

    public List<TraceTreeWatchHit> GetHits(List<TraceTreeWatchPath> paths, TracePosition after, TracePosition to)
    {
        var hits = new List<TraceTreeWatchHit>();

        foreach (var path in paths)
        {
            if (path.Frame is { } frame)
            {
                AddFrameHits(frame, after, to, hits);
            }
            else if (path.Record is { } record)
            {
                AddRecordHits(path, record, after, to, hits);
            }
            else
            {
                AddHits(path, after, to, hits);
            }
        }

        return [.. hits.DistinctBy(h => h.Point).OrderBy(h => h.Point.Position)];
    }

    internal TracePosition GetRecordPosition(TraceTreeRecordWatch watch, TracePosition position)
    {
        foreach (var block in watch.FillBlocks)
        {
            if (FillPositions.TryGetValue(block, out var fills) && GetLastFill(fills, position) is { } fill)
            {
                return fill;
            }
        }

        return position;
    }

    private void AddHits(TraceTreeWatchPath path, TracePosition after, TracePosition to, List<TraceTreeWatchHit> hits)
    {
        var root = Store.Blocks[path.Root.Block];

        var position = after < root.FromPosition ? root.FromPosition : after;

        var end = to < root.ToPosition ? to : root.ToPosition;

        while (position < end)
        {
            var (watches, until) = GetWatches(path, position);

            var next = until > position && until < end ? until : end;

            if (GetFirstWrite(watches, Math.Min(watches.Count, path.Offsets.Length), position, next) is { } moved)
            {
                next = moved;
            }

            for (var index = watches.Count - 1; index >= 0; index--)
            {
                foreach (var change in GetChanges(watches[index], position, next))
                {
                    hits.Add(new TraceTreeWatchHit(Store.GetPoint(change.Index), change.Index));
                }
            }

            position = next;
        }
    }

    private void AddRecordHits(TraceTreeWatchPath path,
                               TraceTreeRecordWatch record,
                               TracePosition after,
                               TracePosition to,
                               List<TraceTreeWatchHit> hits)
    {
        var root = Store.Blocks[path.Root.Block];

        var position = after < root.FromPosition ? root.FromPosition : after;

        var end = to < root.ToPosition ? to : root.ToPosition;

        while (position < end)
        {
            var (watches, until) = GetWatches(path, position);

            var next = until > position && until < end ? until : end;

            if (GetFirstWrite(watches, Math.Min(watches.Count, path.Offsets.Length), position, next) is { } moved)
            {
                next = moved;
            }

            if (watches.Count == path.Offsets.Length + 1)
            {
                var holder = record with { Holder = GetAddress(watches[^1]) - (ulong)record.Pointer.Offset };

                foreach (var (at, write) in GetRecordMoves(holder, watches[^1], position, next))
                {
                    hits.Add(write is { } found
                                 ? new TraceTreeWatchHit(Store.GetPoint(found.Index), found.Index)
                                 : new TraceTreeWatchHit(Store.GetPoint(ThreadId, at), NoWrite));
                }
            }

            position = next;
        }
    }

    private IEnumerable<(TracePosition Position, MemoryHistoryWrite? Write)> GetRecordMoves(TraceTreeRecordWatch record,
                                                                                          TraceTreeWatch pointer,
                                                                                          TracePosition after,
                                                                                          TracePosition to)
    {
        var moves = GetValueWrites(pointer, after, to).Select(w => (w.Position, Write: (MemoryHistoryWrite?)w)).ToList();

        if (record.Slot is { } slot)
        {
            var slotWatch = new TraceTreeWatch(pointer.Block, pointer.Offset - record.Pointer.Offset + slot.Offset, slot.Length);

            moves.AddRange(GetValueWrites(slotWatch, after, to).Select(w => (w.Position, Write: (MemoryHistoryWrite?)w)));
        }

        foreach (var block in record.FillBlocks)
        {
            if (FillPositions.TryGetValue(block, out var fills))
            {
                moves.AddRange(GetFills(fills, after, to).Select(f => (Position: f, Write: (MemoryHistoryWrite?)null)));
            }
        }

        var images = MemoryHistoryImageCache.Forward(Store);

        var shown = GetRecordSource(record, after, images);

        foreach (var (position, write) in moves.OrderBy(m => m.Position))
        {
            var source = GetRecordSource(record, position, images);

            if (source == shown)
            {
                continue;
            }

            shown = source;

            yield return (position, write);
        }
    }

    private TraceTreeWatch GetPointerWatch(TraceTreeRecordWatch record)
        => new(record.Block, (int)(record.Holder - Store.Blocks[record.Block].Address) + record.Pointer.Offset, record.Pointer.Length);

    private void AddFrameHits(TraceTreeFrameWatch frame, TracePosition after, TracePosition to, List<TraceTreeWatchHit> hits)
    {
        var parameter = frame is { Function: { } called, ParameterField: { } parameterField }
            ? GetParameters(called).Find(p => GetParameterName(called, p) == parameterField)
            : null;

        foreach (var owner in frame.Owners)
        {
            if (frame.Function is { } function)
            {
                AddCallHits(Repository.CallMap.GetCalls(owner, function), parameter, frame.CallPoint, after, to, hits);
            }

            if (frame.Offset >= 0 && Locals.TryGetValue((owner, frame.Field), out var locals))
            {
                AddLocalHits(locals, frame, after, to, hits);
            }

            if (frame.ProbeClass is { } probeClass)
            {
                AddProbeHits(GetProbes(owner, probeClass), after, to, hits);
            }

            if (frame.CallReturnClass is { } callClass)
            {
                AddReturnHits(GetCallReturns(owner, callClass), after, to, hits);
            }
        }
    }

    private static void AddProbeHits(TracePageProbe[] probes, TracePosition after, TracePosition to, List<TraceTreeWatchHit> hits)
    {
        foreach (var probe in probes)
        {
            if (after <= probe.Point.Position && probe.Point.Position <= to)
            {
                hits.Add(new TraceTreeWatchHit(probe.Point, NoWrite));
            }
        }
    }

    private static void AddReturnHits(TraceTreeStackCall[] calls, TracePosition after, TracePosition to, List<TraceTreeWatchHit> hits)
    {
        foreach (var call in calls)
        {
            if (after <= call.Span.To.Position && call.Span.To.Position <= to)
            {
                hits.Add(new TraceTreeWatchHit(call.Span.To, NoWrite));
            }
        }
    }

    private static void AddCallHits(TraceTreeCall[] calls,
                                    string? parameter,
                                    TraceTreeCallPoint callPoint,
                                    TracePosition after,
                                    TracePosition to,
                                    List<TraceTreeWatchHit> hits)
    {
        foreach (var call in calls)
        {
            if (parameter is not null && call.GetArgument(parameter) is null)
            {
                continue;
            }

            foreach (var point in (ReadOnlySpan<TracePoint>)[call.From, call.To])
            {
                var isReturn = point == call.To;

                if (after <= point.Position
                    && point.Position <= to
                    && (callPoint == TraceTreeCallPoint.StartAndReturn || isReturn == (callPoint == TraceTreeCallPoint.Return)))
                {
                    hits.Add(new TraceTreeWatchHit(point, NoWrite));
                }
            }
        }
    }

    private void AddLocalHits(TraceTreeLocal[] locals,
                              TraceTreeFrameWatch frame,
                              TracePosition after,
                              TracePosition to,
                              List<TraceTreeWatchHit> hits)
    {
        foreach (var local in locals.Where(l => l.From <= to && after < l.To))
        {
            if (Store.GetBlock(local.Address, local.From) is not (>= 0 and var block))
            {
                continue;
            }

            var watch = new TraceTreeWatch(block, (int)(local.Address - Store.Blocks[block].Address) + frame.Offset, frame.Length);

            foreach (var change in GetChanges(watch, after < local.From ? local.From : after, to < local.To ? to : local.To))
            {
                hits.Add(new TraceTreeWatchHit(Store.GetPoint(change.Index), change.Index));
            }
        }
    }

    private (List<TraceTreeWatch> Watches, TracePosition Until) GetWatches(TraceTreeWatchPath path, TracePosition position)
    {
        var reader = new MemoryHistoryReader(Store, position);

        var watches = new List<TraceTreeWatch> { path.Root };

        var until = Store.Blocks[path.Root.Block].ToPosition;

        var address = GetAddress(path.Root);

        foreach (var offset in path.Offsets)
        {
            if (!reader.TryRead(address, out ulong target) || target == 0)
            {
                break;
            }

            address = target + (ulong)offset;

            var block = reader.GetBlock(address);

            if (block < 0)
            {
                break;
            }

            var length = watches.Count == path.Offsets.Length ? path.Length : PointerSize;

            watches.Add(new TraceTreeWatch(block, (int)(address - Store.Blocks[block].Address), length));

            if (Store.Blocks[block].ToPosition < until)
            {
                until = Store.Blocks[block].ToPosition;
            }
        }

        return (watches, until);
    }

    private TracePosition? GetFirstWrite(List<TraceTreeWatch> watches, int count, TracePosition after, TracePosition to)
    {
        TracePosition? first = null;

        for (var index = 0; index < count; index++)
        {
            var watch = watches[index];

            foreach (var write in Store.GetWrites(watch.Block, watch.Offset, watch.Length, after, to))
            {
                if (first is not { } current || write.Position < current)
                {
                    first = write.Position;
                }

                break;
            }
        }

        return first;
    }

    private ulong GetAddress(TraceTreeWatch watch) => Store.Blocks[watch.Block].Address + (ulong)watch.Offset;

    private ulong? GetHeldTarget(TraceTreeWatch pointer, MemoryHistoryReader reader, TracePosition at)
    {
        var address = GetAddress(pointer);

        if (!reader.TryRead(address, out ulong target))
        {
            return null;
        }

        if (target != 0)
        {
            return target;
        }

        foreach (var change in Store.GetChanges(pointer.Block, pointer.Offset, pointer.Length, at, false))
        {
            if (new MemoryHistoryReader(Store, change.Position).TryRead(address, out ulong held) && held != 0)
            {
                return held;
            }
        }

        return null;
    }

    private bool IsRecordTouched(TraceTreeRecordWatch watch, TracePosition after, TracePosition to)
        => IsFieldTouched(watch.Holder, watch.Pointer, after, to)
           || watch.Slot is { } slot && IsFieldTouched(watch.Holder, slot, after, to)
           || watch.FillBlocks.Any(b => FillPositions.TryGetValue(b, out var fills) && GetFills(fills, after, to).Any());

    private bool IsFieldTouched(ulong holder, MemoryField field, TracePosition after, TracePosition to)
    {
        var address = holder + (ulong)field.Offset;

        var block = Store.GetBlock(address, after);

        return block < 0
               || block != Store.GetBlock(address, to)
               || Store.IsWritten(block, (int)(address - Store.Blocks[block].Address), field.Length, after, to, isChange: false);
    }

    private (ulong Pointer, int Slot)? GetRecordSource(TraceTreeRecordWatch watch, TracePosition position, MemoryHistoryImageCache images)
    {
        var memory = new MemoryHistoryReader(Store, GetRecordPosition(watch, position), images);

        if (!memory.TryRead(watch.Holder, watch.Pointer, out ulong pointer))
        {
            return null;
        }

        if (watch.Slot is not { } slotField)
        {
            return (pointer, 0);
        }

        return memory.TryRead(watch.Holder, slotField, out int slot) ? (pointer, slot) : null;
    }

    private Dictionary<int, List<TracePosition>> GetFillPositions()
    {
        var positions = new Dictionary<int, List<TracePosition>>();

        foreach (var (source, _, position, _) in Repository.Fills)
        {
            if (Store.GetBlock(source, position) is not (>= 0 and var block))
            {
                continue;
            }

            if (!positions.TryGetValue(block, out var fills))
            {
                fills = [];

                positions[block] = fills;
            }

            fills.Add(position);
        }

        foreach (var fills in positions.Values)
        {
            fills.Sort();
        }

        return positions;
    }

    private static IEnumerable<TracePosition> GetFills(List<TracePosition> fills, TracePosition after, TracePosition to)
    {
        var found = fills.BinarySearch(after);

        var index = found >= 0 ? found : ~found;

        while (index < fills.Count && fills[index] <= after)
        {
            index++;
        }

        while (index < fills.Count && fills[index] <= to)
        {
            yield return fills[index];

            index++;
        }
    }

    private static TracePosition? GetLastFill(List<TracePosition> fills, TracePosition position)
    {
        var index = fills.BinarySearch(position);

        var last = index >= 0 ? index : ~index - 1;

        return last >= 0 ? fills[last] : null;
    }

    private IEnumerable<MemoryHistoryWrite> GetValueWrites(TraceTreeWatch watch, TracePosition after, TracePosition to)
        => Store.GetWrites(watch.Block, watch.Offset, watch.Length, after, to).Where(w => w.Type != MemoryHistoryAccessType.Read);

    private IEnumerable<MemoryHistoryWrite> GetChanges(TraceTreeWatch watch, TracePosition after, TracePosition to)
        => Store.GetWrites(watch.Block, watch.Offset, watch.Length, after, to).Where(w => w.Type == MemoryHistoryAccessType.Changed);
}
