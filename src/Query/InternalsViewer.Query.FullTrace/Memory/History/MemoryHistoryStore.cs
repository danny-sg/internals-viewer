using InternalsViewer.Query.FullTrace.Memory.Allocation;
using System.Buffers.Binary;
using System.Collections;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.Helpers;

namespace InternalsViewer.Query.FullTrace.Memory.History;

public sealed partial class MemoryHistoryStore
{
    private const int ArrayCountSize = sizeof(ulong);

    private const int PaddedArrayCountSize = 2 * sizeof(ulong);

    internal const int WriteCacheSlots = 128;

    internal const int ReadCacheSlots = 32;

    internal MemoryHistoryStore(MemoryHistoryBlock[] blocks,
                                MemoryHistoryAccessTable writes,
                                IReadOnlyDictionary<int, ulong> iterators,
                                TraceTimeline? timeline,
                                MemoryHistoryAccessTable? reads = null,
                                int[]? readStarts = null,
                                MemoryHistoryInstance[]? instances = null)
    {
        Blocks = blocks;
        BlockArray = blocks;
        Writes = writes;
        Iterators = iterators;
        Timeline = timeline;
        Reads = reads ?? MemoryHistoryAccessTable.Empty;
        ReadStarts = readStarts ?? [];
        Instances = instances ?? [];
    }

    public static MemoryHistoryStore Empty { get; } = new([], MemoryHistoryAccessTable.Empty, new Dictionary<int, ulong>(), null);

    public IReadOnlyList<MemoryHistoryBlock> Blocks { get; }

    internal int WriteCount => Writes.Count;

    public int ReadCount => Reads.Count;

    public EngineLayout Layout { get; private init; } = EngineLayout.Latest;

    private MemoryHistoryBlock[] BlockArray { get; }

    private MemoryHistoryAccessTable Writes { get; }

    private IReadOnlyDictionary<int, ulong> Iterators { get; }

    private TraceTimeline? Timeline { get; }

    private MemoryHistoryAccessTable Reads { get; }

    private int[] ReadStarts { get; }

    private MemoryHistoryInstance[] Instances { get; }

    private BlockCache<uint> ArrayCounts => field ??= new(FindArrayCount);

    private AddressOrder Addresses => field ??= GetAddressOrder(isStack: false);

    private AddressOrder StackAddresses => field ??= GetAddressOrder(isStack: true);

    internal (ulong FirstElement, uint Count)? GetArray(int block) => GetArray(block, ArrayCountSize);

    internal (ulong FirstElement, uint Count)? GetPaddedArray(int block) => GetArray(block, PaddedArrayCountSize);

    public IReadOnlyList<MemoryHistoryWrite> GetWrites(int block)
        => block >= 0 && block < BlockArray.Length
            ? new WriteList(this, BlockArray[block].FirstWrite, BlockArray[block].WriteCount)
            : [];

    public ulong GetIterator(MemoryHistoryWrite write) => Iterators.GetValueOrDefault(write.ReplayNodeIndex);

    public (int First, int Count) GetReadRange(int block)
        => block >= 0 && block + 1 < ReadStarts.Length ? (ReadStarts[block], ReadStarts[block + 1] - ReadStarts[block]) : (0, 0);

    public IReadOnlyList<MemoryHistoryRead> GetReads(int block)
        => GetReadRange(block) is (var first, > 0 and var count) ? new ReadList(this, first, count) : [];

    public (int First, int Count) GetReadRange(int block, TracePosition from, TracePosition to)
    {
        var (first, count) = GetReadRange(block);

        var start = Reads.GetLowerBound(first, first + count, from, strict: false);

        var end = Reads.GetLowerBound(start, first + count, to, strict: true);

        return (start, end - start);
    }

    public MemoryHistoryRead GetRead(int index)
    {
        var read = Reads[index];

        var (replayNodeIndex, callIndex) = GetCall(read.SpanId);

        return new MemoryHistoryRead(read.Position, replayNodeIndex, callIndex, read.Offset, read.Length, read.Count);
    }

    public TracePoint GetReadPoint(int index)
    {
        var read = Reads[index];

        return new TracePoint(read.Position, GetInstructions(read.SpanId, read.Position));
    }

    internal byte[] GetBytes(MemoryHistoryWrite write)
    {
        var bytes = new byte[write.Length];

        CopyBytes(write, 0, bytes);

        return bytes;
    }

