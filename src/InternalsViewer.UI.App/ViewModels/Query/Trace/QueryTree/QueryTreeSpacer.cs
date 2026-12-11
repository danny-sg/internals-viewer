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

    public bool AddSpace(IEnumerable<QueryTreeLine> linkLines, List<QueryTreeLinkRoute> loops)
    {
        var rows = new Dictionary<(QueryTreeLayoutNode Upper, QueryTreeLayoutNode Lower), (int Count, double Gap, double Depth)>();

        var columns = new Dictionary<(QueryTreeLayoutNode Left, QueryTreeLayoutNode Right), (int Count, double Gap, double Depth)>();

        foreach (var line in linkLines)
        {
            var isHorizontal = IsHorizontal(line);

            if (GetLength(line) < MinimumRun || GetChannel(line, isHorizontal) is not { } channel)
            {
                continue;
            }

            var channels = isHorizontal ? rows : columns;

            var key = (channel.First, channel.Second);

            var current = channels.GetValueOrDefault(key);

            channels[key] = (current.Count + 1, channel.High - channel.Low, current.Depth);
        }

        foreach (var (edge, reach) in loops.SelectMany(GetLanes))
        {
            if (GetChannel(edge, false) is not { } channel)
            {
                continue;
            }

            var key = (channel.First, channel.Second);

            var current = columns.GetValueOrDefault(key);

            columns[key] = (current.Count, channel.High - channel.Low, Math.Max(current.Depth, reach - channel.Low));
        }

        var isChanged = false;

        foreach (var ((_, lower), (count, gap, _)) in rows)
        {
            var missing = GetNeed(count) - gap;

            if (missing > 1)
            {
                lower.Above += missing;

                isChanged = true;
            }
        }

        foreach (var ((left, right), (count, gap, depth)) in columns)
        {
            var need = GetNeed(count) + depth;

            var missing = need - gap;

            if (missing > 1)
            {
                if (GetFitting(left, right) is { } fitting)
                {
                    fitting.OutsideGap = Math.Max(fitting.OutsideGap + missing, need - QueryTreeMeasurer.OutsideClearance);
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

    internal (QueryTreeLayoutNode First, QueryTreeLayoutNode Second, double Low, double High)? GetChannel(QueryTreeLine line,
                                                                                                         bool isHorizontal)
    {
        var (low, high) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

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

        return first is { } top && second is { } bottom ? (top.Node, bottom.Node, top.End, bottom.Start) : null;
    }

    private IEnumerable<(QueryTreeLine Edge, double Reach)> GetLanes(QueryTreeLinkRoute loop)
    {
        var source = Tree.ById[loop.Link.Source];

        var right = source.Node.X + source.Node.Width;

        var outline = source.Container is { } id && Scene.Containers.TryGetValue(id, out var container)
            ? container
            : (QueryTreeContainer?)null;

        foreach (var line in loop.Lines.Where(l => !IsHorizontal(l)))
        {
            yield return (new QueryTreeLine(right, line.Y1, right, line.Y2), line.X1);

            if (outline is { } box && line.X1 + PanelPadding > box.X + box.Width)
            {
                var edge = box.X + box.Width;

                yield return (new QueryTreeLine(edge, box.Y, edge, box.Y + box.Height), line.X1 + PanelPadding);
            }
        }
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
