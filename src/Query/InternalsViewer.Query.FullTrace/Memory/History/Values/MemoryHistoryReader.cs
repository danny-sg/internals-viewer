using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Memory.History.Values;

public sealed class MemoryHistoryReader(MemoryHistoryStore store, TracePosition position, MemoryHistoryImageCache? images = null)
    : ITraceMemoryReader
{
    public TracePosition Position { get; } = position;

    public EngineLayout Layout => store.Layout;

    private Dictionary<int, (MemoryHistoryImage Image, int WriteCount, bool[] IsRead)> Images { get; } = [];

    private Dictionary<ulong, int> Blocks { get; } = [];

    public int Read(ulong address, Span<byte> destination)
    {
        var block = GetBlock(address);

        if (block < 0)
        {
            return 0;
        }

        var (image, _, isRead) = GetImage(block);

        var offset = (int)(address - store.Blocks[block].Address);

        var available = Math.Min(destination.Length, image.Data.Length - offset);

        isRead.AsSpan(offset, available).Fill(true);

        var unknown = image.Known.AsSpan(offset, available).IndexOf(false);

        var count = unknown < 0 ? available : unknown;

        image.Data.AsSpan(offset, count).CopyTo(destination);

        return count;
    }

    public int GetBlock(ulong address)
    {
        if (!Blocks.TryGetValue(address, out var block))
        {
            block = store.GetBlock(address, Position);

            Blocks[address] = block;
        }

        return block;
    }

    public bool HasChanged(TracePosition position)
    {
        foreach (var (block, read) in Images)
        {
            if (!store.IsLive(block, position))
            {
                return true;
            }

            var count = store.GetWriteCount(block, position);

            if (count != read.WriteCount
                && IsAnyWritten(store.GetWrites(block), read.IsRead, Math.Min(count, read.WriteCount), Math.Max(count, read.WriteCount)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAnyWritten(IReadOnlyList<MemoryHistoryWrite> writes, bool[] isRead, int from, int to)
    {
        for (var index = from; index < to; index++)
        {
            if (isRead.AsSpan(writes[index].Offset, writes[index].Length).Contains(true))
            {
                return true;
            }
        }

        return false;
    }

    private (MemoryHistoryImage Image, int WriteCount) GetStoreImage(int block)
    {
        var count = store.GetWriteCount(block, Position);

        return (store.GetImage(block, count - 1), count);
    }

    private (MemoryHistoryImage Image, int WriteCount, bool[] IsRead) GetImage(int block)
    {
        if (Images.TryGetValue(block, out var read))
        {
            return read;
        }

        var (image, count) = images?.Get(block, Position) ?? GetStoreImage(block);

        read = (image, count, new bool[image.Data.Length]);

        Images[block] = read;

        return read;
    }
}
