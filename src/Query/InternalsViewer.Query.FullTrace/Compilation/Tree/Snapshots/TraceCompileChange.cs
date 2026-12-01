namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public readonly record struct TraceCompileChange(TracePoint Point, int ReplayNodeIndex, int CallIndex);
