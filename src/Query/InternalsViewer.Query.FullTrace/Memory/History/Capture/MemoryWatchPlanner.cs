using InternalsViewer.Query.FullTrace.Memory.Allocation;
using System.Runtime.InteropServices;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;
using InternalsViewer.Query.FullTrace.Replay.Native;

namespace InternalsViewer.Query.FullTrace.Memory.History.Capture;

internal static class MemoryWatchPlanner
{
    public const ulong MaximumBlockSize = 64 << 20;

    public static MemoryHistoryAllocation[] GetAllocations(TraceCallStore calls,
                                                           IEnumerable<AllocationFunction> functions,
                                                           MemoryBlock[]? buffers = null,
                                                           MemoryBlock[]? pages = null,
                                                           List<MemoryBlock>? pools = null)
    {
        var events =
            new List<(TracePosition Position, ulong Pointer, ulong Bytes, uint Thread, bool IsClerkPage, bool IsArray, bool IsPool)>();

        foreach (var function in functions.Where(IsWatched))
        {
            if (calls.GetCallList(function.Address, 0) is not { } list)
            {
                continue;
            }

            for (var index = 0; index < list.Count; index++)
            {
                var call = list[index];

                if (!function.IsCounted(call))
                {
                    continue;
                }

                var thread = list.GetThreadId(index);

                if (function.GetReleased(call) is not 0 and var released)
                {
                    events.Add((list.GetFromPosition(index), released, 0, thread, false, false, false));
                }

                if (function.IsAllocation
                    && call.ReturnedValue >= TraceAddress.MinimumAddress
                    && function.GetByteCount(call) is > 0 and <= MaximumBlockSize and var bytes)
                {
                    events.Add((list.GetToPosition(index),
                                call.ReturnedValue,
                                bytes,
                                thread,
                                function.CarriesClerk,
                                function.Operation == AllocationOperation.AllocateArray,
                                false));
                }
            }
        }

        foreach (var block in pools ?? [])
        {
            events.Add((block.FromPosition, block.Address, block.Size, block.Thread, false, false, true));

            if (block.ToPosition.IsKnown)
            {
                events.Add((block.ToPosition, block.Address, 0, block.Thread, false, false, true));
            }
        }

        var live = new Dictionary<ulong,
            List<(ulong Bytes, uint Thread, TracePosition Start, bool IsClerkPage, bool IsArray, bool IsPool)>>();

        var allocations = new List<MemoryHistoryAllocation>();

        foreach (var (position, pointer, bytes, thread, isClerkPage, isArray, isPool) in events.OrderBy(e => e.Position))
        {
            if (bytes == 0)
            {
                if (isPool)
                {
                    if (live.TryGetValue(pointer, out var pooled) && pooled.FindIndex(o => o.IsPool) is >= 0 and var ended)
                    {
                        var release = pooled[ended];

                        allocations.Add(new MemoryHistoryAllocation(
                                            new MemoryBlock(pointer, release.Bytes, release.Thread, release.Start, position),
                                            release.IsClerkPage,
                                            IsArray: release.IsArray));

                        pooled.RemoveAt(ended);
                    }
                }
                else if (live.Remove(pointer, out var released))
                {
                    allocations.AddRange(released.Select(r => new MemoryHistoryAllocation(
                                                             new MemoryBlock(pointer, r.Bytes, r.Thread, r.Start, position),
                                                             r.IsClerkPage,
                                                             IsArray: r.IsArray)));
                }

                continue;
            }

            ref var open = ref CollectionsMarshal.GetValueRefOrAddDefault(live, pointer, out _);

            open ??= [];

            if (isPool && open.FindIndex(o => o.IsPool && o.Bytes == bytes) is >= 0 and var handedOut)
            {
                var previous = open[handedOut];

                var block = new MemoryBlock(pointer, previous.Bytes, previous.Thread, previous.Start, position);

                allocations.Add(new MemoryHistoryAllocation(block, previous.IsClerkPage, IsArray: previous.IsArray));

                open.RemoveAt(handedOut);
            }

            if (open.FindIndex(o => o.Bytes == bytes) is >= 0 and var same)
            {
                if (isArray)
                {
                    var block = open[same];

                    block.IsArray = true;

                    open[same] = block;
                }
            }
            else
            {
                open.Add((bytes, thread, position, isClerkPage, isArray, isPool));
            }
        }

        foreach (var (pointer, open) in live)
        {
            allocations.AddRange(open.Select(o => new MemoryHistoryAllocation(
                                                     new MemoryBlock(pointer, o.Bytes, o.Thread, o.Start, TracePosition.Unknown),
                                                     o.IsClerkPage,
                                                     IsArray: o.IsArray)));
        }

        allocations.AddRange((buffers ?? []).Select(b => new MemoryHistoryAllocation(b, IsClerkPage: false, IsBuffer: true)));

        var allocated = allocations.Select(a => a.Block).ToArray();

        allocations.AddRange((pages ?? []).Where(p => !allocated.Any(a => a.Address <= p.Address
                                                                          && p.Address + p.Size <= a.Address + a.Size))
                             .Select(p => new MemoryHistoryAllocation(p, IsClerkPage: false)));

        return [.. allocations.OrderBy(a => a.Block.FromPosition).ThenBy(a => a.Block.Address)];
    }

