using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeFrameWatch(string Field, List<ulong> Owners)
{
    public int Offset { get; init; } = -1;

    public int Length { get; init; }

    public string? Function { get; init; }

    internal string? ReturnField { get; init; }

    internal string? ParameterField { get; init; }

    internal TraceTreeCallPoint CallPoint { get; init; }

    public string? ProbeClass { get; init; }

    public string? CallReturnClass { get; init; }
}
