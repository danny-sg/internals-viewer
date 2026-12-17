using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeStackCall(ulong Instance, string ClassName, string MethodName, TraceSpan Span)
{
    public string Function { get; init; } = string.Empty;
}
