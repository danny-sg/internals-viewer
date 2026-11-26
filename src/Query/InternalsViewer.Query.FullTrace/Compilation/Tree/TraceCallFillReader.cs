using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Timeline;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

internal static class TraceCallFillReader
{
    public static List<(ulong Source, ulong Target, TracePosition Position, string? Label)> Read(TraceStore store)
    {
        var fills = new HashSet<(ulong Source, ulong Target, TracePosition Position, string? Label)>();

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

                fills.Add((source, target, span.To.Position, rule.Label));
            }
        }

        return [.. fills.OrderBy(f => f.Position)];
    }

    public static List<(ulong Writer, ulong Target, TracePosition Position)> ReadWriters(TraceStore store)
    {
        var writes = new HashSet<(ulong Writer, ulong Target, TracePosition Position)>();

        foreach (var rule in TraceCompileDefinition.Default.FillWriters)
        {
            var callers = store.Timeline.GetSpans(n => rule.Caller.Matches(n.Symbol))
                               .GroupBy(s => s.ThreadId)
                               .ToDictionary(g => g.Key, g => g.Select(s => s.Span).OrderBy(s => s.From.Position).ToList());

            foreach (var (thread, span) in store.Timeline.GetSpans(n => rule.Function.Matches(n.Symbol)))
            {
                if (!callers.TryGetValue(thread, out var spans)
                    || FindCaller(spans, span) is not { } caller
                    || GetCall(store, span) is not { } call
                    || GetCall(store, caller) is not { } callerCall)
                {
                    continue;
                }

                var writer = callerCall.GetSlot(rule.CallerSlot);

                var target = call.GetSlot(rule.TargetSlot);

                if (writer != 0 && target != 0)
                {
                    writes.Add((writer, target, span.To.Position));
                }
            }
        }

        return [.. writes.OrderBy(w => w.Position)];
    }

    private static TraceSpan? FindCaller(List<TraceSpan> callers, TraceSpan span)
    {
        var (low, high) = (0, callers.Count);

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (callers[middle].From.Position <= span.From.Position)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low > 0 && span.To.Position <= callers[low - 1].To.Position ? callers[low - 1] : null;
    }

    private static TraceArgumentCall? GetCall(TraceStore store, TraceSpan span)
        => store.Timeline.GetNode(span.ReplayNodeIndex) is { } node ? store.GetCall(node, span.CallIndex) : null;
}
