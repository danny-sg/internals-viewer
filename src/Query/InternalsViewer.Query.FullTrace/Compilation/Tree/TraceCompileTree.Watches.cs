using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Values;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed partial class TraceCompileTree
{
    private const int PointerSize = sizeof(ulong);

    private const int NoWrite = -1;

    public bool IsChanged(TraceCompileWatch watch, TracePosition after, TracePosition to) => GetChanges(watch, after, to).Any();

    public TracePoint? GetNextChange(List<TraceCompileWatch> watches, TracePosition after, TracePosition to)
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

    public TracePoint? GetPreviousChange(List<TraceCompileWatch> watches, TracePosition after, TracePosition before)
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

    public TraceCompileWatchPath? GetWatchPath(TraceCompileWatchChain chain, TracePosition at)
    {
        if (chain.Frame is { } frame)
        {
            return new TraceCompileWatchPath(default, [], chain.Length) { Frame = frame };
        }

        var path = GetWatchPath(chain.Watches, at);

        return path is not null && chain.Offsets.Length > 0
            ? path with { Offsets = [.. path.Offsets, .. chain.Offsets], Length = chain.Length }
            : path;
    }

    public TraceCompileWatchPath? GetWatchPath(List<TraceCompileWatch> watches, TracePosition at)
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

        return new TraceCompileWatchPath(root, [.. offsets], watches[0].Length);
    }

    public List<TraceCompileWatchHit> GetHits(List<TraceCompileWatchPath> paths, TracePosition after, TracePosition to)
    {
        var hits = new List<TraceCompileWatchHit>();

        foreach (var path in paths)
        {
            if (path.Frame is { } frame)
            {
                AddFrameHits(frame, after, to, hits);
            }
            else
            {
                AddHits(path, after, to, hits);
            }
        }

        return [.. hits.DistinctBy(h => h.Point).OrderBy(h => h.Point.Position)];
    }

    private void AddHits(TraceCompileWatchPath path, TracePosition after, TracePosition to, List<TraceCompileWatchHit> hits)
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
                    hits.Add(new TraceCompileWatchHit(Store.GetPoint(change.Index), change.Index));
                }
            }

            position = next;
        }
    }

    private void AddFrameHits(TraceCompileFrameWatch frame, TracePosition after, TracePosition to, List<TraceCompileWatchHit> hits)
    {
        foreach (var owner in frame.Owners)
        {
            if (Calls.TryGetValue((owner, frame.Field), out var calls))
            {
                AddCallHits(calls, after, to, hits);
            }

            if (frame.Offset >= 0 && Locals.TryGetValue((owner, frame.Field), out var locals))
            {
                AddLocalHits(locals, frame, after, to, hits);
            }
        }
    }

    private static void AddCallHits(TraceCompileCall[] calls, TracePosition after, TracePosition to, List<TraceCompileWatchHit> hits)
    {
        foreach (var call in calls)
        {
            foreach (var point in (ReadOnlySpan<TracePoint>)[call.From, call.To])
            {
                if (after <= point.Position && point.Position <= to)
                {
                    hits.Add(new TraceCompileWatchHit(point, NoWrite));
                }
            }
        }
    }

    private void AddLocalHits(TraceCompileLocal[] locals,
                              TraceCompileFrameWatch frame,
                              TracePosition after,
                              TracePosition to,
                              List<TraceCompileWatchHit> hits)
    {
        foreach (var local in locals.Where(l => l.From <= to && after < l.To))
        {
            if (Store.GetBlock(local.Address, local.From) is not (>= 0 and var block))
            {
                continue;
            }

            var watch = new TraceCompileWatch(block, (int)(local.Address - Store.Blocks[block].Address) + frame.Offset, frame.Length);

            foreach (var change in GetChanges(watch, after < local.From ? local.From : after, to < local.To ? to : local.To))
            {
                hits.Add(new TraceCompileWatchHit(Store.GetPoint(change.Index), change.Index));
            }
        }
    }

    private (List<TraceCompileWatch> Watches, TracePosition Until) GetWatches(TraceCompileWatchPath path, TracePosition position)
    {
        var reader = new MemoryHistoryReader(Store, position);

        var watches = new List<TraceCompileWatch> { path.Root };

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

            watches.Add(new TraceCompileWatch(block, (int)(address - Store.Blocks[block].Address), length));

            if (Store.Blocks[block].ToPosition < until)
            {
                until = Store.Blocks[block].ToPosition;
            }
        }

        return (watches, until);
    }

    private TracePosition? GetFirstWrite(List<TraceCompileWatch> watches, int count, TracePosition after, TracePosition to)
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

    private ulong GetAddress(TraceCompileWatch watch) => Store.Blocks[watch.Block].Address + (ulong)watch.Offset;

    private ulong? GetHeldTarget(TraceCompileWatch pointer, MemoryHistoryReader reader, TracePosition at)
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

    private IEnumerable<MemoryHistoryWrite> GetChanges(TraceCompileWatch watch, TracePosition after, TracePosition to)
        => Store.GetWrites(watch.Block, watch.Offset, watch.Length, after, to).Where(w => w.Type == MemoryHistoryAccessType.Changed);
}
