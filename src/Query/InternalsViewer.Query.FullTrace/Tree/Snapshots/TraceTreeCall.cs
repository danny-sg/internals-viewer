namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeCall(ulong Owner,
                                   string Function,
                                   TracePoint From,
                                   TracePoint To,
                                   List<TraceTreeArgument> Arguments,
                                   TraceTreeArgument? Return)
{
    internal int ReplayNodeIndex { get; init; } = -1;

    internal TraceTreeArgument? GetArgument(string parameter)
        => parameter == TraceCallArgumentReader.ReturnParameter
            ? Return
            : Arguments.FindIndex(a => a.Parameter == parameter) is >= 0 and var index
                ? Arguments[index]
                : null;
}
