using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal static class TraceCallFillReader
{
    public static List<(ulong Source, ulong Target, TracePosition Position, string? Label)> Read(
        TraceStore store,
        MemoryHistoryStore history,
        Func<ulong, TracePosition, string?> getClass)
    {
        var fills = new HashSet<(ulong Source, ulong Target, TracePosition Position, string? Label)>();

        foreach (var rule in TraceCompileDefinition.Default.Fills)
        {
            foreach (var span in store.Timeline.GetSpans(n => rule.Function.Matches(n.Symbol)).Select(s => s.Span))
            {
                if (store.Timeline.GetNode(span.ReplayNodeIndex) is not { } node
                    || store.GetCall(node, span.CallIndex) is not { } call
                    || (call.Returned && TraceCompileDefinition.Default.IsNoFill(node.Symbol, call.ReturnValue)))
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

        foreach (var rule in TraceCompileDefinition.Default.InsideFills)
        {
            foreach (var (span, call, callerCall, _, _) in GetCallsInside(store, rule.Function, rule.Caller, true))
            {
                var source = GetSlot(callerCall, rule.CallerSlot, span.From.Position, history, getClass);

                var target = call.GetSlot(rule.TargetSlot);

                if (source != 0 && target != 0)
                {
                    fills.Add((source, target, span.To.Position, rule.Label));
                }
            }
        }

        return [.. fills.OrderBy(f => f.Position)];
    }

    public static List<(ulong Writer, ulong Target, TracePosition Position)> ReadWriters(
        TraceStore store,
        MemoryHistoryStore history,
        Func<ulong, TracePosition, string?> getClass)
    {
        var writes = new HashSet<(ulong Writer, ulong Target, TracePosition Position)>();

        foreach (var rule in TraceCompileDefinition.Default.FillWriters)
        {
            foreach (var (span, call, callerCall, _, _) in GetCallsInside(store, rule.Function, rule.Caller, false))
            {
                var writer = GetSlot(callerCall, rule.CallerSlot, span.From.Position, history, getClass);

                var target = call.GetSlot(rule.TargetSlot);

                if (writer != 0 && target != 0)
                {
                    writes.Add((writer, target, span.To.Position));
                }
            }
        }

        return [.. writes.OrderBy(w => w.Position)];
    }

    public static List<(uint Thread, TracePoint Point)> ReadWriteEnds(TraceStore store)
    {
        var ends = new HashSet<(uint Thread, TracePoint Point)>();

        foreach (var rule in TraceCompileDefinition.Default.FillWriters)
        {
            foreach (var inside in GetCallsInside(store, rule.Function, rule.Caller, false))
            {
                ends.Add((inside.Thread, inside.Caller.To));
            }
        }

        return [.. ends.OrderBy(e => e.Point.Position)];
    }

    private static ulong GetSlot(TraceArgumentCall call,
                                 TraceCompileDefinition.FillSlot slot,
                                 TracePosition position,
                                 MemoryHistoryStore history,
                                 Func<ulong, TracePosition, string?> getClass)
    {
        var value = call.GetSlot(slot.Slot);

        if (slot.Field is not { } name || value == 0)
        {
            return value;
        }

        return getClass(value, position) is { } className
               && history.Layout.GetFields(className).Find(f => f.Name == name) is { } field
               && new MemoryHistoryReader(history, position).TryRead(value + (ulong)field.Offset, out ulong pointer)
            ? pointer
            : 0;
    }

    private static IEnumerable<CallInside> GetCallsInside(TraceStore store, GlobPattern function, GlobPattern caller, bool isDirect)
    {
        var callers = store.Timeline.GetSpans(n => caller.Matches(n.Symbol))
                           .GroupBy(s => s.ThreadId)
                           .ToDictionary(g => g.Key, g => g.Select(s => s.Span).OrderBy(s => s.From.Position).ToList());

        var calls = store.Timeline.GetSpans(n => function.Matches(n.Symbol) && (!isDirect || caller.Matches(n.Parent?.Symbol)));

        foreach (var (thread, span) in calls)
        {
            if (callers.TryGetValue(thread, out var spans)
                && FindCaller(spans, span) is { } found
                && GetCall(store, span) is { } call
                && GetCall(store, found) is { } callerCall)
            {
                yield return new CallInside(span, call, callerCall, found, thread);
            }
        }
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

    private readonly record struct CallInside(TraceSpan Span,
                                              TraceArgumentCall Call,
                                              TraceArgumentCall CallerCall,
                                              TraceSpan Caller,
                                              uint Thread);
}
