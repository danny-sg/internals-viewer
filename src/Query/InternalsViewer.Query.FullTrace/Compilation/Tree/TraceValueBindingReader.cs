using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Timeline;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

internal static class TraceValueBindingReader
{
    private const string InvokeSuffix = "::PvalInvokeSpecific";

    private const int ThisSlot = 0;

    public static Dictionary<ulong, ulong> Read(TraceStore store,
                                                ulong interfaceOffset,
                                                IEnumerable<(ulong Address, string ClassName, uint Thread, TracePosition Position)> constructions)
    {
        var invokes = store.Timeline
                           .GetSpans(n => n.Symbol.EndsWith(InvokeSuffix, StringComparison.Ordinal))
                           .Select(s => (s.ThreadId, s.Span, This: GetThis(store, s.Span)))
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

    private static ulong GetThis(TraceStore store, TraceSpan span)
        => store.Timeline.GetNode(span.ReplayNodeIndex) is { } node ? store.GetCall(node, span.CallIndex)?.GetSlot(ThisSlot) ?? 0 : 0;
}
