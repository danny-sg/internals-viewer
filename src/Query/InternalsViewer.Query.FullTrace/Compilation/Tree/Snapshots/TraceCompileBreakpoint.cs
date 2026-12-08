using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public readonly record struct TraceCompileBreakpoint(string ObjectPath, int ObjectIndex, string Field, int Index)
{
    public TraceCompileBreakpointType BreakpointType { get; init; }

    public static TraceCompileBreakpoint Create(TraceCompileSnapshotNode owner, string field, int index)
        => new(owner.ObjectPath, owner.Index, field, index);

    public static TraceCompileBreakpoint Create(TraceCompileSnapshotNode node, TraceCompileBreakpointType breakpointType)
        => new(node.ObjectPath, node.Index, string.Empty, -1) { BreakpointType = breakpointType };
}
