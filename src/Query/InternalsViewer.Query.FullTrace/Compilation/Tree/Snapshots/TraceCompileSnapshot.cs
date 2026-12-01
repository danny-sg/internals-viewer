namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public sealed record TraceCompileSnapshot(TracePosition Position, int Unit, List<TraceCompileSnapshotNode> Nodes);
