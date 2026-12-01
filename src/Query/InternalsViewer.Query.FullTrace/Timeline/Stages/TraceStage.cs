using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;

namespace InternalsViewer.Query.FullTrace.Timeline.Stages;

public sealed record TraceStage(string Name, CallTreeNode Node, uint ThreadId, TraceSpan Span, int Depth)
{
    public string Type { get; init; } = string.Empty;

    public TraceStageRole Role { get; init; }

    public bool IsSection { get; init; }

    public bool IsUnit => Role != TraceStageRole.None;

    public static string CompilationType => TraceCompileDefinition.Default.StageType;

    public static IReadOnlyList<TraceStage> Build(TraceTimeline timeline, TraceStore store, string? type = null)
        => Build(timeline, store, TraceStageDefinition.GetGroup(type ?? CompilationType));

    internal static IReadOnlyList<TraceStage> Build(TraceTimeline timeline,
                                                    TraceStore store,
                                                    IReadOnlyDictionary<string, TraceStageDefinition> definitions)
    {
        var calls = timeline.GetSpans(n => definitions.ContainsKey(n.Symbol))
                            .OrderBy(c => c.ThreadId)
                            .ThenBy(c => c.Span.From.Position)
                            .ThenByDescending(c => c.Span.To.Position);

        var stages = new List<TraceStage>();

        var open = new Stack<TraceStage>();

        foreach (var (threadId, span) in calls)
        {
            if (timeline.GetNode(span.ReplayNodeIndex) is not { } node)
            {
                continue;
            }

            while (open.TryPeek(out var outer) && (outer.ThreadId != threadId || outer.Span.To.Position <= span.From.Position))
            {
                open.Pop();
            }

            var definition = definitions[node.Symbol];

            var stage = new TraceStage(GetName(store, definition, node, span), node, threadId, span, open.Count)
            {
                Type = definition.Type,
                Role = definition.Role
            };

            stages.Add(stage);

            open.Push(stage);
        }

        return stages;
    }

    private static string GetName(TraceStore store, TraceStageDefinition definition, CallTreeNode node, TraceSpan span)
        => definition.LevelSlot is { } slot && store.GetCall(node, span.CallIndex) is { } call
            ? $"{definition.Name} {(uint)call.GetSlot(slot)}"
            : definition.Name;
}
