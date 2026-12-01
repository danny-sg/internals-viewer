using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Timeline.Spans;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal static class TraceValueBindingReader
{
    public static Dictionary<ulong, ulong> Read(
        TraceStore store,
        EngineLayout layout,
        IEnumerable<(ulong Address, string ClassName, uint Thread, TracePosition Position)> constructions)
    {
        var binding = TraceCompileDefinition.Default.Binding;

        var interfaceOffset = GetInterfaceOffset(layout);

        var invokes = store.Timeline
                           .GetSpans(n => binding.Function.Matches(n.Symbol))
                           .Select(s => (s.ThreadId, s.Span, This: GetThis(store, s.Span, binding.ThisSlot)))
                           .Where(i => i.This > interfaceOffset)
                           .ToList();

        var references = new Dictionary<ulong, ulong>();

        foreach (var value in constructions.Where(c => TraceCompileTree.GetNodeType(c.ClassName) == TraceCompileNodeType.BoundValue))
        {
            var creator = invokes.Where(i => i.ThreadId == value.Thread
                                             && i.Span.From.Position <= value.Position
                                             && value.Position <= i.Span.To.Position)
                                 .OrderByDescending(i => i.Span.From.Position)
                                 .Select(i => i.This)
                                 .FirstOrDefault();

            if (creator != 0)
            {
                references[value.Address] = creator - interfaceOffset;
            }
        }

        return references;
    }

    public static Dictionary<ulong, (ulong Value, TracePosition Position)> ReadValues(TraceStore store, EngineLayout layout)
    {
        var binding = TraceCompileDefinition.Default.Binding;

        var interfaceOffset = GetInterfaceOffset(layout);

        var values = new Dictionary<ulong, (ulong Value, TracePosition Position)>();

        var spans = store.Timeline.GetSpans(n => binding.Function.Matches(n.Symbol)).Select(s => s.Span).OrderBy(s => s.From.Position);

        foreach (var span in spans)
        {
            if (store.GetCall(span) is { ReturnedValue: > 0 and var value } call && call.GetSlot(binding.ThisSlot) > interfaceOffset)
            {
                values.TryAdd(call.GetSlot(binding.ThisSlot) - interfaceOffset, (value, span.To.Position));
            }
        }

        return values;
    }

    private static ulong GetInterfaceOffset(EngineLayout layout)
    {
        var binding = TraceCompileDefinition.Default.Binding;

        return (ulong)layout.GetFields(binding.ThisClass).Find(f => f.Name == binding.ThisField)!.Offset;
    }

    private static ulong GetThis(TraceStore store, TraceSpan span, int slot)
        => store.Timeline.GetNode(span.ReplayNodeIndex) is { } node ? store.GetCall(node, span.CallIndex)?.GetSlot(slot) ?? 0 : 0;
}