    internal void CopyBytes(MemoryHistoryWrite write, int start, Span<byte> destination)
        => Writes.CopyBytes(write.Index, start, destination);

    public void Apply(MemoryHistoryWrite write, Span<byte> data, Span<bool> known)
    {
        CopyBytes(write, 0, data.Slice(write.Offset, write.Length));

        known.Slice(write.Offset, write.Length).Fill(true);
    }

    internal TracePoint GetPoint(uint thread, TracePosition position)
        => new(position, Timeline?.GetInnermostSpan(thread, position) is { } span ? Timeline.GetInstructions(span, position) : 0);

    internal int GetReplayNodeIndex(uint thread, TracePosition position)
        => Timeline?.GetInnermostSpan(thread, position) is { } span ? span.ReplayNodeIndex : -1;

    public TracePoint GetPoint(int index)
    {
        var write = Writes[index];

        return new TracePoint(write.Position, GetInstructions(write.SpanId, write.Position));
    }

    public MemoryHistoryImage GetImage(int block, int writeIndex)
    {
        var size = BlockArray[block].Size;

        var image = new MemoryHistoryImage(new byte[size], new bool[size], new bool[size]);

        using var writes = GetBlockWrites(block);

        for (var index = 0; index < writes.Length && index <= writeIndex; index++)
        {
            Apply(writes, index, image);
        }

        return image;
    }

    internal int Advance(int block, MemoryHistoryImage image, int writeCount, TracePosition position)
    {
        using var writes = GetBlockWrites(block);

        var index = writeCount;

        while (index < writes.Length && writes[index].Position <= position)
        {
            Apply(writes, index, image);

            index++;
        }

        return index;
    }

    internal int[] GetLastWrites(int block, int writeIndex)
    {
        var lastWrites = new int[BlockArray[block].Size];

        using var writes = GetBlockWrites(block);

        for (var index = 0; index < writes.Length && index <= writeIndex; index++)
        {
            lastWrites.AsSpan(writes[index].Offset, writes[index].Length).Fill(index);
        }

        return lastWrites;
    }

    public int GetWriteCount(int block, TracePosition position)
    {
        var first = BlockArray[block].FirstWrite;

        return Writes.GetLowerBound(first, first + BlockArray[block].WriteCount, position, strict: true) - first;
    }

    public int GetBlock(ulong address, TracePosition position)
        => GetBlock(StackAddresses, address, position) is >= 0 and var stack ? stack : GetBlock(Addresses, address, position);

    public int GetFreedBlock(ulong address, TracePosition position)
    {
        var found = -1;

        foreach (var at in Addresses.Addresses.GetCandidates(address))
        {
            var block = Addresses.Blocks[at];

            var item = BlockArray[block];

            if (address < item.Address + (ulong)item.Size
                && item.ToPosition <= position
                && (found < 0 || BlockArray[found].ToPosition < item.ToPosition))
            {
                found = block;
            }
        }

        return found;
    }

    public bool IsLive(int block, TracePosition position)
        => BlockArray[block] is { InstanceCount: > 0 }
            ? GetInstance(block, position) >= 0
            : BlockArray[block].FromPosition <= position && position < BlockArray[block].ToPosition;

    public IReadOnlyList<MemoryHistoryInstance> GetInstances(int block)
        => block >= 0 && block < BlockArray.Length
            ? new ArraySegment<MemoryHistoryInstance>(Instances, BlockArray[block].FirstInstance, BlockArray[block].InstanceCount)
            : ArraySegment<MemoryHistoryInstance>.Empty;

    internal int GetInstance(int block, TracePosition position)
    {
        ReadOnlySpan<MemoryHistoryInstance> instances = Instances.AsSpan(BlockArray[block].FirstInstance, BlockArray[block].InstanceCount);

        var index = SortedSearch.FirstAfter(instances, position, i => i.FromPosition) - 1;

        return index >= 0 && position < instances[index].ToPosition ? index : -1;
    }

    internal TracePosition? GetInstanceEnd(int block, TracePosition position)
        => GetInstance(block, position) is >= 0 and var instance
            ? Instances[BlockArray[block].FirstInstance + instance].ToPosition
            : null;

