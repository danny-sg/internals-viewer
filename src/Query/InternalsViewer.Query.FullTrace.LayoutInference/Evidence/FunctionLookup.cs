namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class FunctionLookup(TraceResult result, InferenceDefinition definition)
{
    private Dictionary<int, string?> Functions { get; } = [];

    public string? Get(int replayNodeIndex)
    {
        if (Functions.TryGetValue(replayNodeIndex, out var cached))
        {
            return cached;
        }

        var node = result.Store.Timeline.GetNode(replayNodeIndex);

        while (node is not null && definition.IsSkippedWriter(node.Symbol))
        {
            node = node.Parent;
        }

        var function = node?.Symbol is { Length: > 0 } symbol ? symbol : null;

        Functions[replayNodeIndex] = function;

        return function;
    }
}
