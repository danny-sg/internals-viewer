namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public readonly record struct TraceCompileChange(TracePoint Point, int ReplayNodeIndex, int CallIndex);
