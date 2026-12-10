namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public readonly record struct TraceTreeChange(TracePoint Point, int ReplayNodeIndex, int CallIndex);
