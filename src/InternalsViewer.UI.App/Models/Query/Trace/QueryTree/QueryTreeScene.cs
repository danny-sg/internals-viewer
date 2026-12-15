using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeScene(List<QueryTreeNode> nodes,
                                   List<QueryTreeLine> lines,
                                   List<QueryTreeConnection> connections,
                                   QueryTreeHop[] hops,
                                   double width,
                                   double height,
                                   int focus)
{
    private const double Tolerance = 0.5;

    public static QueryTreeScene Empty { get; } = new([], [], [], [], 0, 0, -1);

    public List<QueryTreeNode> Nodes { get; } = nodes;

    public List<QueryTreeLine> Lines { get; } = lines;

    public List<QueryTreeConnection> Connections { get; } = connections;

    public QueryTreeHop[] Hops { get; } = hops;

    public double Width { get; } = width;

    public double Height { get; } = height;

    public int Focus { get; } = focus;

    public List<QueryTreeContainer> Containers { get; init; } = [];

    public List<QueryTreeLabel> Labels { get; init; } = [];

    public bool IsValueVisible { get; init; } = true;

    public QueryTreeLineage Lineage { get; init; } = QueryTreeLineage.Empty;

    public List<QueryTreeEdge> Branches { get; init; } = [];

    public List<QueryTreeEdge> Links { get; init; } = [];

    public double PinnedBandHeight { get; init; }

    public Dictionary<long, QueryTreeNode> NodesById => field ??= Nodes.DistinctBy(n => n.Id).ToDictionary(n => n.Id);

    public HashSet<QueryTreeLine> IdleLines => field ??= GetIdleLines();

    public bool IsInPinnedBand(double y) => y < PinnedBandHeight;

    public QueryTreeConnection? GetConnection(QueryTreeConnection connection)
        => Connections.FirstOrDefault(c => c.Source == connection.Source && c.Row == connection.Row && c.IsSameTarget(connection));

    public QueryTreeLine? GetArrowLine(QueryTreeConnection connection, QueryTreeArrow arrow)
    {
        if (connection.Lines.Count == 0)
        {
            return null;
        }

        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        return arrow switch
        {
            QueryTreeArrow.Target when NodesById.ContainsKey(connection.Target) => last,
            QueryTreeArrow.Source when NodesById.ContainsKey(connection.Source) => first with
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

    public ReadOnlySpan<QueryTreeHop> GetHops(QueryTreeLine line)
    {
        if (Math.Abs(line.Y1 - line.Y2) >= Tolerance || Hops.Length == 0)
        {
            return [];
        }

        var (left, right) = (Math.Min(line.X1, line.X2), Math.Max(line.X1, line.X2));

        var (low, high) = (0, Hops.Length);

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (Hops[middle].Y < line.Y1 - Tolerance)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        while (low < Hops.Length && Hops[low].Y <= line.Y1 + Tolerance && Hops[low].Left < left)
        {
            low++;
        }

        var end = low;

        while (end < Hops.Length && Hops[end].Y <= line.Y1 + Tolerance && Hops[end].Right <= right)
        {
            end++;
        }

        return Hops.AsSpan(low, end - low);
    }

    private HashSet<QueryTreeLine> GetIdleLines()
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
