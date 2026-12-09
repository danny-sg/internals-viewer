namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public readonly record struct TraceCompileLocal(ulong Owner, string Field, ulong Address, TracePosition From, TracePosition To);
