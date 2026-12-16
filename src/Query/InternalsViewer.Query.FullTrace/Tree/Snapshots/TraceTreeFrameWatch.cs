using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeFrameWatch(string Field, List<ulong> Owners)
{
    public int Offset { get; init; } = -1;

    public int Length { get; init; }

    public string? Function { get; init; }

    public string? ReturnField { get; init; }

    public string? ParameterField { get; init; }

    public TraceTreeCallPoint CallPoint { get; init; }

    public string? ProbeClass { get; init; }
}
