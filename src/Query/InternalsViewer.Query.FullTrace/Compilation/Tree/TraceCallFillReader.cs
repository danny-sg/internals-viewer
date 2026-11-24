namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

internal static class TraceCallFillReader
{
    public static List<(ulong Source, ulong Target, TracePosition Position)> Read(TraceStore store)
    {
        var fills = new HashSet<(ulong Source, ulong Target, TracePosition Position)>();

        foreach (var rule in TraceCompileDefinition.Default.Fills)
        {
            foreach (var span in store.Timeline.GetSpans(n => rule.Function.Matches(n.Symbol)).Select(s => s.Span))
            {
                if (store.Timeline.GetNode(span.ReplayNodeIndex) is not { } node || store.GetCall(node, span.CallIndex) is not { } call)
                {
                    continue;
                }

                var source = call.GetSlot(rule.ObjectSlot);

                var target = call.GetSlot(rule.TargetSlot);

                if (source == 0 || target == 0)
                {
                    continue;
                }

                fills.Add((source, target, span.To.Position));
            }
        }

        return [.. fills.OrderBy(f => f.Position)];
    }
}
