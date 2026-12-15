using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Models;

public sealed class GraphFlow
{
    public GraphFlow(bool hasData, List<GraphFlowEdge> edges, List<GraphFlowEdge>? ends = null)
    {
        HasData = hasData;

        Edges = edges;

        Ends = ends ?? [];

        foreach (var edge in edges)
        {
            if (edge.IsData)
            {
                DataPairs.Add((edge.Source, edge.Target));
            }

            Arrows[(edge.Source, edge.Target)] = edge.Arrow;
        }

        foreach (var end in Ends)
        {
            EndArrows[(end.Source, end.Target)] = end.Arrow;
        }
    }

    public static GraphFlow Empty { get; } = new(false, []);

    public bool HasData { get; }

    public List<GraphFlowEdge> Edges { get; }

    public List<GraphFlowEdge> Ends { get; }

    private HashSet<(long, long)> DataPairs { get; } = [];

    private Dictionary<(long, long), GraphArrow> Arrows { get; } = [];

    private Dictionary<(long, long), GraphArrow> EndArrows { get; } = [];

    public bool IsData(long source, long target) => DataPairs.Contains((source, target));

    public GraphArrow GetArrow(long source, long target, long? from = null, long? to = null)
        => from is { } start && to is { } end && EndArrows.TryGetValue((start, end), out var arrow)
            ? arrow
            : Arrows.GetValueOrDefault((source, target));
}
