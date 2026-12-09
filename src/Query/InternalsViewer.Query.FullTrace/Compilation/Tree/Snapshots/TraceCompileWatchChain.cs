namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public sealed record TraceCompileWatchChain(List<TraceCompileWatch> Watches, long[] Offsets, int Length)
{
    public TraceCompileFrameWatch? Frame { get; init; }
}
