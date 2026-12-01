namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed record TraceCompileSnapshot(TracePosition Position, int Unit, List<TraceCompileSnapshotNode> Nodes);
