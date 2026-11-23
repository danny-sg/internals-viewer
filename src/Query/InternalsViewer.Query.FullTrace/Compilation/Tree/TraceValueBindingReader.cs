using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Timeline;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

internal static class TraceValueBindingReader
{
    public static Dictionary<ulong, ulong> Read(
        TraceStore store,
        EngineLayout layout,
        IEnumerable<(ulong Address, string ClassName, uint Thread, TracePosition Position)> constructions)
    {
        var binding = TraceCompileDefinition.Default.Binding;

        var interfaceOffset = (ulong)layout.GetFields(binding.ThisClass).Find(f => f.Name == binding.ThisField)!.Offset;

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

    private static ulong GetThis(TraceStore store, TraceSpan span, int slot)
        => store.Timeline.GetNode(span.ReplayNodeIndex) is { } node ? store.GetCall(node, span.CallIndex)?.GetSlot(slot) ?? 0 : 0;
}
