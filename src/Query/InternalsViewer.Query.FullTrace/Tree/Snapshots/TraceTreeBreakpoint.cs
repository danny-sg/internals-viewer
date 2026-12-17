using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public readonly record struct TraceTreeBreakpoint(string ObjectPath, int ObjectIndex, string Field, int Index)
{
    internal long PathRoot { get; init; }

    internal TraceTreeBreakpointType BreakpointType { get; init; }

    public static TraceTreeBreakpoint Create(TraceTreeSnapshotNode owner, string field, int index)
        => new(owner.ObjectPath, owner.Index, field, index) { PathRoot = owner.PathRoot };

    public static TraceTreeBreakpoint Create(TraceTreeSnapshotNode node, TraceTreeBreakpointType breakpointType)
        => new(node.ObjectPath, node.Index, string.Empty, -1) { PathRoot = node.PathRoot, BreakpointType = breakpointType };
}
