using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeSpacer(QueryTreeLayoutTree tree, QueryTreeSceneBuilder scene)
{
    private const double MinimumRun = 12;

    private QueryTreeLayoutTree Tree { get; } = tree;

    private QueryTreeSceneBuilder Scene { get; } = scene;

    public bool AddSpace(IEnumerable<QueryTreeLine> linkLines)
    {
        var rows = new Dictionary<(QueryTreeLayoutNode Upper, QueryTreeLayoutNode Lower), (int Count, double Gap)>();

        var columns = new Dictionary<(QueryTreeLayoutNode Left, QueryTreeLayoutNode Right), (int Count, double Gap)>();

        foreach (var line in linkLines)
        {
            var isHorizontal = IsHorizontal(line);

            if (GetLength(line) < MinimumRun || GetChannel(line, isHorizontal) is not { } channel)
            {
                continue;
            }

            var channels = isHorizontal ? rows : columns;

            var key = (channel.First, channel.Second);

            channels[key] = (channels.GetValueOrDefault(key).Count + 1, channel.Gap);
        }

        var isChanged = false;

        foreach (var ((_, lower), (count, gap)) in rows)
        {
            var missing = GetNeed(count) - gap;

            if (missing > 1)
            {
                lower.Above += missing;

                isChanged = true;
            }
        }

        foreach (var ((left, right), (count, gap)) in columns)
        {
            var missing = GetNeed(count) - gap;

            if (missing > 1)
            {
                if (GetFitting(left, right) is { } fitting)
                {
                    fitting.OutsideGap = Math.Max(fitting.OutsideGap + missing, GetNeed(count) - QueryTreeMeasurer.OutsideClearance);
                }
                else
                {
                    right.Before += missing;
                }

                isChanged = true;
            }
        }

        return isChanged;
    }

    public bool AlignColumns()
    {
        if (!Tree.IsLeftRight)
        {
            return false;
        }

        var aligned = QueryTreeLayoutNode.GetSubtree(Tree.Nodes.Where(n => n.Node.Align is not null));

        var right = Tree.Nodes.Where(n => !aligned.Contains(n))
                              .Select(n => n.Node.X + n.Node.Width)
                              .DefaultIfEmpty(0)
                              .Max();

        foreach (var column in Tree.Nodes.Where(n => n.Node.Align is not null).GroupBy(n => n.Node.Align!))
        {
            Tree.AlignLefts[column.Key] = Math.Max(column.Max(n => n.Node.X), right + ColumnGap);
        }

        return Tree.Nodes.Any(n => n.Node.Align is { } name && n.Node.X < Tree.AlignLefts[name] - Tolerance);
    }

    private static double GetNeed(int count) => (count + 1) * LinkGap + 2 * QueryTreeRouter.Clearance;

    private (QueryTreeLayoutNode First, QueryTreeLayoutNode Second, double Gap)? GetChannel(QueryTreeLine line, bool isHorizontal)
    {
        var (low, high) = isHorizontal
            ? (Math.Min(line.X1, line.X2), Math.Max(line.X1, line.X2))
            : (Math.Min(line.Y1, line.Y2), Math.Max(line.Y1, line.Y2));

        var at = isHorizontal ? line.Y1 : line.X1;

        (QueryTreeLayoutNode Node, double End)? first = null;

        (QueryTreeLayoutNode Node, double Start)? second = null;

        foreach (var (owner, x, y, width, height) in GetWalls())
        {
            var (start, end, across, acrossEnd) = isHorizontal
                ? (x, x + width, y, y + height)
                : (y, y + height, x, x + width);

            if (start >= high || end <= low || (across < at && acrossEnd > at))
            {
                continue;
            }

            if (acrossEnd <= at && (first is not { } upper || acrossEnd > upper.End))
            {
                first = (owner, acrossEnd);
            }

            if (across >= at && (second is not { } lower || across < lower.Start))
            {
                second = (owner, across);
            }
        }

        return first is { } top && second is { } bottom ? (top.Node, bottom.Node, bottom.Start - top.End) : null;
    }

    private QueryTreeLayoutNode? GetFitting(QueryTreeLayoutNode left, QueryTreeLayoutNode right)
        => Tree.IsLeftRight
            ? Tree.Nodes.FirstOrDefault(n => n.GetSide() is { Count: > 0 } side
                                             && QueryTreeLayoutNode.GetSubtree(side).Contains(right)
                                             && QueryTreeLayoutNode.GetSubtree(n.GetOutside(n.GetOwnedSets())).Contains(left))
              ?? GetRaisedBeside(left, right)
            : null;

    private QueryTreeLayoutNode? GetRaisedBeside(QueryTreeLayoutNode left, QueryTreeLayoutNode right)
    {
        foreach (var owner in Tree.Nodes)
        {
            var outside = owner.GetOutside(owner.GetOwnedSets());

            for (var index = 1; index < outside.Count; index++)
            {
                var (above, panel) = (outside[index - 1], outside[index]);

                if (panel.Rise > 0
                    && QueryTreeLayoutNode.GetSubtree([panel]).Contains(left)
                    && QueryTreeLayoutNode.GetSubtree(above.GetSide()).Contains(right))
                {
                    return above;
                }
            }
        }

        return null;
    }

    private IEnumerable<(QueryTreeLayoutNode Owner, double X, double Y, double Width, double Height)> GetWalls()
        => Tree.Nodes
               .Select(n => (n, n.Node.X, n.Node.Y, n.Node.Width, n.Node.Height))
               .Concat(Scene.Containers.Where(c => Tree.ById.ContainsKey(c.Key))
                                       .Select(c => (Tree.ById[c.Key], c.Value.X, c.Value.Y, c.Value.Width, c.Value.Height)));
}
