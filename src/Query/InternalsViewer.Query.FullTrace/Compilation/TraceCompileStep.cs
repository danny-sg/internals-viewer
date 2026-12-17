using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Compilation;

public sealed class TraceCompileStep(string name, string? detail, CallTreeNode node, uint threadId, TraceSpan span)
{
    public string Name { get; } = name;

    public string? Detail { get; } = detail;

    public CallTreeNode Node { get; } = node;

    internal uint ThreadId { get; } = threadId;

    internal TraceSpan Span { get; } = span;

    public List<TraceCompileStep> Steps { get; } = [];

    internal List<TraceCompileObject> Objects { get; } = [];

    internal List<TraceExpressionTree> Trees { get; } = [];

    internal bool Contains(uint threadId, TracePosition position)
        => threadId == ThreadId && Span.From.Position <= position && position < Span.To.Position;
}
