namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public sealed record TraceCompileWatchChain(List<TraceCompileWatch> Watches, long[] Offsets, int Length);
