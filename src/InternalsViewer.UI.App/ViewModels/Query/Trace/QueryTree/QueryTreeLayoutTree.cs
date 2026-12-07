using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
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

        Nodes = [.. items.Select(i => new QueryTreeLayoutNode(this, i, outputs.Contains(i.Node.Id), corners.Contains(i.Node.Id)))];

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

                node.IsRightRow = isLeftRight && !node.IsOutput && parent.Node.Rows.ElementAtOrDefault(node.Row)?.IsRight == true;
            }
            else
            {
                (node.Node.IsInOutputBand ? BandRoots : Roots).Add(node);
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
           && target.Node.IsInOutputBand
           && ById.TryGetValue(link.Source, out var source)
           && !source.Node.IsInOutputBand;
}
