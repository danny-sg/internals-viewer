using InternalsViewer.Query.Helpers;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal static class TraceCallLocalReader
{
    private const string MethodSeparator = "::";

    private const char DestructorPrefix = '~';

    public static List<TraceCompileLocal> Read(TraceStore store, MemoryHistoryStore history)
    {
        var locals = new List<TraceCompileLocal>();

        foreach (var rule in TraceCompileDefinition.Default.Locals)
        {
            var owners = GetOwnerSpans(store, rule.OwnerClass);

            foreach (var (thread, span) in GetMethodSpans(store, rule.ClassName).Where(s => !IsDestructor(store, s.Span, rule.ClassName)))
            {
                if (!owners.TryGetValue(thread, out var spans)
                    || FindOwner(spans, span) is not { } owner
                    || store.GetCall(span) is not { } call
                    || store.GetCall(owner) is not { } ownerCall
                    || call.GetSlot(0) is not (> 0 and var address)
                    || ownerCall.GetSlot(0) is not (> 0 and var holder)
                    || GetFrameEnd(history, address, span.From.Position) is not { } to)
                {
                    continue;
                }

                locals.Add(new TraceCompileLocal(holder, rule.Field, address, span.From.Position, to));
            }
        }

        return [.. locals.OrderBy(l => l.From)];
    }

    private static IEnumerable<(uint Thread, TraceSpan Span)> GetMethodSpans(TraceStore store, string className)
    {
        var prefix = className + MethodSeparator;

        return store.Timeline.GetSpans(n => n.Symbol.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static bool IsDestructor(TraceStore store, TraceSpan span, string className)
        => store.Timeline.GetNode(span.ReplayNodeIndex)?.Symbol is { } symbol
           && symbol.AsSpan(className.Length + MethodSeparator.Length).StartsWith(DestructorPrefix);

    private static Dictionary<uint, (TraceSpan[] Spans, int[] Parents)> GetOwnerSpans(TraceStore store, string className)
        => GetMethodSpans(store, className)
           .GroupBy(s => s.Thread)
           .ToDictionary(g => g.Key, g => GetNesting([.. g.Select(s => s.Span).OrderBy(s => s.From.Position)]));

    private static (TraceSpan[] Spans, int[] Parents) GetNesting(TraceSpan[] spans)
    {
        var parents = new int[spans.Length];

        var open = new Stack<int>();

        for (var index = 0; index < spans.Length; index++)
        {
            while (open.Count > 0 && spans[open.Peek()].To.Position < spans[index].To.Position)
            {
                open.Pop();
            }

            parents[index] = open.Count > 0 ? open.Peek() : -1;

            open.Push(index);
        }

        return (spans, parents);
    }

    private static TraceSpan? FindOwner((TraceSpan[] Spans, int[] Parents) owners, TraceSpan span)
    {
        var index = SortedSearch.FirstAfter(owners.Spans, span.From.Position, s => s.From.Position) - 1;

        while (index >= 0)
        {
            if (span.To.Position <= owners.Spans[index].To.Position)
            {
                return owners.Spans[index];
            }

            index = owners.Parents[index];
        }

        return null;
    }

    private static TracePosition? GetFrameEnd(MemoryHistoryStore history, ulong address, TracePosition position)
        => history.GetBlock(address, position) is >= 0 and var block
           && history.Blocks[block].IsStack
           && history.GetInstance(block, position) is >= 0 and var instance
            ? history.GetInstances(block)[instance].ToPosition
            : null;
}
