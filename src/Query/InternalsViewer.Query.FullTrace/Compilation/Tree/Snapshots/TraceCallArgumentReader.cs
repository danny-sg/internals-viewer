using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal static class TraceCallArgumentReader
{
    public const string ReturnParameter = "Return";

    private const string ThisType = "this";

    public static List<TraceCompileCall> Read(TraceStore store, Func<ulong, ArgumentLayout?> getLayout)
    {
        var calls = new List<TraceCompileCall>();

        var layouts = new Dictionary<ulong, ArgumentLayout?>();

        foreach (var rule in TraceCompileDefinition.Default.Calls)
        {
            foreach (var (_, span) in store.Timeline.GetSpans(rule.Function))
            {
                if (store.GetCall(span) is not { } call || call.GetSlot(0) is not (> 0 and var owner))
                {
                    continue;
                }

                var address = store.Timeline.GetNode(span.ReplayNodeIndex)?.Frame?.Address ?? 0;

                if (!layouts.TryGetValue(address, out var layout))
                {
                    layout = address == 0 ? null : getLayout(address);

                    layouts[address] = layout;
                }

                calls.Add(new TraceCompileCall(owner,
                                               rule.Field,
                                               rule.Function,
                                               store.Timeline.GetPoint(span.From.Position),
                                               store.Timeline.GetPoint(span.To.Position),
                                               GetArguments(layout, call),
                                               GetReturn(layout, call)));
            }
        }

        return [.. calls.OrderBy(c => c.From.Position)];
    }

    private static List<TraceCompileArgument> GetArguments(ArgumentLayout? layout, TraceArgumentCall call)
    {
        var arguments = new List<TraceCompileArgument>();

        if (layout is null)
        {
            return arguments;
        }

        var number = 0;

        foreach (var slot in layout.Slots)
        {
            if (slot.Type == ThisType || slot.Name == ArgumentLayout.ReturnBuffer)
            {
                continue;
            }

            number++;

            if (call.GetValue(slot) is { } value)
            {
                arguments.Add(new TraceCompileArgument($"{number}", slot.Type, value));
            }
        }

        return arguments;
    }

    private static TraceCompileArgument? GetReturn(ArgumentLayout? layout, TraceArgumentCall call)
        => call.Returned && layout is { ReturnType: { } type } && layout.IsDeclared(ArgumentLayout.ReturnRegisterName)
            ? new TraceCompileArgument(ReturnParameter, type, call.ReturnValue)
            : null;
}