    public static (List<MemoryBlock> Handouts, List<string> TypesWithoutSize) GetPoolHandouts(TraceCallStore calls,
                                                                                               AddressTable<PoolFunction> functions,
                                                                                               Func<string, int> getSize)
    {
        var handouts = new List<MemoryBlock>();

        var typesWithoutSize = new List<string>();

        foreach (var list in calls.GetCallLists())
        {
            if (!functions.TryGetValue(list.FunctionAddress, out var function))
            {
                continue;
            }

            var size = getSize(function.BlockType);

            if (size <= 0)
            {
                if (!typesWithoutSize.Contains(function.BlockType))
                {
                    typesWithoutSize.Add(function.BlockType);
                }

                continue;
            }

            if (function.Source != PoolAddressSource.Return)
            {
                continue;
            }

            for (var index = 0; index < list.Count; index++)
            {
                if (list[index].ReturnedValue is >= TraceAddress.MinimumAddress and var pointer)
                {
                    handouts.Add(new MemoryBlock(pointer,
                                                 (ulong)size,
                                                 list.GetThreadId(index),
                                                 list.GetFromPosition(index),
                                                 TracePosition.Unknown));
                }
            }
        }

        return (handouts, typesWithoutSize);
    }

    public static WatchRange[] GetRanges(IEnumerable<MemoryBlock> blocks, IEnumerable<WatchRange> others)
    {
        var ranges = blocks.Select(b => new WatchRange(b.Address, b.Size)).Concat(others);

        return [.. IntervalHelper.Coalesce(ranges, r => r.Address, r => r.Address + r.Size)
                                 .Select(r => new WatchRange(r.Start, r.End - r.Start))];
    }

    public static Func<WatchHit, bool> GetWatchFilter(IReadOnlyList<MemoryHistoryAllocation> allocations)
    {
        var index = new WatchedBlockIndex([.. allocations.Select(a => new WatchedBlock(0,
                                                                                       a.Block.Address,
                                                                                       a.Block.Size,
                                                                                       isIterator: false,
                                                                                       isInline: false,
                                                                                       a.IsClerkPage,
                                                                                       a.Block.Thread,
                                                                                       a.Block.FromPosition,
                                                                                       a.Block.ToPosition))]);

        return hit => index.IsLive(hit.Address, hit.Size, hit.Position);
    }

    public static Dictionary<ulong, TracePosition> GetFirstPositions(TraceCallStore calls, IReadOnlySet<ulong> iterators)
    {
        var positions = new Dictionary<ulong, TracePosition>();

        foreach (var list in calls.GetCallLists())
        {
            if (!iterators.Contains(list.InstanceAddress) || !IteratorSymbolLookup.IsIterator(calls.GetFirstNode(list)?.Frame))
            {
                continue;
            }

            var position = list.GetFromPosition(0);

            if (!positions.TryGetValue(list.InstanceAddress, out var first) || position < first)
            {
                positions[list.InstanceAddress] = position;
            }
        }

        return positions;
    }

    private static bool IsWatched(AllocationFunction function) => function is { IsVirtual: false, IsAllocationOrFree: true };
}
