namespace InternalsViewer.Query.FullTrace.Memory.History.Values;

public sealed class MemoryHistoryImageCache
{
    private MemoryHistoryImageCache(MemoryHistoryStore store, bool isForward)
    {
        Store = store;
        IsForward = isForward;
    }

    private MemoryHistoryStore Store { get; }

    private bool IsForward { get; }

    private Dictionary<int, (MemoryHistoryImage Image, int WriteCount, TracePosition Position)> Images { get; } = [];

    private Dictionary<(int Block, int WriteCount), MemoryHistoryImage> FixedImages { get; } = [];

    public static MemoryHistoryImageCache Forward(MemoryHistoryStore store) => new(store, true);

    internal static MemoryHistoryImageCache Fixed(MemoryHistoryStore store) => new(store, false);

    public (MemoryHistoryImage Image, int WriteCount) Get(int block, TracePosition position)
        => IsForward ? GetForward(block, position) : GetFixed(block, position);

    private (MemoryHistoryImage Image, int WriteCount) GetForward(int block, TracePosition position)
    {
        if (!Images.TryGetValue(block, out var cached) || position < cached.Position)
        {
            cached = (Store.GetImage(block, -1), 0, position);
        }

        var count = Store.Advance(block, cached.Image, cached.WriteCount, position);

        Images[block] = (cached.Image, count, position);

        return (cached.Image, count);
    }

    private (MemoryHistoryImage Image, int WriteCount) GetFixed(int block, TracePosition position)
    {
        var count = Store.GetWriteCount(block, position);

        if (!FixedImages.TryGetValue((block, count), out var image))
        {
            image = Store.GetImage(block, count - 1);

            FixedImages[(block, count)] = image;
        }

        return (image, count);
    }
}
