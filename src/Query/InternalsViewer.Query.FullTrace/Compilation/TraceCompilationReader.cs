using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Compilation.Enums;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages;

namespace InternalsViewer.Query.FullTrace.Compilation;

public static class TraceCompilationReader
{
    private const string MemberSeparator = "::";

    private static TraceCompilationDefinition Definition => TraceCompilationDefinition.Default;

    public static TraceCompilation Read(TraceStore trace, MemoryHistoryStore store, AddressMap map)
    {
        var text = FindText(store, trace.Calls);

        var steps = Nest(ReadSteps(trace));

        Place(steps, map.GetEntries()
                        .Where(e => e is { Operation: AddressMapOperation.Constructed, ClassName: not null })
                        .Select(e => (Entry: e, Block: store.GetBlock(e.Address, e.FromPosition)))
                        .Where(o => o.Block >= 0 && !store.Blocks[o.Block].IsStack)
                        .Select(o => (o.Entry.Thread,
                                      o.Entry.FromPosition,
                                      new TraceCompileObject(o.Entry.ClassName!, o.Entry.Address, o.Block, o.Entry.FromPosition))));

        PlaceTrees(steps, ReadTrees(trace, store, map));

        return new TraceCompilation(text, ReadTokens(trace, text?.Text), steps);
    }

    internal static (string Name, string? Detail)? GetStepName(string symbol)
    {
        if (Definition.GrammarPrefix.Length > 0 && symbol.StartsWith(Definition.GrammarPrefix, StringComparison.Ordinal))
        {
            var parts = symbol[Definition.GrammarPrefix.Length..].Split(Definition.GrammarSeparator);

            return (GetTitle(parts[0]), parts.Length > 1 ? GetTitle(parts[1]) : null);
        }

        var separator = symbol.LastIndexOf(MemberSeparator, StringComparison.Ordinal);

        if (separator <= 0)
        {
            return null;
        }

        var className = symbol[..separator];

        var method = symbol[(separator + MemberSeparator.Length)..];

        return Definition.BindMethods.Contains(method) && !Definition.BindWrappers.Contains(className) ? (className, method) : null;
    }

    internal static List<TraceCompileStep> Nest(IEnumerable<TraceCompileStep> steps)
    {
        var roots = new List<TraceCompileStep>();

        var open = new Stack<TraceCompileStep>();

        foreach (var step in steps.OrderBy(s => s.ThreadId)
                                  .ThenBy(s => s.Span.From.Position)
                                  .ThenByDescending(s => s.Span.To.Position))
        {
            while (open.TryPeek(out var outer) && !outer.Contains(step.ThreadId, step.Span.From.Position))
            {
                open.Pop();
            }

            (open.TryPeek(out var parent) ? parent.Steps : roots).Add(step);

            open.Push(step);
        }

        return roots;
    }

    internal static void Place(List<TraceCompileStep> roots,
                               IEnumerable<(uint Thread, TracePosition Position, TraceCompileObject Item)> objects)
    {
        var placed = new Dictionary<TraceCompileStep, HashSet<ulong>>();

        foreach (var (thread, position, item) in objects.OrderBy(o => o.Position))
        {
            if (Find(roots, thread, position) is not { } step)
            {
                continue;
            }

            if (!placed.TryGetValue(step, out var addresses))
            {
                addresses = [];

                placed[step] = addresses;
            }

            if (addresses.Add(item.Address))
            {
                step.Objects.Add(item);
            }
        }
    }

    internal static void PlaceTrees(List<TraceCompileStep> roots,
                                    IEnumerable<(uint Thread, TracePosition Position, TraceExpressionTree Tree)> trees)
    {
        foreach (var (thread, position, tree) in trees)
        {
            Find(roots, thread, position)?.Trees.Add(tree);
        }
    }

    private static IEnumerable<(uint Thread, TracePosition Position, TraceExpressionTree Tree)> ReadTrees(TraceStore trace,
                                                                                                         MemoryHistoryStore store,
                                                                                                         AddressMap map)
    {
        foreach (var (name, symbol, slot, isEnd) in Definition.Trees)
        {
            foreach (var (threadId, span) in GetOutermostCalls(trace.Timeline, symbol))
            {
                if (trace.GetCall(span) is not { } call)
                {
                    continue;
                }

                var position = isEnd ? span.To.Position : span.From.Position;

                var root = TraceExpressionReader.Read(new MemoryHistoryReader(store, position),
                                                      a => GetClassName(map, a, position),
                                                      call.GetSlot(slot));

                if (root is not null)
                {
                    yield return (threadId, span.From.Position, new TraceExpressionTree(name, position, root));
                }
            }
        }
    }

    private static IEnumerable<(uint ThreadId, TraceSpan Span)> GetOutermostCalls(TraceTimeline timeline, string symbol)
    {
        (uint ThreadId, TraceSpan Span)? outer = null;

        foreach (var call in timeline.GetSpans(symbol).OrderBy(c => c.ThreadId).ThenBy(c => c.Span.From.Position))
        {
            if (outer is { } last && last.ThreadId == call.ThreadId && call.Span.From.Position < last.Span.To.Position)
            {
                continue;
            }

            outer = call;

            yield return call;
        }
    }

