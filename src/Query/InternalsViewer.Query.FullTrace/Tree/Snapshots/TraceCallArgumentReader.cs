using System.Collections.Concurrent;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal static class TraceCallArgumentReader
{
    public const string ReturnParameter = "Return";

    private const string ThisType = "this";

    public static TraceTreeCallMap Read(TraceStore store, Func<ulong, ArgumentLayout?> getLayout, Func<string, bool> isCallerCall)
    {
        var callers = new Lazy<CallerCallMap>(() => ReadCallerCalls(store, isCallerCall));

        var methods = new Lazy<Dictionary<string, (string ClassName, ulong Address)>>(() => ReadMethods(store, callers.Value));

        var classes = new Lazy<Dictionary<string, List<string>>>(() => GetClassMethods(methods.Value, callers.Value));

        var layouts = new ConcurrentDictionary<string, ArgumentLayout?>();

        ArgumentLayout? GetLayout(string function)
            => layouts.GetOrAdd(function, f => methods.Value.TryGetValue(f, out var method) ? getLayout(method.Address) : null);

        return new TraceTreeCallMap(c => classes.Value.GetValueOrDefault(c) ?? [],
                                    f => GetParameters(GetLayout(f)),
                                    f => ReadCalls(store, callers.Value, f, GetLayout(f)),
                                    p => ReadStack(store, callers.Value, p),
                                    (from, to, isClass) => ReadNestedCalls(store, callers.Value, from, to, isClass),
                                    isClass => ReadClassCalls(store, callers.Value, isClass));
    }

    private static CallerCallMap ReadCallerCalls(TraceStore store, Func<string, bool> isCallerCall)
    {
        var nodes = new bool[store.Timeline.NodeCount];

        for (var index = 0; index < nodes.Length; index++)
        {
            nodes[index] = store.Timeline.GetNode(index) is { } node && isCallerCall(node.Symbol);
        }

        var calls = new Dictionary<(int Node, TracePosition From), CallerCall>();

        var spans = store.Timeline.GetCallerSpans(n => isCallerCall(n.Symbol),
                                                  n => n is { Frame.Function.ClassName.Length: > 0 } && !isCallerCall(n.Symbol));

        foreach (var (thread, span, caller) in spans)
        {
            if (store.Timeline.GetNode(caller.ReplayNodeIndex) is { IsConstructor: false, Frame.Function.ClassName: { } className }
                && store.GetCall(caller) is { } call
                && call.GetSlot(0) is > 0 and var instance
                && store.Timeline.GetNode(span.ReplayNodeIndex) is { Frame.Function: { } function } node)
            {
                calls.TryAdd((span.ReplayNodeIndex, span.From.Position),
                             new CallerCall(thread,
                                            node.Symbol,
                                            new TraceTreeStackCall(instance, className, function.MethodName, span)
                                            {
                                                Function = node.Symbol
                                            }));
            }
        }

        return new CallerCallMap(nodes, calls);
    }

    private static Dictionary<string, (string ClassName, ulong Address)> ReadMethods(TraceStore store, CallerCallMap callers)
    {
        var methods = new Dictionary<string, (string ClassName, ulong Address)>();

        for (var index = 0; index < store.Timeline.NodeCount; index++)
        {
            if (store.Timeline.GetNode(index) is { IsConstructor: false, Frame: { } frame } node
                && frame.Function is { MethodName: [var first, ..] } function
                && (char.IsLetter(first) || first == '_'))
            {
                if (callers.IsCaller(index))
                {
                    methods.TryAdd(node.Symbol, (string.Empty, frame.Address));
                }
                else if (function.ClassName is { Length: > 0 } className)
                {
                    methods.TryAdd(node.Symbol, (className, frame.Address));
                }
            }
        }

        return methods;
    }

    private static Dictionary<string, List<string>> GetClassMethods(Dictionary<string, (string ClassName, ulong Address)> methods,
                                                                    CallerCallMap callers)
        => methods.Where(m => m.Value.ClassName.Length > 0)
                  .Select(m => (m.Value.ClassName, Function: m.Key))
                  .Concat(callers.Calls.Values.Select(c => (c.Call.ClassName, c.Function)))
                  .Distinct()
                  .GroupBy(m => m.ClassName)
                  .ToDictionary(g => g.Key, g => g.Select(m => m.Function).Order(StringComparer.Ordinal).ToList());

    private static List<TraceTreeCall> ReadCalls(TraceStore store, CallerCallMap callers, string function, ArgumentLayout? layout)
    {
        var calls = new List<TraceTreeCall>();

        foreach (var (_, span) in store.Timeline.GetSpans(function))
        {
            if (store.GetCall(span) is not { } call || GetOwner(callers, span, call) is not (> 0 and var owner))
            {
                continue;
            }

            calls.Add(new TraceTreeCall(owner,
                                        function,
                                        store.Timeline.GetPoint(span.From.Position),
                                        store.Timeline.GetPoint(span.To.Position),
                                        GetArguments(layout, call),
                                        GetReturn(layout, call))
            {
                ReplayNodeIndex = span.ReplayNodeIndex
            });
        }

        return calls;
    }

    private static List<TraceTreeStackCall> ReadStack(TraceStore store, CallerCallMap callers, TracePosition at)
    {
        var calls = new List<TraceTreeStackCall>();

        foreach (var span in store.Timeline.GetStack(at, isReturnIncluded: true).SelectMany(s => s.Calls))
        {
            if (GetStackCall(store, callers, span) is { } call)
            {
                calls.Add(call);
            }
        }

        return calls;
    }

    private static List<List<TraceTreeStackCall>> ReadNestedCalls(TraceStore store,
                                                                  CallerCallMap callers,
                                                                  TracePosition from,
                                                                  TracePosition to,
                                                                  Func<string, bool> isClass)
    {
        var threads = new Dictionary<uint, List<TraceSpan>>();

        var methods = GetClassSpans(store, callers, isClass)
            .Concat(callers.Calls.Values.Where(c => isClass(c.Call.ClassName)).Select(c => (c.ThreadId, c.Call.Span)));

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
                    if (!singles.Contains(span.ReplayNodeIndex) && GetStackCall(store, callers, span) is { } call)
                    {
                        singles.Add(span.ReplayNodeIndex);

                        nested.Add([call]);
                    }
                }
                else if (GetStackCall(store, callers, span) is { } call)
                {
                    var chain = new List<TraceTreeStackCall>();

                    for (var index = 0; index < open.Count; index++)
                    {
                        if (!open[index].IsRead)
                        {
                            open[index] = new OpenSpan(open[index].Span, GetStackCall(store, callers, open[index].Span), true);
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

    private static List<TraceTreeStackCall> ReadClassCalls(TraceStore store, CallerCallMap callers, Func<string, bool> isClass)
    {
        var calls = new List<TraceTreeStackCall>();

        foreach (var (_, span) in GetClassSpans(store, callers, isClass))
        {
            if (GetStackCall(store, callers, span) is { } call)
            {
                calls.Add(call);
            }
        }

        calls.AddRange(callers.Calls.Values.Where(c => isClass(c.Call.ClassName)).Select(c => c.Call));

        return calls;
    }

    private static IEnumerable<(uint ThreadId, TraceSpan Span)> GetClassSpans(TraceStore store,
                                                                             CallerCallMap callers,
                                                                             Func<string, bool> isClass)
        => store.Timeline.GetSpans(n => n is { IsConstructor: false, Frame.Function.ClassName: { Length: > 0 } c } && isClass(c))
                         .Where(s => !callers.IsCaller(s.Span.ReplayNodeIndex));

    private static int CompareNesting(TraceSpan first, TraceSpan second)
        => first.From.Position != second.From.Position
            ? first.From.Position.CompareTo(second.From.Position)
            : second.To.Position.CompareTo(first.To.Position);

    private static TraceTreeStackCall? GetStackCall(TraceStore store, CallerCallMap callers, TraceSpan span)
    {
        if (callers.IsCaller(span.ReplayNodeIndex))
        {
            return callers.Calls.TryGetValue((span.ReplayNodeIndex, span.From.Position), out var caller) ? caller.Call : null;
        }

        return store.Timeline.GetNode(span.ReplayNodeIndex) is { Frame.Function: { ClassName: { Length: > 0 } className } function } node
               && store.GetCall(span) is { } call
               && call.GetSlot(0) is > 0 and var instance
            ? new TraceTreeStackCall(instance, className, function.MethodName, span) { Function = node.Symbol }
            : null;
    }

    private static ulong GetOwner(CallerCallMap callers, TraceSpan span, TraceArgumentCall call)
    {
        if (callers.IsCaller(span.ReplayNodeIndex))
        {
            return callers.Calls.TryGetValue((span.ReplayNodeIndex, span.From.Position), out var caller) ? caller.Call.Instance : 0;
        }

        return call.GetSlot(0);
    }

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

    private sealed record CallerCall(uint ThreadId, string Function, TraceTreeStackCall Call);

    private sealed record CallerCallMap(bool[] Nodes, Dictionary<(int Node, TracePosition From), CallerCall> Calls)
    {
        public bool IsCaller(int node) => node >= 0 && node < Nodes.Length && Nodes[node];
    }
}
