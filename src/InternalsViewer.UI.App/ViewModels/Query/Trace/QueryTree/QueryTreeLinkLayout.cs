using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeLinkLayout
{
    private const int MaximumRouteTries = 24;

    private const double LabelCharacterWidth = 5.6;

    private const double LabelPadding = 2;

    private const double LabelHeight = 16;

    private const double LabelGap = 4;

    private const double LabelOffset = 2;

    private const long LaneTurnId = long.MinValue;

    private const double LaneTurnWidth = 1;

    public QueryTreeLinkLayout(QueryTreeLayoutTree tree,
                               QueryTreeSceneBuilder scene,
                               QueryTreeFlow flow,
                               IReadOnlyList<QueryTreeLink> links,
                               bool isSpacingEnforced)
    {
        Tree = tree;

        Scene = scene;

        Router = new QueryTreeRouter(scene.Nodes, scene.Containers, flow, isSpacingEnforced);

        foreach (var connection in scene.Connections)
        {
            Router.Add(connection, false);
        }

        var known = scene.Connections.Select(c => (c.Source, c.Row, c.Target, c.TargetRow)).ToHashSet();

        var ordered = links.OrderBy(l => !flow.IsData(l.Source, l.Target))
                           .ThenBy(l => l.Label is null)
                           .ThenBy(GetSpan);

        foreach (var link in ordered)
        {
            if (!tree.ById.ContainsKey(link.Source)
                || !tree.ById.ContainsKey(link.Target)
                || !known.Add((link.Source, link.Row, link.Target, link.TargetRow)))
            {
                continue;
            }

            if (link.Source == link.Target)
            {
                var loop = RouteLoop(link);

                AddRoute(loop);

                Loops.Add(loop);

                continue;
            }

            if (tree.IsLaneLink(link))
            {
                LaneLinks.Add(link);

                continue;
            }

            var route = RouteLink(link)!;

            AddRoute(route);

            Routes.Add(route);
        }
    }

    public QueryTreeRouter Router { get; }

    public List<QueryTreeLinkRoute> Routes { get; } = [];

    public IEnumerable<QueryTreeLine> Lines => Routes.SelectMany(r => r.Lines);

    private QueryTreeLayoutTree Tree { get; }

    private QueryTreeSceneBuilder Scene { get; }

    private List<QueryTreeLink> LaneLinks { get; } = [];

    private List<QueryTreeLinkRoute> Loops { get; } = [];

    public HashSet<QueryTreeConnection> GetConnections() => [.. Routes.Concat(Loops).Select(r => r.Connection)];

    public void RouteLaneLinks()
    {
        foreach (var link in LaneLinks)
        {
            var route = RouteByLane(link);

            AddRoute(route);

            Routes.Add(route);
        }
    }

    public QueryTreeLinkRoute? RouteLink(QueryTreeLink link, bool isRerouting = false)
    {
        var (source, target) = (Tree.ById[link.Source], Tree.ById[link.Target]);

        var (isRightExitOnly, isRightEntryOnly) = GetSides(link);

        var route = Router.Route(source.Node,
                                 link.Row,
                                 target.Node,
                                 link.IsDotted,
                                 isRightExitOnly,
                                 isRerouting,
                                 link.TargetRow,
                                 link.From,
                                 link.To,
                                 isRightEntryOnly);

        if (route is null && isRerouting)
        {
            return null;
        }

        var lines = GetStyled(route?.Lines ?? GetFallbackRoute(source.Node, link.Row, target.Node, link.TargetRow), link.IsDotted);

        var label = link.Label is { } text ? PlaceLabel(text, lines) : null;

        var connection = new QueryTreeConnection(link.Source,
                                                 link.Row,
                                                 link.Target,
                                                 route is null ? lines : GetStyled(route.Path, link.IsDotted),
                                                 source.Node.Rows.ElementAtOrDefault(link.Row)?.IsOutput == true,
                                                 link.IsDotted,
                                                 target.Node.IsOutside,
                                                 link.TargetRow,
                                                 link.From,
                                                 link.To);

        return new QueryTreeLinkRoute(link, lines, connection, label);
    }

    public bool HasSameSides(QueryTreeLink first, QueryTreeLink second) => GetSides(first) == GetSides(second);

    public void AddRoute(QueryTreeLinkRoute route)
    {
        if (route.Label is { } label)
        {
            Scene.Labels.Add(label);

            Router.AddLabel(label);
        }

        Scene.Lines.AddRange(route.Lines);

        Scene.Connections.Add(route.Connection);

        Router.Add(route.Connection, true);
    }

    public void RemoveRoute(QueryTreeLinkRoute route)
    {
        if (route.Label is { } label)
        {
            Scene.Labels.Remove(label);

            Router.RemoveLabel(label);
        }

        foreach (var line in route.Lines)
        {
            Scene.Lines.Remove(line);
        }

        Scene.Connections.Remove(route.Connection);

        Router.Remove(route.Connection);
    }

    public void ReplaceRoute(int index, QueryTreeLinkRoute route)
    {
        RemoveRoute(Routes[index]);

        AddRoute(route);

        Routes[index] = route;
    }

    private static List<QueryTreeLine> GetStyled(List<QueryTreeLine> lines, bool isDotted)
        => isDotted ? [.. lines.Select(l => l with { IsDotted = true })] : lines;

    private static IEnumerable<(double X, double Y, QueryTreeLabelAlign Align)> GetLabelSpots(QueryTreeLine line,
                                                                                              double width,
                                                                                              double height)
    {
        var (middleX, middleY) = ((line.X1 + line.X2) / 2, (line.Y1 + line.Y2) / 2);

        if (IsHorizontal(line) && Math.Abs(line.X2 - line.X1) >= width + 2 * LabelGap)
        {
            yield return (middleX - width / 2, line.Y1 - LabelOffset - height, QueryTreeLabelAlign.Centre);

            yield return (middleX - width / 2, line.Y1 + LabelOffset, QueryTreeLabelAlign.Centre);
        }
        else if (!IsHorizontal(line) && Math.Abs(line.Y2 - line.Y1) >= height + 2 * LabelGap)
        {
            yield return (line.X1 + LabelOffset, middleY - height / 2, QueryTreeLabelAlign.Left);

            yield return (line.X1 - LabelOffset - width, middleY - height / 2, QueryTreeLabelAlign.Right);
        }
    }

    private static bool IsRightRow(QueryTreeNode node, int row) => node.Rows.ElementAtOrDefault(row)?.IsRight == true;

    private static bool IsCollinear(QueryTreeLine first, QueryTreeLine second)
        => IsHorizontal(first) == IsHorizontal(second)
           && (IsHorizontal(first)
                   ? Math.Abs(first.Y1 - second.Y1) < 1 && Shares(first.X1, first.X2, second.X1, second.X2)
                   : Math.Abs(first.X1 - second.X1) < 1 && Shares(first.Y1, first.Y2, second.Y1, second.Y2));

    private static bool Shares(double a1, double a2, double b1, double b2)
        => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)) > 1;

    private static List<QueryTreeLine> GetRoute(double fromX, double fromY, double lane, double toX, double toY)
    {
        var route = new List<QueryTreeLine> { new(fromX, fromY, lane, fromY, false) };

        if (Math.Abs(toY - fromY) > Tolerance)
        {
            route.Add(new QueryTreeLine(lane, fromY, lane, toY, false));
        }

        route.Add(new QueryTreeLine(lane, toY, toX, toY, false));

        return route;
    }

    private QueryTreeLinkRoute RouteByLane(QueryTreeLink link)
    {
        var (source, target) = (Tree.ById[link.Source].Node, Tree.ById[link.Target].Node);

        var middle = source.Y + GetRowMiddle(source, link.Row);

        var turn = new QueryTreeNode
        {
            Id = LaneTurnId,
            Name = string.Empty,
            Detail = string.Empty,
            X = OutputLane - LaneTurnWidth,
            Y = middle - QueryTreeNode.HeaderHeight / 2,
            Width = LaneTurnWidth,
            Height = QueryTreeNode.HeaderHeight
        };

        var route = Router.Route(source, link.Row, turn, link.IsDotted, from: link.From, to: link.To, isRightEntryOnly: true);

        List<QueryTreeLine> path = route?.Path ?? [new QueryTreeLine(source.X, middle, OutputLane, middle, false)];

        var end = path[^1];

        var lines = GetStyled([.. path, new QueryTreeLine(end.X2, end.Y2, end.X2, target.Y + target.Height, false)], link.IsDotted);

        var connection = new QueryTreeConnection(link.Source,
                                                 link.Row,
                                                 link.Target,
                                                 lines,
                                                 source.Rows.ElementAtOrDefault(link.Row)?.IsOutput == true,
                                                 link.IsDotted,
                                                 target.IsOutside,
                                                 link.TargetRow,
                                                 link.From,
                                                 link.To);

        return new QueryTreeLinkRoute(link, lines, connection, null);
    }

    private QueryTreeLinkRoute RouteLoop(QueryTreeLink link)
    {
        var node = Tree.ById[link.Source].Node;

        var right = node.X + node.Width;

        var (fromY, toY) = (node.Y + GetRowMiddle(node, link.Row), node.Y + GetRowMiddle(node, link.TargetRow));

        var lines = GetRoute(right, fromY, right + LinkGap, right, toY);

        for (var attempt = 1; attempt < MaximumRouteTries && lines.Exists(r => Scene.Lines.Any(l => IsCollinear(l, r))); attempt++)
        {
            lines = GetRoute(right, fromY, right + LinkGap + attempt * LaneGap, right, toY);
        }

        var styled = GetStyled(lines, link.IsDotted);

        var connection = new QueryTreeConnection(link.Source,
                                                 link.Row,
                                                 link.Target,
                                                 styled,
                                                 node.Rows.ElementAtOrDefault(link.Row)?.IsOutput == true,
                                                 link.IsDotted,
                                                 node.IsOutside,
                                                 link.TargetRow,
                                                 link.From,
                                                 link.To);

        return new QueryTreeLinkRoute(link, styled, connection, null);
    }

    private (bool IsRightExitOnly, bool IsRightEntryOnly) GetSides(QueryTreeLink link)
    {
        var (source, target) = (Tree.ById[link.Source], Tree.ById[link.Target]);

        var isRightExitOnly = Tree.IsLeftRight && (source.IsOwned || IsRightRow(source.Node, link.Row));

        var isSameContainer = source.Container is { } container && target.Container == container;

        return (isRightExitOnly, Tree.IsLeftRight && (IsRightRow(target.Node, link.TargetRow) || (isRightExitOnly && isSameContainer)));
    }

    private double GetSpan(QueryTreeLink link)
    {
        if (!Tree.ById.TryGetValue(link.Source, out var source) || !Tree.ById.TryGetValue(link.Target, out var target))
        {
            return 0;
        }

        var (from, to) = (source.Node, target.Node);

        return Tree.IsLeftRight ? Math.Abs(from.Y - to.Y) : Math.Abs(from.X + from.Width / 2 - to.X - to.Width / 2);
    }

    private QueryTreeLabel? PlaceLabel(string text, IReadOnlyList<QueryTreeLine> route)
    {
        var (width, height) = (text.Length * LabelCharacterWidth + 2 * LabelPadding, LabelHeight);

        QueryTreeLabel? first = null;

        foreach (var line in route.OrderByDescending(GetLength))
        {
            foreach (var (x, y, align) in GetLabelSpots(line, width, height))
            {
                var label = new QueryTreeLabel(x, y, width, height, text, align);

                first ??= label;

                if (IsFree(label, route))
                {
                    return label;
                }
            }
        }

        return first;
    }

    private bool IsFree(QueryTreeLabel label, IReadOnlyList<QueryTreeLine> route)
    {
        var (left, top) = (label.X - LabelGap, label.Y - LabelGap);

        var (right, bottom) = (label.X + label.Width + LabelGap, label.Y + label.Height + LabelGap);

        bool IsOverlapping(double x, double y, double width, double height)
            => x < right && x + width > left && y < bottom && y + height > top;

        bool IsCrossing(QueryTreeLine line)
            => IsOverlapping(Math.Min(line.X1, line.X2),
                             Math.Min(line.Y1, line.Y2),
                             Math.Abs(line.X2 - line.X1),
                             Math.Abs(line.Y2 - line.Y1));

        return !Scene.Nodes.Any(n => IsOverlapping(n.X, n.Y, n.Width, n.Height))
               && !Scene.Containers.Values.Any(c => IsOverlapping(c.X, c.Y, c.Width, c.Height))
               && !Scene.Labels.Any(l => IsOverlapping(l.X, l.Y, l.Width, l.Height))
               && !Scene.Lines.Except(route).Any(IsCrossing);
    }

    private List<QueryTreeLine> GetFallbackRoute(QueryTreeNode source, int row, QueryTreeNode target, int targetRow)
    {
        var middle = source.Y + GetRowMiddle(source, row);

        var targetMiddle = target.Y + GetRowMiddle(target, targetRow);

        var isRight = target.X >= source.X + source.Width;

        var isLeft = !isRight && target.X + target.Width <= source.X;

        var fromX = isLeft ? source.X : source.X + source.Width;

        var toX = isRight ? target.X : target.X + target.Width;

        var step = isRight ? -LaneGap : LaneGap;

        var baseLane = isRight ? target.X - LaneGap : isLeft ? toX + LaneGap : Math.Max(fromX, toX) + LaneGap;

        for (var attempt = 0; attempt < MaximumRouteTries; attempt++)
        {
            var fromY = middle + QueryTreeRouter.GetPort(attempt / 6);

            var toY = targetMiddle + QueryTreeRouter.GetPort(attempt % 3 + 1);

            var lane = baseLane + step * (attempt % 6);

            var route = GetRoute(fromX, fromY, lane, toX, toY);

            if (route.All(r => !Scene.Lines.Any(l => IsCollinear(l, r))))
            {
                return route;
            }
        }

        return GetRoute(fromX, middle, baseLane, toX, targetMiddle);
    }
}
