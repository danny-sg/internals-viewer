using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using InternalsViewer.UI.Graph.Layout.Enums;
using static InternalsViewer.UI.Graph.Layout.GraphLayout;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed class GraphLayoutTree
{
    private const double ArrowLeadIn = 5;

    public GraphLayoutTree(IReadOnlyList<GraphItem> items, bool isLeftRight, bool hasData)
    {
        IsLeftRight = isLeftRight;

        EndLead = hasData ? GraphConnection.ArrowLength + ArrowLeadIn : RowGap / 2;

        Nodes = [.. items.Select(i => new GraphLayoutNode(this, i))];

        foreach (var node in Nodes)
        {
            ById[node.Node.Id] = node;
        }

        var parents = new List<(GraphLayoutNode Node, GraphLayoutNode Parent)>();

        for (var index = 0; index < items.Count; index++)
        {
            var node = Nodes[index];

            if (ById.TryGetValue(items[index].Parent, out var parent) && parent != node)
            {
                parent.Children.Add(node);

                parents.Add((node, parent));

                node.IsShared = isLeftRight
                                && node is { IsOwned: false, Node.Container: { } container }
                                && parent.Node.Container == container;

                var isOutput = items[index].BoxPosition == GraphBoxPosition.Output;

                node.IsRightRow = isLeftRight && !isOutput && parent.Node.Rows.ElementAtOrDefault(node.Row).IsRight;

                var isBelow = node.IsOwned || node.IsShared || (!isLeftRight && node.Row < 0);

                var isSplit = !isOutput && isLeftRight && IsSplit(items[index], parent);

                node.Placement = isOutput ? GraphPlacement.Output
                    : items[index].BoxPosition == GraphBoxPosition.Corner ? GraphPlacement.Corner
                    : isSplit ? GraphPlacement.Split
                    : items[index].BoxPosition == GraphBoxPosition.Left ? GraphPlacement.Left
                    : items[index].BoxPosition == GraphBoxPosition.Right ? GraphPlacement.Side
                    : isBelow ? GraphPlacement.Below
                    : GraphPlacement.Side;

                if (isSplit)
                {
                    Splits.Add((parent.Node.Container!.Value, node.Node.Id));

                    if (GraphGeometry.IsFolded(node.Node))
                    {
                        node.Node.Width = FoldedHeight;
                    }
                }
            }
            else
            {
                (node.Node.IsPinned ? BandRoots : Roots).Add(node);
            }
        }

        DropBelowSplits(parents);
    }

    public bool IsLeftRight { get; }

    public double EndLead { get; }

    public double SideClearance => EndLead + GraphHop.Lead;

    public List<GraphLayoutNode> Nodes { get; }

    public List<GraphLayoutNode> Roots { get; } = [];

    public List<GraphLayoutNode> BandRoots { get; } = [];

    public Dictionary<long, GraphLayoutNode> ById { get; } = [];

    public Dictionary<string, double> AlignLefts { get; } = [];

    public List<(long Left, long Right)> Splits { get; } = [];

    public List<GraphLink> DroppedLinks { get; } = [];

    public bool IsLeavingSplit(GraphLayoutNode source, GraphLayoutNode target)
        => source.Container is { } container
           && Splits.Exists(s => s.Left == container && target.Container != s.Left && target.Container != s.Right);

    public bool IsLaneLink(GraphLink link)
        => link.Label is null
           && ById.TryGetValue(link.Target, out var target)
           && target.Node.IsPinned
           && ById.TryGetValue(link.Source, out var source)
           && !source.Node.IsPinned;

    private void DropBelowSplits(List<(GraphLayoutNode Node, GraphLayoutNode Parent)> parents)
    {
        var lefts = Splits.Select(s => s.Left).ToHashSet();

        foreach (var (node, parent) in parents)
        {
            if (node is not { Placement: GraphPlacement.Side, Container: null, IsRight: false }
                || parent.Node.Container is not { } container
                || !lefts.Contains(container)
                || !ById.TryGetValue(container, out var root))
            {
                continue;
            }

            parent.Children.Remove(node);

            root.Children.Add(node);

            node.DroppedLink = new GraphLink(parent.Node.Id, node.Row, node.Node.Id);

            node.Row = -1;

            node.IsRightRow = false;

            node.Placement = GraphPlacement.Below;

            DroppedLinks.Add(node.DroppedLink.Value);
        }
    }

    private static bool IsSplit(GraphItem item, GraphLayoutNode parent)
        => item is { BoxPosition: GraphBoxPosition.Split, IsOwned: false, Row: >= 0 }
           && item.Node.Container == item.Node.Id
           && parent.Node.Container is { } container
           && container != item.Node.Id;
}
