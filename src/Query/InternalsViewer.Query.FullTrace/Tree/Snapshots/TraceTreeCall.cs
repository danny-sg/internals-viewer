namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeCall(ulong Owner,
                                   string Function,
                                   TracePoint From,
                                   TracePoint To,
                                   List<TraceTreeArgument> Arguments,
                                   TraceTreeArgument? Return)
{
    public int ReplayNodeIndex { get; init; } = -1;
}
