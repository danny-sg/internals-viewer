using System.Collections.Concurrent;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal static class TraceCallArgumentReader
{
    public const string ReturnParameter = "Return";

    private const string ThisType = "this";

    public static TraceTreeCallMap Read(TraceStore store, Func<ulong, ArgumentLayout?> getLayout)
    {
        var methods = new Lazy<Dictionary<string, (string ClassName, ulong Address)>>(() => ReadMethods(store));

        var classes = new Lazy<Dictionary<string, List<string>>>(() => GetClassMethods(methods.Value));

        var layouts = new ConcurrentDictionary<string, ArgumentLayout?>();

        ArgumentLayout? GetLayout(string function)
            => layouts.GetOrAdd(function, f => methods.Value.TryGetValue(f, out var method) ? getLayout(method.Address) : null);

        return new TraceTreeCallMap(c => classes.Value.GetValueOrDefault(c) ?? [],
                                    f => GetParameters(GetLayout(f)),
                                    f => ReadCalls(store, f, GetLayout(f)),
                                    p => ReadStack(store, p),
                                    (from, to, isClass) => ReadNestedCalls(store, from, to, isClass),
                                    isClass => ReadClassCalls(store, isClass));
    }

    private static Dictionary<string, (string ClassName, ulong Address)> ReadMethods(TraceStore store)
    {
        var methods = new Dictionary<string, (string ClassName, ulong Address)>();

        for (var index = 0; index < store.Timeline.NodeCount; index++)
        {
            if (store.Timeline.GetNode(index) is { IsConstructor: false, Frame: { } frame } node
                && frame.Function is { ClassName: { Length: > 0 } className, MethodName: [var first, ..] }
                && (char.IsLetter(first) || first == '_'))
            {
                methods.TryAdd(node.Symbol, (className, frame.Address));
            }
        }

        return methods;
    }

    private static Dictionary<string, List<string>> GetClassMethods(Dictionary<string, (string ClassName, ulong Address)> methods)
        => methods.GroupBy(m => m.Value.ClassName)
                  .ToDictionary(g => g.Key, g => g.Select(m => m.Key).Order(StringComparer.Ordinal).ToList());

    private static List<TraceTreeCall> ReadCalls(TraceStore store, string function, ArgumentLayout? layout)
    {
        var calls = new List<TraceTreeCall>();

        foreach (var (_, span) in store.Timeline.GetSpans(function))
        {
            if (store.GetCall(span) is not { } call || call.GetSlot(0) is not (> 0 and var owner))
            {
                continue;
            }

            calls.Add(new TraceTreeCall(owner,
                                        function,
                                        store.Timeline.GetPoint(span.From.Position),
                                        store.Timeline.GetPoint(span.To.Position),
                                        GetArguments(layout, call),
                                        GetReturn(layout, call)));
        }

        return calls;
    }

    private static List<TraceTreeStackCall> ReadStack(TraceStore store, TracePosition at)
    {
        var calls = new List<TraceTreeStackCall>();

        foreach (var span in store.Timeline.GetStack(at).SelectMany(s => s.Calls))
        {
            if (GetStackCall(store, span) is { } call)
            {
                calls.Add(call);
            }
        }

        return calls;
    }

    private static List<List<TraceTreeStackCall>> ReadNestedCalls(TraceStore store,
                                                                  TracePosition from,
                                                                  TracePosition to,
                                                                  Func<string, bool> isClass)
    {
        var threads = new Dictionary<uint, List<TraceSpan>>();

        var methods = store.Timeline.GetSpans(n => n is { IsConstructor: false, Frame.Function.ClassName: { Length: > 0 } c } && isClass(c));

        foreach (var (thread, span) in methods)
        {
            if (span.From.Position <= to && from <= span.To.Position)
            {
                if (!threads.TryGetValue(thread, out var spans))
                {
                    spans = [];

                    threads[thread] = spans;
                }

                spans.Add(span);
            }
        }

        var nested = new List<List<TraceTreeStackCall>>();

        var singles = new HashSet<int>();

        var keys = new HashSet<string>();

        foreach (var spans in threads.Values)
        {
            spans.Sort(CompareNesting);

            var open = new List<OpenSpan>();

            foreach (var span in spans)
            {
                while (open.Count > 0 && open[^1].Span.To.Position <= span.From.Position)
                {
                    open.RemoveAt(open.Count - 1);
                }

                if (open.Count == 0)
                {
                    if (!singles.Contains(span.ReplayNodeIndex) && GetStackCall(store, span) is { } call)
                    {
                        singles.Add(span.ReplayNodeIndex);

                        nested.Add([call]);
                    }
                }
                else if (GetStackCall(store, span) is { } call)
                {
                    var chain = new List<TraceTreeStackCall>();

                    for (var index = 0; index < open.Count; index++)
                    {
                        if (!open[index].IsRead)
                        {
                            open[index] = new OpenSpan(open[index].Span, GetStackCall(store, open[index].Span), true);
                        }

                        if (open[index].Call is { } outer)
                        {
                            chain.Add(outer);
                        }
                    }

                    chain.Add(call);

                    if (keys.Add(string.Join(',', chain.Select(c => $"{c.Span.ReplayNodeIndex}:{c.Instance:X}"))))
                    {
                        nested.Add(chain);
                    }
                }

                open.Add(new OpenSpan(span, null, false));
            }
        }

        return nested;
    }

    private static List<TraceTreeStackCall> ReadClassCalls(TraceStore store, Func<string, bool> isClass)
    {
        var calls = new List<TraceTreeStackCall>();

        foreach (var (_, span) in store.Timeline.GetSpans(n => n is { IsConstructor: false, Frame.Function.ClassName: { Length: > 0 } c }
                                                               && isClass(c)))
        {
            if (GetStackCall(store, span) is { } call)
            {
                calls.Add(call);
            }
        }

        return calls;
    }

    private static int CompareNesting(TraceSpan first, TraceSpan second)
        => first.From.Position != second.From.Position
            ? first.From.Position.CompareTo(second.From.Position)
            : second.To.Position.CompareTo(first.To.Position);

    private static TraceTreeStackCall? GetStackCall(TraceStore store, TraceSpan span)
        => store.Timeline.GetNode(span.ReplayNodeIndex) is { Frame.Function: { ClassName: { Length: > 0 } className } function }
           && store.GetCall(span) is { } call
           && call.GetSlot(0) is > 0 and var instance
            ? new TraceTreeStackCall(instance, className, function.MethodName, span)
            : null;

    private static List<string> GetParameters(ArgumentLayout? layout)
    {
        if (layout is null)
        {
            return [];
        }

        List<string> parameters = [.. GetArgumentSlots(layout).Select(s => s.Parameter)];

        if (HasReturn(layout))
        {
            parameters.Add(ReturnParameter);
        }

        return parameters;
    }

    private static List<TraceTreeArgument> GetArguments(ArgumentLayout? layout, TraceArgumentCall call)
    {
        var arguments = new List<TraceTreeArgument>();

        if (layout is null)
        {
            return arguments;
        }

        foreach (var (parameter, slot) in GetArgumentSlots(layout))
        {
            if (call.GetValue(slot) is { } value)
            {
                arguments.Add(new TraceTreeArgument(parameter, slot.Type, value));
            }
        }

        return arguments;
    }

    private static IEnumerable<(string Parameter, ArgumentSlot Slot)> GetArgumentSlots(ArgumentLayout layout)
    {
        var number = 0;

        foreach (var slot in layout.Slots)
        {
            if (slot.Type == ThisType || slot.Name == ArgumentLayout.ReturnBuffer)
            {
                continue;
            }

            number++;

            yield return ($"{number}", slot);
        }
    }

    private static bool HasReturn(ArgumentLayout layout)
        => layout.ReturnType is not null && layout.IsDeclared(ArgumentLayout.ReturnRegisterName);

    private static TraceTreeArgument? GetReturn(ArgumentLayout? layout, TraceArgumentCall call)
        => call.Returned && layout is { ReturnType: { } type } && HasReturn(layout)
            ? new TraceTreeArgument(ReturnParameter, type, call.ReturnValue)
            : null;

    private readonly record struct OpenSpan(TraceSpan Span, TraceTreeStackCall? Call, bool IsRead);
}
