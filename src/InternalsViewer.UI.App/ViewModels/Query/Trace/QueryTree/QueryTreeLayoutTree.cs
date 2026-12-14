using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeLayoutTree
{
    private const double ArrowLeadIn = 5;

    public QueryTreeLayoutTree(IReadOnlyList<QueryTreeLayoutItem> items,
                               bool isLeftRight,
                               HashSet<long> outputs,
                               HashSet<long> corners,
                               bool hasData)
    {
        IsLeftRight = isLeftRight;

        EndLead = hasData ? QueryTreeConnection.ArrowLength + ArrowLeadIn : RowGap / 2;

        Nodes = [.. items.Select(i => new QueryTreeLayoutNode(this, i))];

        foreach (var node in Nodes)
        {
            ById[node.Node.Id] = node;
        }

        for (var index = 0; index < items.Count; index++)
        {
            var node = Nodes[index];

            if (ById.TryGetValue(items[index].Parent, out var parent) && parent != node)
            {
                parent.Children.Add(node);

                node.IsShared = isLeftRight
                                && !node.IsOwned
                                && node.Node.Container is { } container
                                && parent.Node.Container == container;

                var isOutput = outputs.Contains(node.Node.Id);

                node.IsRightRow = isLeftRight && !isOutput && parent.Node.Rows.ElementAtOrDefault(node.Row)?.IsRight == true;

                var isBelow = node.IsOwned || node.IsShared || (!isLeftRight && node.Row < 0);

                var isSplit = !isOutput && isLeftRight && IsSplit(items[index], parent);

                node.Placement = isOutput ? QueryTreePlacement.Output
                    : corners.Contains(node.Node.Id) ? QueryTreePlacement.Corner
                    : isSplit ? QueryTreePlacement.Split
                    : items[index].BoxPosition == QueryTreeBoxPosition.Left ? QueryTreePlacement.Left
                    : items[index].BoxPosition == QueryTreeBoxPosition.Right ? QueryTreePlacement.Side
                    : isBelow ? QueryTreePlacement.Below
                    : QueryTreePlacement.Side;

                if (isSplit)
                {
                    Splits.Add((parent.Node.Container!.Value, node.Node.Id));

                    if (QueryTreeGeometry.IsFolded(node.Node))
                    {
                        node.Node.Width = QueryTreeGeometry.FoldedHeight;
                    }
                }
            }
            else
            {
                (node.Node.IsPinned ? BandRoots : Roots).Add(node);
            }
        }
    }

    public bool IsLeftRight { get; }

    public double EndLead { get; }

    public double SideClearance => EndLead + QueryTreeHop.Lead;

    public List<QueryTreeLayoutNode> Nodes { get; }

    public List<QueryTreeLayoutNode> Roots { get; } = [];

    public List<QueryTreeLayoutNode> BandRoots { get; } = [];

    public Dictionary<long, QueryTreeLayoutNode> ById { get; } = [];

    public Dictionary<string, double> AlignLefts { get; } = [];

    public List<(long Left, long Right)> Splits { get; } = [];

    public bool IsLaneLink(QueryTreeLink link)
        => link.Label is null
           && ById.TryGetValue(link.Target, out var target)
           && target.Node.IsPinned
           && ById.TryGetValue(link.Source, out var source)
           && !source.Node.IsPinned;

    private static bool IsSplit(QueryTreeLayoutItem item, QueryTreeLayoutNode parent)
        => item is { BoxPosition: QueryTreeBoxPosition.Split, IsOwned: false, Row: >= 0 }
           && item.Node.Container == item.Node.Id
           && parent.Node.Container is { } container
           && container != item.Node.Id;
}
