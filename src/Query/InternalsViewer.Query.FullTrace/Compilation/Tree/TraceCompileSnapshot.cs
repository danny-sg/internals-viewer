namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed record TraceCompileSnapshot(TracePosition Position, int Unit, IReadOnlyList<TraceCompileSnapshotNode> Nodes);
