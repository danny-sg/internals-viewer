using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;

public readonly record struct PlanOutputLink(PlanOutputLinkType Type, ulong Address, TracePosition Position)
{
    public int Slot { get; init; } = -1;

    public int? Offset { get; init; }

    public ulong Source { get; init; }

    internal int SourceOffset { get; init; }

    public int Depth { get; init; }

    public MemoryField? Field { get; init; }

    internal bool IsRoute { get; init; }

    internal string? ClassName { get; init; }
}
