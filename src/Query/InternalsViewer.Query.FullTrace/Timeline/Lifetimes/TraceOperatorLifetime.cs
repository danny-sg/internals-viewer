using InternalsViewer.Query.Events.Operators;
using InternalsViewer.Query.FullTrace.Timeline.Enums;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Usage;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Timeline.Lifetimes;

/// <summary>
/// Lifetime for an operator
/// </summary>
/// <remarks>
/// Includes when it was constructed, started running, ended running, and destroyed.
///
/// - Construction/destruction is based on allocation or defaults to calls
/// - Start/end are based on first call/last call
/// </remarks>
public sealed record TraceOperatorLifetime(uint Thread,
                                           ExecutionOperatorEvent Operator,
                                           int ReplayNodeIndex,
                                           IReadOnlyList<TraceSpan> Calls,
                                           MemoryUsageCurve InUse,
                                           TraceScale Scale)
{
    internal TracePoint Constructed { get; init; } = Calls[0].From;

    internal TracePoint Destroyed { get; init; } = Calls[^1].To;

    public IReadOnlyList<ulong> Instances { get; init; } = [];

    public TracePoint Start => Calls[0].From;

    public TracePoint End => Calls[^1].To;

    public double GetStart(TraceTimelineAxis axis) => Scale.GetValue(Start, axis);

    public double GetEnd(TraceTimelineAxis axis) => Scale.GetValue(End, axis);

    public double GetConstructed(TraceTimelineAxis axis) => Scale.GetValue(Constructed, axis);

    public double GetDestroyed(TraceTimelineAxis axis) => Scale.GetValue(Destroyed, axis);
}
