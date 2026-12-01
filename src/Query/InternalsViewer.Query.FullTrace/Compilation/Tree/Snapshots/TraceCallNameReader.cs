using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Timeline;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal static class TraceCallNameReader
{
    public static Dictionary<ulong, string> Read(TraceStore store, MemoryHistoryStore history, Func<ulong, TracePosition, string?> getClass)
    {
        var names = new Dictionary<ulong, string>();

        foreach (var rule in TraceCompileDefinition.Default.Names)
        {
            foreach (var (_, span) in store.Timeline.GetSpans(n => rule.Function.Matches(n.Symbol)).Select(s => (s.ThreadId, s.Span)))
            {
                if (store.Timeline.GetNode(span.ReplayNodeIndex) is not { } node || store.GetCall(node, span.CallIndex) is not { } call)
                {
                    continue;
                }

                var target = call.GetSlot(rule.ObjectSlot);

                var nameObject = call.GetSlot(rule.NameSlot);

                if (target == 0 || nameObject == 0 || names.ContainsKey(target))
                {
                    continue;
                }

                var position = span.To.Position;

                var memory = new MemoryHistoryReader(history, position);

                var field = getClass(nameObject, position) is { } className
                    ? history.Layout.GetFields(className).Find(f => f.IsText)
                    : null;

                if (field is not null
                    && memory.TryRead(nameObject + (ulong)field.Offset, out ulong text)
                    && WideTextReader.Read(memory, text) is { } name)
                {
                    names[target] = name;
                }
            }
        }

        return names;
    }
}