    internal bool TryGetWrittenValue(MemoryHistoryWrite write, int offset, out uint value)
    {
        var start = offset - write.Offset;

        if (start < 0 || start + sizeof(uint) > write.Length)
        {
            value = 0;

            return false;
        }

        value = BinaryPrimitives.ReadUInt32LittleEndian(GetBytes(write)[start..]);

        return true;
    }

    public MemoryHistoryWrite GetWrite(int index) => GetWrite(index, Writes[index]);

    internal bool IsChanged(int block, int offset, int length) => GetChanges(block, offset, length, null, true).Any();

    public IEnumerable<MemoryHistoryWrite> GetChanges(int block, int offset, int length, TracePosition? position, bool isNext)
    {
        if (block < 0 || block >= BlockArray.Length)
        {
            yield break;
        }

        using var writes = GetBlockWrites(block);

        var step = isNext ? 1 : -1;

        var start = position is not { } from
            ? isNext ? 0 : writes.Length - 1
            : isNext ? writes.GetFirstAfter(from) : writes.GetFirstAtOrAfter(from) - 1;

        for (var index = start; index >= 0 && index < writes.Length; index += step)
        {
            var write = writes[index];

            if (write.Type == MemoryHistoryAccessType.Changed && write.Offset < offset + length && offset < write.Offset + write.Length)
            {
                yield return GetWrite(BlockArray[block].FirstWrite + index, write);
            }
        }
    }

    internal bool IsWritten(int block, int offset, int length, TracePosition from, TracePosition to, bool isChange)
    {
        if (block < 0 || block >= BlockArray.Length)
        {
            return false;
        }

        using var writes = GetBlockWrites(block);

        var end = writes.GetFirstAfter(to);

        for (var index = writes.GetFirstAfter(from); index < end; index++)
        {
            var write = writes[index];

            if ((!isChange || write.Type == MemoryHistoryAccessType.Changed)
                && write.Offset < offset + length
                && offset < write.Offset + write.Length)
            {
                return true;
            }
        }

        return false;
    }

    internal IEnumerable<MemoryHistoryWrite> GetWrites(int block, int offset, int length, TracePosition from, TracePosition to)
    {
        if (block < 0 || block >= BlockArray.Length)
        {
            yield break;
        }

        using var writes = GetBlockWrites(block);

        var end = writes.GetFirstAfter(to);

        for (var index = writes.GetFirstAfter(from); index < end; index++)
        {
            var write = writes[index];

            if (write.Offset < offset + length && offset < write.Offset + write.Length)
            {
                yield return GetWrite(BlockArray[block].FirstWrite + index, write);
            }
        }
    }

    internal List<(TracePosition Position, byte[]? Value)> GetRangeValues(int block,
                                                                         int offset,
                                                                         int length,
                                                                         TracePosition from,
                                                                         TracePosition to)
    {
        if (block < 0 || block >= BlockArray.Length)
        {
            return [(from, null)];
        }

        var value = new byte[length];

        var known = new bool[length];

        using var writes = GetBlockWrites(block);

        var start = writes.GetFirstAfter(from);

        var end = writes.GetFirstAfter(to, start);

        ReadBefore(writes, start, offset, value, known);

        List<(TracePosition Position, byte[]? Value)> values = [(from, GetKnownValue(value, known))];

        TracePosition? pending = null;

        for (var index = start; index < end; index++)
        {
            var write = writes[index];

            if (pending is { } written && write.Position != written)
            {
                values.Add((written, GetKnownValue(value, known)));

                pending = null;
            }

            if (GetOverlap(write, offset, length) is not { } overlap)
            {
                continue;
            }

            var bytes = writes.GetBytes(index);

            var copied = Math.Min(overlap.Last, write.Offset + bytes.Length) - overlap.First;

            if (copied > 0)
            {
                bytes.Slice(overlap.First - write.Offset, copied).CopyTo(value.AsSpan(overlap.First - offset));
            }

            known.AsSpan(overlap.First - offset, overlap.Last - overlap.First).Fill(true);

            pending = write.Position;
        }

        if (pending is { } last)
        {
            values.Add((last, GetKnownValue(value, known)));
        }

        return values;
    }

    internal string? GetWriterSymbol(MemoryHistoryWrite write) => Timeline?.GetNode(write.ReplayNodeIndex)?.Symbol;

