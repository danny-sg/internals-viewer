using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal static class TraceCompileObjectReader
{
    private const int PackedLimit = 0x100;

    public static List<TraceCompileTreeObject> Read(
        MemoryHistoryStore store,
        List<(ulong Address, string ClassName, uint Thread, TracePosition Position)> constructions,
        Func<string, TraceCompileNodeType?> getType,
        Func<TraceCompileNodeType?, bool> isExecution,
        Dictionary<int, MemoryHistoryWrite> writes)
    {
        var instances = GetInstances(constructions, getType);

        var objects = new List<TraceCompileTreeObject>();

        foreach (var group in instances.Select(i => (Instance: i, Block: store.GetBlock(i.Address, i.FromPosition)))
                                       .Where(i => i.Block >= 0)
                                       .GroupBy(i => i.Block))
        {
            var items = group.Select(i => i.Instance).ToList();

            if (items.Exists(i => i.Type is not null))
            {
                objects.AddRange(ReadBlock(store, group.Key, items, isExecution, writes));
            }
        }

        return [.. objects.OrderBy(o => o.FromPosition)];
    }

    private static List<Instance> GetInstances(List<(ulong Address, string ClassName, uint Thread, TracePosition Position)> constructions,
                                               Func<string, TraceCompileNodeType?> getType)
    {
        var instances = new List<Instance>();

        var latest = new Dictionary<ulong, Instance>();

        foreach (var (address, className, _, position) in constructions)
        {
            var type = getType(className);

            if (latest.TryGetValue(address, out var current) && current.Type == type)
            {
                current.ClassName = className;

                continue;
            }

            var instance = new Instance(address, className, type, position);

            instances.Add(instance);

            latest[address] = instance;
        }

        return instances;
    }

    private static IEnumerable<TraceCompileTreeObject> ReadBlock(MemoryHistoryStore store,
                                                                 int block,
                                                                 List<Instance> instances,
                                                                 Func<TraceCompileNodeType?, bool> isExecution,
                                                                 Dictionary<int, MemoryHistoryWrite> writes)
    {
        var item = store.Blocks[block];

        var addresses = instances.GroupBy(i => i.Address)
                                 .OrderBy(g => g.Key)
                                 .Select(g => (Address: g.Key, Instances: g.OrderBy(i => i.FromPosition).ToList()))
                                 .ToList();

        var starts = addresses.Select(a => (int)(a.Address - item.Address)).ToArray();

        var treeStarts = addresses.Where(a => a.Instances.Exists(i => i.Type is not null))
                                  .Select(a => (int)(a.Address - item.Address))
                                  .ToArray();

        var ends = new int[addresses.Count];

        for (var index = 0; index < addresses.Count; index++)
        {
            ends[index] = GetEnd(store, addresses[index].Instances, starts, treeStarts, index, item.Size);
        }

        var span = ends.Select((e, i) => e - starts[i]).DefaultIfEmpty(0).Max();

        void Attribute(int offset, int length, TracePosition position, MemoryHistoryWrite? write)
        {
            var index = Array.BinarySearch(starts, offset);

            index = index >= 0 ? index : ~index - 1;

            while (index > 0 && starts[index - 1] > offset - span)
            {
                index--;
            }

            for (index = Math.Max(0, index); index < starts.Length && starts[index] < offset + length; index++)
            {
                if (ends[index] <= offset || addresses[index].Instances.FindLast(i => i.FromPosition <= position) is not { } instance)
                {
                    continue;
                }

                if (position > instance.LastUse)
                {
                    instance.LastUse = position;
                }

                if (write is { } written)
                {
                    instance.Writes.Add(position);

                    if (instance.Type is not null)
                    {
                        writes[written.Index] = written;
                    }
                }
            }
        }

        foreach (var write in store.GetWrites(block))
        {
            if (write.Type != MemoryHistoryAccessType.Read)
            {
                Attribute(write.Offset, write.Length, write.Position, write);
            }
        }

        foreach (var read in store.GetReads(block))
        {
            Attribute(read.Offset, read.Length, read.Position, null);
        }

        for (var index = 0; index < addresses.Count; index++)
        {
            var list = addresses[index].Instances;

            for (var at = 0; at < list.Count; at++)
            {
                if (list[at] is not { Type: { } type } instance)
                {
                    continue;
                }

                var to = isExecution(type) ? item.ToPosition : instance.LastUse.Next;

                if (at + 1 < list.Count && list[at + 1].FromPosition < to)
                {
                    to = list[at + 1].FromPosition;
                }

                yield return new TraceCompileTreeObject(instance.Address,
                                                        instance.ClassName,
                                                        type,
                                                        ends[index] - starts[index],
                                                        instance.FromPosition,
                                                        to,
                                                        [.. instance.Writes.Order()]);
            }
        }
    }

    private static int GetEnd(MemoryHistoryStore store, List<Instance> instances, int[] starts, int[] treeStarts, int index, int blockSize)
    {
        var start = starts[index];

        if (instances.FindLast(i => i.Type is not null) is not { } typed)
        {
            return index + 1 < starts.Length ? starts[index + 1] : blockSize;
        }

        var next = Array.Find(treeStarts, s => s > start);

        var end = next > start ? next : blockSize;

        if (store.Layout.GetKnownSize(typed.ClassName) is > 0 and var size)
        {
            return Math.Min(end, start + size);
        }

        return start > 0 ? Math.Min(end, start + PackedLimit) : end;
    }

    private sealed class Instance(ulong address, string className, TraceCompileNodeType? type, TracePosition fromPosition)
    {
        public ulong Address { get; } = address;

        public string ClassName { get; set; } = className;

        public TraceCompileNodeType? Type { get; } = type;

        public TracePosition FromPosition { get; } = fromPosition;

        public TracePosition LastUse { get; set; } = fromPosition;

        public List<TracePosition> Writes { get; } = [];
    }
}
