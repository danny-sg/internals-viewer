namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeWatchChain(List<TraceTreeWatch> Watches, long[] Offsets, int Length)
{
    public TraceTreeFrameWatch? Frame { get; init; }

    public TraceTreeRecordWatch? Record { get; init; }
}