    public (int First, int Count) GetChangedWriteRange(int block, TracePosition from, TracePosition to)
    {
        using var writes = GetBlockWrites(block);

        var start = writes.GetFirstAtOrAfter(from);

        var end = writes.GetFirstAfter(to, start);

        while (start < end && writes[start].Type != MemoryHistoryAccessType.Changed)
        {
            start++;
        }

        while (end > start && writes[end - 1].Type != MemoryHistoryAccessType.Changed)
        {
            end--;
        }

        return (BlockArray[block].FirstWrite + start, end - start);
    }

    public (int Offset, int Length) GetChangedExtent(MemoryHistoryWrite write)
        => (write.Offset, write.Type == MemoryHistoryAccessType.Changed ? write.Length : 0);

    internal TracePosition GetCreatedPosition(int block)
        => BlockArray[block] is { IsInline: true, WriteCount: > 0 } inline ? Writes[inline.FirstWrite].Position : BlockArray[block].FromPosition;

    internal TracePosition GetFirstWrite(int block, int offset)
    {
        var found = TracePosition.Unknown;

        foreach (var write in GetWrites(block))
        {
            if (write.Type != MemoryHistoryAccessType.Read
                && write.Offset <= offset
                && offset < write.Offset + write.Length
                && (!found.IsKnown || write.Position < found))
            {
                found = write.Position;
            }
        }

        return found;
    }

    public bool IsCreatedWithin(int block, TracePosition from, TracePosition to)
        => GetCreatedPosition(block) is var created && from <= created && created <= to;

    internal CallTreeNode? GetAllocatingCall(int block, TraceTimeline timeline)
        => timeline.GetNode(BlockArray[block].ReplayNodeIndex)?.GetAncestors().FirstOrDefault(n => !AllocationFunction.IsAllocatorFrame(n.Frame));

    internal MemoryHistoryStore WithLayout(EngineLayout layout)
        => ReferenceEquals(layout, Layout)
            ? this
            : new(BlockArray, Writes, Iterators, Timeline, Reads, ReadStarts, Instances) { Layout = layout };

    private WriteRange GetBlockWrites(int block) => new(Writes, BlockArray[block].FirstWrite, BlockArray[block].WriteCount);

    private static void Apply(in WriteRange writes, int index, MemoryHistoryImage image)
    {
        var write = writes[index];

        writes.GetBytes(index).CopyTo(image.Data.AsSpan(write.Offset));

        image.Known.AsSpan(write.Offset, write.Length).Fill(true);

        if (write.Type == MemoryHistoryAccessType.Changed)
        {
            image.Changed.AsSpan(write.Offset, write.Length).Fill(true);
        }
    }

    private MemoryHistoryWrite GetWrite(int index, MemoryHistoryAccessEntry write)
    {
        var (replayNodeIndex, callIndex) = GetCall(write.SpanId);

        return new MemoryHistoryWrite(index, write.Position, replayNodeIndex, callIndex, write.Offset, (ushort)write.Length, write.Type);
    }

    private (int ReplayNodeIndex, int CallIndex) GetCall(int spanId) => Timeline?.GetSpanCall(spanId) ?? (-1, -1);

    private ulong GetInstructions(int spanId, TracePosition position) => Timeline?.GetInstructions(spanId, position) ?? 0;

    private bool IsLiveAt(int block, ulong address, TracePosition position)
        => address < BlockArray[block].Address + (ulong)BlockArray[block].Size && IsLive(block, position);

    private int GetBlock(AddressOrder order, ulong address, TracePosition position)
    {
        var found = -1;

        foreach (var at in order.Addresses.GetCandidates(address))
        {
            var block = order.Blocks[at];

            if (IsLiveAt(block, address, position) && (found < 0 || BlockArray[block].Size < BlockArray[found].Size))
            {
                found = block;
            }
        }

        return found;
    }

    private AddressOrder GetAddressOrder(bool isStack)
    {
        int[] blocks = [.. Enumerable.Range(0, BlockArray.Length)
                                     .Where(b => BlockArray[b].IsStack == isStack)
                                     .OrderBy(b => BlockArray[b].Address)];

        return new AddressOrder(blocks,
                                new AddressIndex([.. blocks.Select(b => BlockArray[b].Address)],
                                                 [.. blocks.Select(b => BlockArray[b].Address + (ulong)BlockArray[b].Size)]));
    }

