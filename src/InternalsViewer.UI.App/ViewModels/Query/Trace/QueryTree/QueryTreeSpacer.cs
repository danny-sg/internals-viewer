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
                Widen(left, right, need, missing);

                isChanged = true;
            }
        }

        return isChanged;
    }

    public bool AddEdgeSpace(List<QueryTreeLinkRoute> routes)
    {
        var missing = new Dictionary<QueryTreeLayoutNode, double>();

        foreach (var route in routes)
        {
            if (route.Link is not { Row: >= 0, TargetRow: >= 0 } link
                || route.Lines is not [var first, .., var last]
                || !IsHorizontal(first)
                || !IsHorizontal(last)
                || Math.Sign(first.X2 - first.X1) != Math.Sign(last.X2 - last.X1))
            {
                continue;
            }

            foreach (var (y, id) in (ReadOnlySpan<(double, long)>)[(first.Y1, link.Source), (last.Y2, link.Target)])
            {
                var run = new QueryTreeLine(first.X1, y, last.X2, y);

                if (!Tree.ById.TryGetValue(id, out var owner)
                    || GetChannel(run, true) is not null
                    || GetEdgeGap(run) is not { } edge)
                {
                    continue;
                }

                var lower = edge.IsAbove ? owner : edge.Wall;

                missing[lower] = Math.Max(missing.GetValueOrDefault(lower), LinkGap - edge.Gap);
            }
        }

        foreach (var (lower, space) in missing)
        {
            lower.Above += space;
        }

        return missing.Count > 0;
    }

    public bool IsSqueezed(HashSet<QueryTreeConnection> links)
    {
        var verticals = links.SelectMany(c => c.Lines.Where(l => !IsHorizontal(l)).Select(l => (Line: l, Connection: c))).ToList();

        if (verticals.Exists(v => IsInSideZone(v.Line, v.Connection)))
        {
            return true;
        }

        foreach (var connection in Scene.Connections)
        {
            foreach (var (y, low, high) in GetStalks(connection))
            {
                if (verticals.Exists(v => v.Connection != connection && IsCrossing(v.Line, y, low, high)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool AddSideSpace(HashSet<QueryTreeConnection> links)
    {
        var verticals = new List<(double Left, double Right, double Low, double High)>();

        var gaps = new Dictionary<(QueryTreeLayoutNode Left, QueryTreeLayoutNode Right), (double Left, double Right)>();

        foreach (var connection in Scene.Connections)
        {
            var isLink = links.Contains(connection);

            foreach (var line in connection.Lines)
            {
                if (IsHorizontal(line) || GetLength(line) < MinimumRun || GetChannel(line, false) is not { } channel)
                {
                    continue;
                }

                var (low, high) = GetSpan(line.Y1, line.Y2);

                verticals.Add((channel.Low, channel.High, low, high));

                if (isLink && IsInSideZone(line, connection))
                {
                    gaps[(channel.First, channel.Second)] = (channel.Low, channel.High);
                }
            }
        }

        var widenings = new Dictionary<QueryTreeLayoutNode, (QueryTreeLayoutNode Left, double Need, double Missing)>();

        foreach (var ((left, right), (leftEdge, rightEdge)) in gaps)
        {
            var own = verticals.Where(v => IsSame(v.Left, leftEdge) && IsSame(v.Right, rightEdge)).ToList();

            var (top, bottom) = (own.Min(v => v.Low), own.Max(v => v.High));

            var spans = verticals.Where(v => IsSame(v.Left, leftEdge) && v.Low < bottom && v.High > top)
                                 .Select(v => (v.Low, v.High))
                                 .ToList();

            var need = 2 * Tree.SideClearance + (GetDepth(spans) - 1) * LinkGap;

            var missing = need - (rightEdge - leftEdge);

            if (missing > 1 && (!widenings.TryGetValue(right, out var current) || missing > current.Missing))
            {
                widenings[right] = (left, need, missing);
            }
        }

        foreach (var (right, (left, need, missing)) in widenings)
        {
            Widen(left, right, need, missing);
        }

        return widenings.Count > 0;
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

    private static int GetDepth(List<(double Low, double High)> spans)
    {
        var depth = 0;

        foreach (var (low, _) in spans)
        {
            depth = Math.Max(depth, spans.Count(s => s.Low <= low + Tolerance && s.High > low + Tolerance));
        }

        return depth;
    }

    private static bool IsSame(double first, double second) => Math.Abs(first - second) < Tolerance;

    private static bool IsCrossing(QueryTreeLine line, double y, double low, double high)
    {
        var (top, bottom) = GetSpan(line.Y1, line.Y2);

        return line.X1 > low + Tolerance && line.X1 < high - Tolerance && y > top + Tolerance && y < bottom - Tolerance;
    }

    private void Widen(QueryTreeLayoutNode left, QueryTreeLayoutNode right, double need, double missing)
    {
        if (GetFitting(left, right) is { } fitting)
        {
            fitting.OutsideGap = Math.Max(fitting.OutsideGap + missing, need - QueryTreeMeasurer.OutsideClearance);
        }
        else
        {
            right.Before += missing;
        }
    }

    private bool IsInSideZone(QueryTreeLine line, QueryTreeConnection connection)
    {
        var (top, bottom) = GetSpan(line.Y1, line.Y2);

        foreach (var node in Tree.Nodes.Select(n => n.Node))
        {
            if (node.Id == connection.Source
                || node.Id == connection.Target
                || top >= node.Y + node.Height + QueryTreeRouter.Clearance
                || bottom <= node.Y - QueryTreeRouter.Clearance)
            {
                continue;
            }

            if (IsNear(line.X1 - node.X - node.Width) || IsNear(node.X - line.X1))
            {
                return true;
            }
        }

        return false;

        bool IsNear(double distance) => distance > -Tolerance && distance < Tree.SideClearance - Tolerance;
    }

    private IEnumerable<(double Y, double Low, double High)> GetStalks(QueryTreeConnection connection)
    {
        if (connection.Lines.Count == 0)
        {
            yield break;
        }

        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        if (IsHorizontal(first) && IsOnSide(connection.Source, first.X1, first.Y1))
        {
            yield return GetStalk(first.X1, first.X2, first.Y1);
        }

        if (IsHorizontal(last) && IsOnSide(connection.Target, last.X2, last.Y2))
        {
            yield return GetStalk(last.X2, last.X1, last.Y2);
        }
    }

    private (double Y, double Low, double High) GetStalk(double edge, double toward, double y)
    {
        var end = edge + Math.Sign(toward - edge) * Math.Min(Math.Abs(toward - edge), Tree.SideClearance);

        var (low, high) = GetSpan(edge, end);

        return (y, low, high);
    }

    private bool IsOnSide(long id, double x, double y)
        => Tree.ById.TryGetValue(id, out var owner)
           && owner.Node is var node
           && y > node.Y && y < node.Y + node.Height
           && (Math.Abs(x - node.X) < Tolerance || Math.Abs(x - node.X - node.Width) < Tolerance);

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

    private (QueryTreeLayoutNode Wall, double Gap, bool IsAbove)? GetEdgeGap(QueryTreeLine run)
    {
        var (low, high) = GetSpan(run.X1, run.X2);

        var at = run.Y1;

        (QueryTreeLayoutNode Wall, double Gap, bool IsAbove)? nearest = null;

        foreach (var (owner, x, y, width, height) in GetWalls())
        {
            if (x >= high || x + width <= low || (y < at && y + height > at))
            {
                continue;
            }

            var (gap, isAbove) = y + height <= at ? (at - y - height, true) : (y - at, false);

            if (gap < LinkGap - 1 && (nearest is not { } current || gap < current.Gap))
            {
                nearest = (owner, gap, isAbove);
            }
        }

        return nearest;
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
