using InternalsViewer.Query.FullTrace.Calls.Tree;

namespace InternalsViewer.Query.FullTrace.Timeline.Spans;

public readonly record struct TraceSpanLocation(int ThreadIndex,
                                                TraceTimelineThread Thread,
                                                int Depth,
                                                TraceTimelineRow Row,
                                                int Index,
                                                CallTreeNode Node)
{
    internal int CallIndex => Row.GetCallIndex(Index);

    public TracePoint From => Row.GetFrom(Index);

    internal TracePoint To => Row.GetTo(Index);

    public TraceSpan Span => Row.GetSpan(Index);
}
