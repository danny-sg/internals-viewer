using System.Buffers.Binary;
using System.Collections.Concurrent;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;

namespace InternalsViewer.Query.FullTrace.Memory.History;

public sealed class MemoryHistoryChangeReader(MemoryHistoryStore store, TraceBufferPool pool, TracePosition from, TracePosition to)
{
    private const int PointerSize = MemoryHistoryPointerReader.PointerSize;

    public TracePosition From { get; } = from;

    public TracePosition To { get; } = to;

    private MemoryHistoryStore Store { get; } = store;

    private TraceBufferPool Pool { get; } = pool;

    private ConcurrentDictionary<int, Dictionary<int, MemoryHistorySlotChangeList>> Changes { get; } = new();

    public Dictionary<int, MemoryHistorySlotChangeList> GetSlotChanges(int block) => Changes.GetOrAdd(block, CountChanges);

    public List<MemoryHistoryWrite> GetDataChanges(int block) => GetDataChanges(block, 0, int.MaxValue);

    public List<MemoryHistoryWrite> GetDataChanges(int block, ulong address, int size)
        => address < Store.Blocks[block].Address
            ? []
            : GetDataChanges(block, (int)(address - Store.Blocks[block].Address), size > 0 ? size : int.MaxValue);

    public List<MemoryHistoryWrite> GetReferenceChanges(ulong slot, TracePosition position)
        => slot != 0
           && Store.GetBlock(slot, position) is >= 0 and var block
           && GetSlotChanges(block).TryGetValue((int)(slot - Store.Blocks[block].Address), out var changes)
            ? [.. changes.References.Values.OrderBy(w => w.Position)]
            : [];

    internal static IEnumerable<int> GetTouchedSlots(MemoryHistoryWrite write, int first, int count)
    {
        var start = Math.Max(0, (write.Offset - first) / PointerSize);

        var end = Math.Min(count, (write.Offset + write.Length - first + PointerSize - 1) / PointerSize);

        for (var slot = start; slot < end; slot++)
        {
            yield return slot;
        }
    }

    internal static ulong? Read(byte[] data, bool[] known, int offset)
        => known.AsSpan(offset, PointerSize).Contains(false) ? null : BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(offset));

    private List<MemoryHistoryWrite> GetDataChanges(int block, int offset, int length)
        =>
        [
            .. GetSlotChanges(block).Where(s => s.Key >= offset && s.Key - offset < length)
                                    .SelectMany(s => s.Value.Data)
                                    .DistinctBy(w => w.Position)
        ];

    private Dictionary<int, MemoryHistorySlotChangeList> CountChanges(int block)
    {
        var info = Store.Blocks[block];

        var data = new byte[info.Size];

        var known = new bool[info.Size];

        var first = (int)((PointerSize - info.Address % PointerSize) % PointerSize);

        var count = Math.Max(0, (info.Size - first) / PointerSize);

        var values = new ulong?[count];

        var isPointer = new bool[count];

        var references = new ulong?[count];

        var setters = new MemoryHistoryWrite?[count];

        var referenceChanges = new List<MemoryHistoryWrite>?[count];

        var dataChanges = new List<MemoryHistoryWrite>?[count];

        foreach (var write in Store.GetWrites(block))
        {
            Store.Apply(write, data, known);

            foreach (var slot in GetTouchedSlots(write, first, count))
            {
                var value = Read(data, known, first + slot * PointerSize);

                if (value == values[slot])
                {
                    continue;
                }

                values[slot] = value;

                var wasPointer = isPointer[slot];

                var target = value is { } pointer and not 0
                    ? MemoryHistoryPointerReader.GetTarget(Store, Pool, pointer, write.Position)
                    : null;

                isPointer[slot] = target is not null;

                bool isSetup;

                if (setters[slot] is not { } setter)
                {
                    isSetup = true;

                    if (value is not (null or 0))
                    {
                        setters[slot] = write;
                    }
                }
                else
                {
                    isSetup = IsSameCall(write, setter);
                }

                if (target is { } found && found.Block != block)
                {
                    if (!isSetup && references[slot] is { } previous && previous != value)
                    {
                        (referenceChanges[slot] ??= []).Add(write);
                    }

                    references[slot] = value;
                }
                else if (!wasPointer && !isPointer[slot] && !isSetup)
                {
                    (dataChanges[slot] ??= []).Add(write);
                }
            }
        }

        var counts = new Dictionary<int, MemoryHistorySlotChangeList>();

        for (var slot = 0; slot < count; slot++)
        {
            var writes = dataChanges[slot] ?? [];

            if (values[slot] == 0 && writes.Count > 0)
            {
                var end = writes.Count - 1;

                while (end > 0 && IsSameCall(writes[end - 1], writes[^1]))
                {
                    end--;
                }

                writes.RemoveRange(end, writes.Count - end);
            }

            var moved = (referenceChanges[slot] ?? []).Where(w => w.Position > From && w.Position < To).ToDictionary(w => w.Position);

            List<MemoryHistoryWrite> changed = [.. writes.Where(w => w.Position > From && w.Position < To)];

            if (moved.Count + changed.Count > 0)
            {
                counts[first + slot * PointerSize] = new MemoryHistorySlotChangeList(moved, changed);
            }
        }

        return counts;
    }

    private static bool IsSameCall(MemoryHistoryWrite write, MemoryHistoryWrite other)
        => write.ReplayNodeIndex >= 0 && write.ReplayNodeIndex == other.ReplayNodeIndex && write.CallIndex == other.CallIndex;
}
