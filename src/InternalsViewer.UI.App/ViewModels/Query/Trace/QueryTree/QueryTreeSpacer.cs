using System;
using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeSpacer(QueryTreeLayoutTree tree, QueryTreeSceneBuilder scene, QueryTreePlacer placer)
{
    private const double MinimumRun = 12;

    private const double HopLaneGap = 3 * QueryTreeHop.Radius;

    private QueryTreeLayoutTree Tree { get; } = tree;

    private QueryTreeSceneBuilder Scene { get; } = scene;

    private QueryTreePlacer Placer { get; } = placer;

    public bool AddSpace(IEnumerable<QueryTreeLine> linkLines)
    {
        var rows = new Dictionary<(QueryTreeLayoutNode Upper, QueryTreeLayoutNode Lower), int>();

        var columns = new Dictionary<(QueryTreeLayoutNode Left, QueryTreeLayoutNode Right), int>();

        foreach (var line in linkLines)
        {
            var isHorizontal = IsHorizontal(line);

            if (GetLength(line) < MinimumRun || GetChannel(line, isHorizontal) is not { } channel)
            {
                continue;
            }

            var counts = isHorizontal ? rows : columns;

            counts[channel] = counts.GetValueOrDefault(channel) + 1;
        }

        var isChanged = false;

        foreach (var ((upper, lower), count) in rows)
        {
            var gap = lower.Node.Y - (upper.Node.Y + upper.Node.Height);

            var missing = GetNeed(count) - gap;

            if (missing > 1)
            {
                lower.Above += missing;

                isChanged = true;
            }
        }

        foreach (var ((left, right), count) in columns)
        {
            var gap = right.Node.X - (left.Node.X + left.Node.Width);

            var missing = GetNeed(count) - gap;

            if (missing > 1)
            {
                right.Before += missing;

                isChanged = true;
            }
        }

        foreach (var (node, lane) in Placer.SideLanes)
        {
            if (node.LaneGap < HopLaneGap && Scene.Lines.Exists(l => IsCrossing(l, lane)))
            {
                node.LaneGap = HopLaneGap;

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

    private static bool IsCrossing(QueryTreeLine line, QueryTreeLine lane)
        => IsHorizontal(line)
           && lane.X1 > Math.Min(line.X1, line.X2) + Tolerance
           && lane.X1 < Math.Max(line.X1, line.X2) - Tolerance
           && line.Y1 > Math.Min(lane.Y1, lane.Y2) + Tolerance
           && line.Y1 < Math.Max(lane.Y1, lane.Y2) - Tolerance;

    private (QueryTreeLayoutNode First, QueryTreeLayoutNode Second)? GetChannel(QueryTreeLine line, bool isHorizontal)
    {
        var (low, high) = isHorizontal
            ? (Math.Min(line.X1, line.X2), Math.Max(line.X1, line.X2))
            : (Math.Min(line.Y1, line.Y2), Math.Max(line.Y1, line.Y2));

        var at = isHorizontal ? line.Y1 : line.X1;

        (QueryTreeLayoutNode Node, double End)? first = null;

        (QueryTreeLayoutNode Node, double Start)? second = null;

        foreach (var candidate in Tree.Nodes)
        {
            var node = candidate.Node;

            var (start, end, across, acrossEnd) = isHorizontal
                ? (node.X, node.X + node.Width, node.Y, node.Y + node.Height)
                : (node.Y, node.Y + node.Height, node.X, node.X + node.Width);

            if (start >= high || end <= low)
            {
                continue;
            }

            if (acrossEnd <= at && (first is not { } upper || acrossEnd > upper.End))
            {
                first = (candidate, acrossEnd);
            }

            if (across >= at && (second is not { } lower || across < lower.Start))
            {
                second = (candidate, across);
            }
        }

        return first is { } top && second is { } bottom ? (top.Node, bottom.Node) : null;
    }
}
