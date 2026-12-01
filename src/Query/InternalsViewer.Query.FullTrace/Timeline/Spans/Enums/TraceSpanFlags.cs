namespace InternalsViewer.Query.FullTrace.Timeline.Spans.Enums;

[Flags]
public enum TraceSpanFlags : byte
{
    None = 0,
    Returned = 1,
    StartUnknown = 2
}
