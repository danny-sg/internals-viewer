using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using Microsoft.Extensions.Logging;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeLayout
{
    public static QueryTreeScene Build(List<QueryTreeLayoutItem> items,
                                       int focus = -1,
                                       List<GraphLink>? links = null,
                                       GraphDirection direction = GraphDirection.TopDown,
                                       QueryTreeLineage? lineage = null,
                                       bool hasData = false,
                                       ILogger? logger = null,
                                       GraphSearchBuffer? buffer = null)
        => Build(items, focus, links, direction, lineage, hasData, logger, buffer, out _);

    public static QueryTreeScene Build(List<QueryTreeLayoutItem> items,
                                       int focus,
                                       List<GraphLink>? links,
                                       GraphDirection direction,
                                       QueryTreeLineage? lineage,
                                       bool hasData,
                                       ILogger? logger,
                                       GraphSearchBuffer? buffer,
                                       out GraphLayoutInput? input)
    {
        input = null;

        if (items.Count == 0)
        {
            return QueryTreeScene.Empty;
        }

        QueryTreeNodeSizer.Size(items);

        links ??= [];

        lineage ??= QueryTreeLineage.Empty;

        var branches = GetBranches(items);

        var nodeLinks = links.Select(l => new QueryTreeEdge(l.Source, l.Row, l.Target, l.Label, l.TargetRow, l.IsDotted)).ToList();

        var outputs = direction == GraphDirection.LeftRight ? FindOutputs(items, links) : [];

        foreach (var item in items.Where(i => outputs.ContainsKey(i.Node.Id)))
        {
            item.Node.Container = outputs[item.Node.Id];
        }

        (items, links) = MoveUnder(items, links, outputs, true);

        var corners = direction == GraphDirection.LeftRight ? FindCorners(items) : [];

        (items, links) = MoveUnder(items, links, corners, false);

        var current = items.Select(i => i.Node).DistinctBy(n => n.Id).ToDictionary(n => n.Id);

        var nodes = current.Values.ToDictionary(n => n.Id, CreateGraphNode);

        var graphItems = items.Select(i => new GraphItem(nodes[i.Node.Id],
                                                         i.Parent,
                                                         i.Row,
                                                         i.IsOwned,
                                                         i.IsRight,
                                                         outputs.ContainsKey(i.Node.Id) ? GraphBoxPosition.Output
                                                         : corners.ContainsKey(i.Node.Id) ? GraphBoxPosition.Corner
                                                         : i.BoxPosition))
                              .ToList();

        var flow = GetFlow(new QueryTreeFlow([.. items.Select(i => i.Node)], lineage, hasData), items, links);

        input = new GraphLayoutInput(graphItems, links, direction, flow);

        var graph = GraphLayout.Build(input, logger, buffer);

        var laidOut = graph.Nodes.DistinctBy(n => n.Id).ToDictionary(n => n.Id);

        foreach (var node in items.Select(i => i.Node))
        {
            var placed = laidOut[node.Id];

            (node.X, node.Y, node.Width, node.Height) = (placed.X, placed.Y, placed.Width, placed.Height);
        }

        return new QueryTreeScene([.. items.Select(i => i.Node)],
                                  graph.Lines,
                                  graph.Connections,
                                  graph.Hops,
                                  graph.Width,
                                  graph.Height,
                                  focus)
        {
            Containers = [.. graph.Containers.Select(c => CreateContainer(c, current))],
            Labels = graph.Labels,
            Lineage = lineage,
            Branches = branches,
            Links = nodeLinks,
            PinnedBandHeight = graph.BandHeight
        };
    }

    public static QueryTreeScene Place(QueryTreeScene laidOut,
                                       IEnumerable<QueryTreeNode> nodes,
                                       QueryTreeLineage? lineage = null)
    {
        var current = new Dictionary<long, QueryTreeNode>();

        foreach (var node in nodes)
        {
            current.TryAdd(node.Id, node);
        }

        return laidOut.With([.. laidOut.Nodes.Select(n => MoveTo(current[n.Id], n))],
                            lineage,
                            containers: [.. laidOut.Containers.Select(c => GetContainer(c, current))]);
    }

    internal static GraphNode CreateGraphNode(QueryTreeNode node)
        => new()
        {
            Id = node.Id,
            Name = node.Name,
            Rows = [.. node.Rows.Select(r => new GraphRow(r.IsRight, r.IsOutput, r.IsCopy, r.IsLeft))],
            X = node.X,
            Y = node.Y,
            Width = node.Width,
            Height = node.Height,
            TitleTop = node.TitleTop,
            Container = node.Container,
            Panel = node.Panel,
            Align = node.Align,
            HasContainerHeader = node.Operator is not null,
            IsContainerCollapsed = node.IsContainerCollapsed,
            IsPinned = node.IsPinned
        };

    private static GraphFlow GetFlow(QueryTreeFlow flow, List<QueryTreeLayoutItem> items, List<GraphLink> links)
    {
        var ids = items.Select(i => i.Node.Id).ToHashSet();

        var pairs = items.Where(i => ids.Contains(i.Parent))
                         .Select(i => (Source: i.Parent, Target: i.Node.Id))
                         .Concat(links.Select(l => (l.Source, l.Target)))
                         .SelectMany(p => new[] { p, (Source: p.Target, Target: p.Source) })
                         .Distinct();

        var ends = links.Where(l => l is { From: not null, To: not null })
                        .Select(l => (From: l.From!.Value, To: l.To!.Value))
                        .Distinct()
                        .Select(e => new GraphFlowEdge(e.From, e.To, false, flow.GetEndArrow(e.From, e.To)))
                        .Where(e => e.Arrow != GraphArrow.None);

        var edges = pairs.Select(p => new GraphFlowEdge(p.Source,
                                                        p.Target,
                                                        flow.IsData(p.Source, p.Target),
                                                        flow.GetArrow(p.Source, p.Target)))
                         .Where(e => e.IsData || e.Arrow != GraphArrow.None);

        return new GraphFlow(flow.HasData, [.. edges], [.. ends]);
    }

    private static QueryTreeContainer CreateContainer(GraphContainer container, Dictionary<long, QueryTreeNode> nodes)
    {
        var root = container.IsRootMember ? nodes[container.Node] : null;

        var header = container.Header is { } id ? nodes[id] : null;

        return new QueryTreeContainer(container.Node,
                                      container.X,
                                      container.Y,
                                      container.Width,
                                      container.Height,
                                      header?.Operator,
                                      header?.OperatorIcon,
                                      root?.ExpandAll,
                                      root?.CollapseAll,
                                      root?.ToggleContainer,
                                      container.IsCollapsed,
                                      container.IsPanel,
                                      container.IsPanel ? null : root?.ContainerColour,
                                      root?.OpenContainerTab,
                                      root?.IsContainerInTab == true,
                                      container.IsPanel ? null : root?.ContainerBadge,
                                      container.IsPanel ? null : root?.ContainerWatch,
                                      container.HeaderWidth,
                                      container.IsSubHeader);
    }

    private static QueryTreeContainer GetContainer(QueryTreeContainer container, Dictionary<long, QueryTreeNode> current)
        => !container.IsPanel && current.TryGetValue(container.Node, out var root)
            ? container with { Watch = root.ContainerWatch }
            : container;

    private static QueryTreeNode MoveTo(QueryTreeNode node, QueryTreeNode laidOut)
    {
        node.X = laidOut.X;

        node.Y = laidOut.Y;

        node.Width = laidOut.Width;

        node.Height = laidOut.Height;

        for (var index = 0; index < node.Rows.Count; index++)
        {
            node.Rows[index].IsVertical = laidOut.Rows[index].IsVertical;
        }

        return node;
    }

    private static (List<QueryTreeLayoutItem> Items, List<GraphLink> Links) MoveUnder(List<QueryTreeLayoutItem> items,
                                                                                      List<GraphLink> links,
                                                                                      Dictionary<long, long> moved,
                                                                                      bool isRowKept)
        => ([.. items.Select(i => moved.TryGetValue(i.Node.Id, out var root) ? i with { Parent = root, Row = isRowKept ? i.Row : -1 } : i)],
            [.. items.Where(i => moved.ContainsKey(i.Node.Id)).Select(i => new GraphLink(i.Parent, i.Row, i.Node.Id)), .. links]);

    private static List<QueryTreeEdge> GetBranches(IReadOnlyList<QueryTreeLayoutItem> items)
    {
        var ids = items.Select(i => i.Node.Id).ToHashSet();

        return [.. items.Where(i => i.Parent != i.Node.Id && ids.Contains(i.Parent))
                        .Select(i => new QueryTreeEdge(i.Parent, i.Row, i.Node.Id))];
    }

    private static Dictionary<long, long> FindOutputs(IReadOnlyList<QueryTreeLayoutItem> items,
                                                      IReadOnlyList<GraphLink> links)
    {
        var nodes = items.DistinctBy(i => i.Node.Id).ToDictionary(i => i.Node.Id, i => i.Node);

        var parents = items.DistinctBy(i => i.Node.Id).ToDictionary(i => i.Node.Id, i => i.Parent);

        var parentNodes = items.Select(i => i.Parent).ToHashSet();

        var outputs = new Dictionary<long, long>();

        foreach (var item in items.Where(i => i is { IsOwned: true, IsRight: true, Row: >= 0 } && !parentNodes.Contains(i.Node.Id)))
        {
            var containers = links.Where(l => l.Source == item.Node.Id && l.Target != item.Node.Id && nodes.ContainsKey(l.Target))
                                  .Select(l => nodes[l.Target].Container)
                                  .Distinct()
                                  .ToList();

            if (containers is [{ } container]
                && container != item.Node.Container
                && nodes.ContainsKey(container)
                && IsUnder(parents, container, item.Parent))
            {
                outputs[item.Node.Id] = container;
            }
        }

        return outputs;
    }

    private static Dictionary<long, long> FindCorners(IReadOnlyList<QueryTreeLayoutItem> items)
    {
        var parents = items.DistinctBy(i => i.Node.Id).ToDictionary(i => i.Node.Id, i => i.Parent);

        return items.DistinctBy(i => i.Node.Id)
                    .Where(i => i.Node is { IsBottomRight: true, Container: { } container }
                                && container != i.Node.Id
                                && parents.ContainsKey(container)
                                && IsUnder(parents, i.Node.Id, container))
                    .ToDictionary(i => i.Node.Id, i => i.Node.Container!.Value);
    }

    private static bool IsUnder(Dictionary<long, long> parents, long node, long ancestor)
    {
        for (var depth = 0; depth < parents.Count && parents.TryGetValue(node, out var parent); depth++)
        {
            if (parent == ancestor)
            {
                return true;
            }

            node = parent;
        }

        return false;
    }
}
