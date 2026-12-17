namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeWatchPath(TraceTreeWatch Root, long[] Offsets, int Length)
{
    public TraceTreeFrameWatch? Frame { get; init; }

    public TraceTreeRecordWatch? Record { get; init; }
}
