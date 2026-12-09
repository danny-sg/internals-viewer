namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public readonly record struct TraceTreeLocal(ulong Owner, string Field, ulong Address, TracePosition From, TracePosition To);
