using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeScene(List<QueryTreeNode> nodes,
                                   List<GraphLine> lines,
                                   List<GraphConnection> connections,
                                   GraphHop[] hops,
                                   double width,
                                   double height,
                                   int focus)
{
    public static QueryTreeScene Empty { get; } = new([], [], [], [], 0, 0, -1);

    public List<QueryTreeNode> Nodes { get; } = nodes;

    public List<GraphLine> Lines { get; } = lines;

    public List<GraphConnection> Connections { get; } = connections;

    public GraphHop[] Hops { get; } = hops;

    public double Width { get; } = width;

    public double Height { get; } = height;

    public int Focus { get; } = focus;

    public List<QueryTreeContainer> Containers { get; init; } = [];

    public List<GraphLabel> Labels { get; init; } = [];

    public bool IsValueVisible { get; init; } = true;

    public QueryTreeLineage Lineage { get; init; } = QueryTreeLineage.Empty;

    public List<QueryTreeEdge> Branches { get; init; } = [];

    public List<QueryTreeEdge> Links { get; init; } = [];

    public double PinnedBandHeight { get; init; }

    public Dictionary<long, QueryTreeNode> NodesById => field ??= Nodes.DistinctBy(n => n.Id).ToDictionary(n => n.Id);

    public HashSet<GraphLine> IdleLines => field ??= GetIdleLines();

    public bool IsInPinnedBand(double y) => y < PinnedBandHeight;

    public GraphConnection? GetConnection(GraphConnection connection)
        => Connections.FirstOrDefault(c => c.Source == connection.Source && c.Row == connection.Row && c.IsSameTarget(connection));

    public GraphLine? GetArrowLine(GraphConnection connection, GraphArrow arrow)
    {
        if (connection.Lines.Count == 0)
        {
            return null;
        }

        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        return arrow switch
        {
            GraphArrow.Target when NodesById.ContainsKey(connection.Target) => last,
            GraphArrow.Source when NodesById.ContainsKey(connection.Source) => first with
            {
                X1 = first.X2,
                Y1 = first.Y2,
                X2 = first.X1,
                Y2 = first.Y1
            },
            _ => null
        };
    }

    public QueryTreeScene With(List<QueryTreeNode>? nodes = null,
                               QueryTreeLineage? lineage = null,
                               bool? isValueVisible = null,
                               List<QueryTreeContainer>? containers = null)
        => new(nodes ?? Nodes, Lines, Connections, Hops, Width, Height, Focus)
        {
            Containers = containers ?? Containers,
            Labels = Labels,
            IsValueVisible = isValueVisible ?? IsValueVisible,
            Lineage = lineage ?? Lineage,
            Branches = Branches,
            Links = Links,
            PinnedBandHeight = PinnedBandHeight
        };

    public ReadOnlySpan<GraphHop> GetHops(GraphLine line) => GraphScene.GetHops(Hops, line);

    private HashSet<GraphLine> GetIdleLines()
    {
        if (Lineage.IdleNodes.Count == 0 && Lineage.IdleLinks.Count == 0)
        {
            return [];
        }

        var idle = Connections.Where(Lineage.IsIdle).SelectMany(c => c.Lines).ToHashSet();

        idle.ExceptWith(Connections.Where(c => !Lineage.IsIdle(c)).SelectMany(c => c.Lines));

        return idle;
    }
}
