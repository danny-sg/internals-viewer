using InternalsViewer.Query.Events.Operators;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Timeline.Ticks;

internal readonly record struct TraceTickSource(TraceTimelineThread Thread, int SpanIndex, byte Value, TracePoint From, TracePoint To)
{
    public ExecutionOperatorEvent? Operator { get; init; }

    internal ExecutionOperatorEvent? Caller { get; init; }

    internal static TraceTickSource Create(TraceSpanLocation location, byte value)
        => new(location.Thread, location.Row.GetStoreIndex(location.Index), value, location.From, location.To);

    internal static TraceTickSource Create(TraceSpanLocation location, byte value, TracePoint point)
        => new(location.Thread, location.Row.GetStoreIndex(location.Index), value, point, point);
}
