namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public readonly record struct TraceCompileBreakpoint(string ObjectPath, int ObjectIndex, string Field, int Index)
{
    public static TraceCompileBreakpoint Create(TraceCompileSnapshotNode owner, string field, int index)
        => new(owner.ObjectPath, owner.Index, field, index);
}
