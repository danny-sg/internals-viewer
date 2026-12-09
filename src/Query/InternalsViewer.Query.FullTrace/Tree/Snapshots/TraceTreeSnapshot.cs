namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeSnapshot(TracePosition Position, int Unit, List<TraceTreeSnapshotNode> Nodes);
