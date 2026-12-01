namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;

public sealed partial class TracePageReadList
{
    internal TracePageReadList(TracePageRead[] reads)
    {
        Reads = reads;
    }

    public static TracePageReadList Empty { get; } = new([]);

    public int Count => Reads.Length;

    private TracePageRead[] Reads { get; }

    public TracePageRead this[int index] => Reads[index];
}
