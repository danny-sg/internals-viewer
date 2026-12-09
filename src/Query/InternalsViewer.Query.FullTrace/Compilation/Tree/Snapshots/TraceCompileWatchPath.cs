namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public sealed record TraceCompileWatchPath(TraceCompileWatch Root, long[] Offsets, int Length)
{
    public TraceCompileFrameWatch? Frame { get; init; }
}
