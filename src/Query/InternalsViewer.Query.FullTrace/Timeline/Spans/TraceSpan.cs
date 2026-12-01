using InternalsViewer.Query.FullTrace.Timeline.Spans.Enums;

namespace InternalsViewer.Query.FullTrace.Timeline.Spans;

public readonly record struct TraceSpan(TracePoint From, TracePoint To, int ReplayNodeIndex, int CallIndex, TraceSpanFlags Flags)
{
    public ulong Instructions => To.Instructions - From.Instructions;
}
