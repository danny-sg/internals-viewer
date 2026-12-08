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
                               HashSet<long> lowered,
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

                node.IsLowered = lowered.Contains(node.Node.Id);

                var isOutput = outputs.Contains(node.Node.Id);

                node.IsRightRow = isLeftRight && !isOutput && parent.Node.Rows.ElementAtOrDefault(node.Row)?.IsRight == true;

                var isBelow = node.IsOwned || node.IsShared || (!isLeftRight && node.Row < 0);

                node.Placement = isOutput ? QueryTreePlacement.Output
                    : corners.Contains(node.Node.Id) ? QueryTreePlacement.Corner
                    : items[index].BoxPosition == QueryTreeBoxPosition.Left ? QueryTreePlacement.Left
                    : items[index].BoxPosition == QueryTreeBoxPosition.Right ? QueryTreePlacement.Side
                    : isBelow ? QueryTreePlacement.Below
                    : QueryTreePlacement.Side;
            }
            else
            {
                (node.Node.IsPinned ? BandRoots : Roots).Add(node);
            }
        }
    }

    public bool IsLeftRight { get; }

    public double EndLead { get; }

    public List<QueryTreeLayoutNode> Nodes { get; }

    public List<QueryTreeLayoutNode> Roots { get; } = [];

    public List<QueryTreeLayoutNode> BandRoots { get; } = [];

    public Dictionary<long, QueryTreeLayoutNode> ById { get; } = [];

    public Dictionary<string, double> AlignLefts { get; } = [];

    public bool IsLaneLink(QueryTreeLink link)
        => link.Label is null
           && ById.TryGetValue(link.Target, out var target)
           && target.Node.IsPinned
           && ById.TryGetValue(link.Source, out var source)
           && !source.Node.IsPinned;
}