    private (ulong FirstElement, uint Count)? GetArray(int block, int countSize)
        => BlockArray[block].IsArray && ArrayCounts.Get(block) is > 0 and var count && IsFilled(block, countSize, count)
            ? (BlockArray[block].Address + (ulong)countSize, count)
            : null;

    private uint FindArrayCount(int block)
    {
        foreach (var write in GetWrites(block))
        {
            if (TryGetWrittenValue(write, 0, out var count)
                && TryGetWrittenValue(write, sizeof(uint), out var high)
                && high == 0
                && count > 0
                && (IsFilled(block, ArrayCountSize, count) || IsFilled(block, PaddedArrayCountSize, count)))
            {
                return count;
            }
        }

        return 0;
    }

    private bool IsFilled(int block, int countSize, uint count)
        => BlockArray[block].Size - countSize is > 0 and var elementBytes && elementBytes % count == 0;

    private static void ReadBefore(in WriteRange writes, int end, int offset, byte[] value, bool[] known)
    {
        var isSet = new bool[value.Length];

        var remaining = value.Length;

        for (var index = end - 1; index >= 0 && remaining > 0; index--)
        {
            var write = writes[index];

            if (GetOverlap(write, offset, value.Length) is not { } overlap)
            {
                continue;
            }

            var bytes = writes.GetBytes(index);

            for (var blockOffset = overlap.First; blockOffset < overlap.Last; blockOffset++)
            {
                var valueIndex = blockOffset - offset;

                known[valueIndex] = true;

                if (!isSet[valueIndex] && blockOffset - write.Offset < bytes.Length)
                {
                    value[valueIndex] = bytes[blockOffset - write.Offset];

                    isSet[valueIndex] = true;

                    remaining--;
                }
            }
        }
    }

    private static (int First, int Last)? GetOverlap(MemoryHistoryAccessEntry write, int offset, int length)
    {
        var first = Math.Max(write.Offset, offset);

        var last = Math.Min(write.Offset + write.Length, offset + length);

        return first < last ? (first, last) : null;
    }

    private static byte[]? GetKnownValue(byte[] value, bool[] known) => Array.IndexOf(known, false) < 0 ? [.. value] : null;

    private sealed record AddressOrder(int[] Blocks, AddressIndex Addresses);

    private readonly struct WriteRange : IDisposable
    {
        public WriteRange(MemoryHistoryAccessTable table, int first, int count)
        {
            Table = table;
            First = first;
            Length = count;
            Window = table.RentWindow();
        }

        public int Length { get; }

        private MemoryHistoryAccessTable Table { get; }

        private int First { get; }

        private MemoryHistoryAccessTable.ChunkBuffer Window { get; }

        public MemoryHistoryAccessEntry this[int index] => Window.Entries[Load(index)];

        internal ReadOnlySpan<byte> GetBytes(int index) => Window.GetBytes(Load(index));

        internal int GetFirstAtOrAfter(TracePosition position, int from = 0)
            => Table.GetLowerBound(First + from, First + Length, position, strict: false) - First;

        internal int GetFirstAfter(TracePosition position, int from = 0)
            => Table.GetLowerBound(First + from, First + Length, position, strict: true) - First;

        public void Dispose() => Table.ReturnWindow(Window);

        private int Load(int index)
        {
            if (!Window.Contains(First + index))
            {
                Table.Read(First + index, First, First + Length, Window);
            }

            return First + index - Window.First;
        }
    }

    private sealed class WriteList(MemoryHistoryStore store, int first, int count) : IReadOnlyList<MemoryHistoryWrite>
    {
        public int Count => count;

        public MemoryHistoryWrite this[int index]
            => (uint)index < (uint)count ? store.GetWrite(first + index) : throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator<MemoryHistoryWrite> GetEnumerator()
        {
            for (var index = 0; index < count; index++)
            {
                yield return store.GetWrite(first + index);
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class ReadList(MemoryHistoryStore store, int first, int count) : IReadOnlyList<MemoryHistoryRead>
    {
        public int Count => count;

        public MemoryHistoryRead this[int index]
            => (uint)index < (uint)count ? store.GetRead(first + index) : throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator<MemoryHistoryRead> GetEnumerator()
        {
            for (var index = 0; index < count; index++)
            {
                yield return store.GetRead(first + index);
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
