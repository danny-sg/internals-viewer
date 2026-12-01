namespace InternalsViewer.Query.FullTrace.Timeline.Spans;

public sealed record TraceThreadStack(uint ThreadId, IReadOnlyList<TraceSpan> Calls);
