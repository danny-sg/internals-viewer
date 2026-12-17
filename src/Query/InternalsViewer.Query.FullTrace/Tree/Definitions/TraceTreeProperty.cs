using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Tree.Definitions;

public sealed record TraceTreeProperty(string Name,
                                       string Value,
                                       bool IsData = false,
                                       bool IsHeld = false,
                                       bool IsValue = false,
                                       ulong? Address = null,
                                       bool IsId = false,
                                       int Index = -1,
                                       PageAddress? Page = null)
{
    public int MaximumLength { get; init; }

    public TraceTreeValueType ValueType { get; init; }

    public bool IsMember { get; init; }

    public bool IsDisplay { get; init; }

    public TraceTreeWatch? Watch { get; init; }

    internal TraceTreeFrameWatch? FrameWatch { get; init; }

    internal TraceTreeRecordWatch? RecordWatch { get; init; }
}
