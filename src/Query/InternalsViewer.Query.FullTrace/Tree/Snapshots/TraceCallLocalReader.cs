using System.Buffers.Binary;
using InternalsViewer.Query.Helpers;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal static class TraceCallLocalReader
{
    private const string MethodSeparator = "::";

    private const char DestructorPrefix = '~';

    public static List<TraceTreeLocal> Read(TraceStore store, MemoryHistoryStore history, Func<ulong, ArgumentLayout?> getLayout)
        => Read(store, history, TraceTreeDefinition.Default.Locals, getLayout);

    internal static List<TraceTreeLocal> Read(TraceStore store,
                                              MemoryHistoryStore history,
                                              List<TraceTreeDefinition.LocalRule> rules,
                                              Func<ulong, ArgumentLayout?> getLayout)
    {
        var locals = new List<TraceTreeLocal>();

        var layouts = new Dictionary<ulong, ArgumentLayout?>();

        foreach (var rule in rules)
        {
            var owners = GetOwnerSpans(store, rule.OwnerClass, rule.OwnerFunction);

            foreach (var (thread, span) in GetMethodSpans(store, rule.ClassName).Where(s => !IsDestructor(store, s.Span, rule.ClassName)))
            {
                if (store.GetCall(span)?.GetSlot(0) is > 0 and var address)
                {
                    AddLocal(locals, store, history, owners, rule.Field, thread, span, address, span.From.Position);
                }
            }

            foreach (var (thread, span) in store.Timeline.GetSpans(n => GetClassSlots(n, rule.ClassName, layouts, getLayout).Count > 0))
            {
                if (store.GetCall(span) is not { } call || store.Timeline.GetNode(span.ReplayNodeIndex) is not { } node)
                {
                    continue;
                }

                foreach (var (slot, isReference) in GetClassSlots(node, rule.ClassName, layouts, getLayout))
                {
                    if (call.GetValue(slot) is not { } value || value == 0)
                    {
                        continue;
                    }

                    if (!isReference)
                    {
                        AddLocal(locals, store, history, owners, rule.Field, thread, span, value, span.From.Position);
                    }
                    else if (ReadPointer(history, value, span.To.Position) is > 0 and var address)
                    {
                        AddLocal(locals, store, history, owners, rule.Field, thread, span, address, span.To.Position);
                    }
                }
            }
        }

        return [.. locals.OrderBy(l => l.From)];
    }

    private static void AddLocal(List<TraceTreeLocal> locals,
                                 TraceStore store,
                                 MemoryHistoryStore history,
                                 Dictionary<uint, (TraceSpan[] Spans, int[] Parents)> owners,
                                 string field,
                                 uint thread,
                                 TraceSpan span,
                                 ulong address,
                                 TracePosition from)
    {
        if (owners.TryGetValue(thread, out var spans)
            && FindOwner(spans, span) is { } owner
            && store.GetCall(owner)?.GetSlot(0) is > 0 and var holder
            && GetEnd(history, address, from, owner) is { } to)
        {
            locals.Add(new TraceTreeLocal(holder, field, address, from, to));
        }
    }

    private static List<(ArgumentSlot Slot, bool IsReference)> GetClassSlots(CallTreeNode node,
                                                                             string className,
                                                                             Dictionary<ulong, ArgumentLayout?> layouts,
                                                                             Func<ulong, ArgumentLayout?> getLayout)
    {
        if (node.Frame is not { Address: var function })
        {
            return [];
        }

        if (!layouts.TryGetValue(function, out var layout))
        {
            layout = getLayout(function);

            layouts[function] = layout;
        }

        var slots = new List<(ArgumentSlot Slot, bool IsReference)>();

        foreach (var slot in layout?.Slots.Where(TraceArgumentCall.IsCaptured) ?? [])
        {
            if (ArgumentValue.GetPointeeClass(slot.Type) == className)
            {
                slots.Add((slot, false));
            }
            else if (ArgumentValue.GetPointerReferenceClass(slot.Type) == className)
            {
                slots.Add((slot, true));
            }
        }

        return slots;
    }

    private static ulong ReadPointer(MemoryHistoryStore history, ulong address, TracePosition position)
    {
        Span<byte> value = stackalloc byte[sizeof(ulong)];

        return new MemoryHistoryReader(history, position).Read(address, value) == value.Length
            ? BinaryPrimitives.ReadUInt64LittleEndian(value)
            : 0;
    }

    private static IEnumerable<(uint Thread, TraceSpan Span)> GetMethodSpans(TraceStore store,
                                                                             string className,
                                                                             GlobPattern? function = null)
    {
        var prefix = className + MethodSeparator;

        return store.Timeline.GetSpans(n => n.Symbol.StartsWith(prefix, StringComparison.Ordinal)
                                            && (function is not { } pattern || pattern.Matches(n.Symbol)));
    }

    private static bool IsDestructor(TraceStore store, TraceSpan span, string className)
        => store.Timeline.GetNode(span.ReplayNodeIndex)?.Symbol is { } symbol
           && symbol.AsSpan(className.Length + MethodSeparator.Length).StartsWith(DestructorPrefix);

    private static Dictionary<uint, (TraceSpan[] Spans, int[] Parents)> GetOwnerSpans(TraceStore store,
                                                                                      string className,
                                                                                      GlobPattern? function)
        => GetMethodSpans(store, className, function)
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

    private static TracePosition? GetEnd(MemoryHistoryStore history, ulong address, TracePosition position, TraceSpan owner)
    {
        if (history.GetBlock(address, position) is not (>= 0 and var block))
        {
            return null;
        }

        if (!history.Blocks[block].IsStack)
        {
            return owner.To.Position;
        }

        return history.GetInstance(block, position) is >= 0 and var instance ? history.GetInstances(block)[instance].ToPosition : null;
    }
}
