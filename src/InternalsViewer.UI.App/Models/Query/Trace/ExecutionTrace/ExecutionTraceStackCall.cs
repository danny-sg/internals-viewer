using InternalsViewer.Query.FullTrace.Timeline.Spans;
using Windows.UI;

namespace InternalsViewer.UI.App.Models.Query.Trace.ExecutionTrace;

public sealed class ExecutionTraceStackCall(TraceSpan span, string name, Color colour, bool hasSeparator)
{
    public TraceSpan Span { get; } = span;

    public string Name { get; } = name;

    public Color Colour { get; } = colour;

    public bool HasSeparator { get; } = hasSeparator;
}