    private static string? GetClassName(AddressMap map, ulong address, TracePosition position)
        => map.GetEntry(address, position) is { } entry ? entry.VtableClassName ?? entry.ClassName : null;

    private static TraceCompileStep? Find(List<TraceCompileStep> steps, uint thread, TracePosition position)
        => steps.Find(s => s.Contains(thread, position)) is { } found ? Find(found.Steps, thread, position) ?? found : null;

    private static IEnumerable<TraceCompileStep> ReadSteps(TraceStore trace)
    {
        foreach (var stage in TraceStage.Build(trace.Timeline, trace))
        {
            yield return new TraceCompileStep(stage.Name, null, stage.Node, stage.ThreadId, stage.Span);
        }

        foreach (var (threadId, span) in trace.Timeline.GetSpans(n => GetStepName(n.Symbol) is not null))
        {
            if (trace.Nodes.GetNode(span.ReplayNodeIndex) is { } node && GetStepName(node.Symbol) is { } step)
            {
                yield return new TraceCompileStep(step.Name, step.Detail, node, threadId, span);
            }
        }
    }

    private static TraceCompileText? FindText(MemoryHistoryStore store, TraceCallStore calls)
    {
        TraceCompileText? found = null;

        for (var block = 0; block < store.Blocks.Count; block++)
        {
            var item = store.Blocks[block];

            if (item.IsStack || item.WriteCount == 0 || !IsAllocatedIn(calls, item.ReplayNodeIndex))
            {
                continue;
            }

            if (MemoryHistoryTextReader.GetText(store, block) is { } text && text.Length > (found?.Text.Length ?? 0))
            {
                found = new TraceCompileText(block, item.Address, item.Size, text, store.GetWrites(block)[^1].Position);
            }
        }

        return found;
    }

    private static bool IsAllocatedIn(TraceCallStore calls, int replayNodeIndex)
        => calls.GetNode(replayNodeIndex)?.GetAncestors().Take(Definition.TextDepth).Any(n => n.Symbol == Definition.TextFunction) == true;

    private static List<TraceToken> ReadTokens(TraceStore trace, string? text)
    {
        var tokenTypes = trace.Timeline.GetSpans(Definition.TokenTypeFunction).ToList();

        var offsets = trace.Timeline.GetSpans(Definition.TokenOffsetFunction).ToList();

        var calls = trace.Timeline.GetSpans(Definition.TokenFunction).OrderBy(c => c.Span.From.Position).ToList();

        var starts = calls.Select(c => FindInside(trace, offsets, c) is { } call
                                          ? ((int)call.GetSlot(Definition.TokenOffsetSlot) - Definition.TokenOffsetLead) / sizeof(char)
                                          : -1)
                          .ToList();

        var tokens = new List<TraceToken>();

        for (var index = 0; index < calls.Count; index++)
        {
            var (threadId, span) = calls[index];

            if (trace.Nodes.GetNode(span.ReplayNodeIndex) is not { } node)
            {
                continue;
            }

            var start = starts[index];

            var end = index + 1 < starts.Count ? starts[index + 1] : text?.Length ?? start;

            var tokenType = FindInside(trace, tokenTypes, calls[index]) is { } tokenTypeCall
                ? (TraceTokenType)tokenTypeCall.ReturnedValue
                : default;

            tokens.Add(new TraceToken(GetText(text, start, end),
                                      start,
                                      tokenType,
                                      (int)(trace.GetCall(node, span.CallIndex)?.ReturnedValue ?? 0),
                                      node,
                                      span.CallIndex,
                                      span.From.Position));
        }

        return tokens;
    }

    private static TraceArgumentCall? FindInside(TraceStore trace,
                                                 List<(uint ThreadId, TraceSpan Span)> calls,
                                                 (uint ThreadId, TraceSpan Span) outer)
    {
        foreach (var (threadId, span) in calls)
        {
            if (threadId == outer.ThreadId
                && outer.Span.From.Position <= span.From.Position
                && span.To.Position <= outer.Span.To.Position)
            {
                return trace.GetCall(span);
            }
        }

        return null;
    }

    private static string GetText(string? text, int start, int end)
        => text is null || start < 0 || start >= text.Length || end <= start
            ? string.Empty
            : text[start..Math.Min(end, text.Length)].Trim();

    private static string GetTitle(string words)
        => string.Join(' ', words.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(GetWord));

    private static string GetWord(string word)
    {
        var digits = word.Length;

        while (digits > 0 && char.IsAsciiDigit(word[digits - 1]))
        {
            digits--;
        }

        var letters = digits > 0 ? char.ToUpperInvariant(word[0]) + word[1..digits] : string.Empty;

        return digits < word.Length && letters.Length > 0 ? $"{letters} {word[digits..]}" : letters + word[digits..];
    }
}
