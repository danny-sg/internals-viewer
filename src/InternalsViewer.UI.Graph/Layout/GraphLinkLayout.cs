using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using static InternalsViewer.UI.Graph.Layout.GraphGeometry;
using static InternalsViewer.UI.Graph.Layout.GraphLayout;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed class GraphLinkLayout
{
    private const int MaximumRouteTries = 24;

    private const double LabelCharacterWidth = 5.6;

    private const double LabelPadding = 2;

    private const double LabelHeight = 16;

    private const double LabelGap = 4;

    private const double LabelOffset = 2;

    private const long LaneTurnId = long.MinValue;

    private const double LaneTurnWidth = 1;

    private static readonly (int Exit, int Entry)[] LoopPorts = [(0, 0), (1, 0), (0, 1), (2, 0), (0, 2), (1, 1), (2, 2), (1, 2), (2, 1)];

    public GraphLinkLayout(GraphLayoutTree tree,
                           GraphSceneBuilder scene,
                           GraphFlow flow,
                           IReadOnlyList<GraphLink> links,
                           bool isSpacingEnforced,
                           bool isStalkProtected = false,
                           GraphSearchBuffer? buffer = null)
    {
        Tree = tree;

        Spacer = new GraphSpacer(tree, scene);

        Scene = scene;

        Router = new GraphRouter(scene.Nodes,
                                 scene.Containers,
                                 flow,
                                 isSpacingEnforced,
                                 scene.Splits,
                                 isStalkProtected ? tree.SideClearance : null,
                                 buffer);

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
                if (RouteLoop(link) is not { } loop)
                {
                    System.Diagnostics.Trace.TraceWarning($"No graph loop from {link.Source}:{link.Row} to row {link.TargetRow}");

                    continue;
                }

                AddRoute(loop);

                Loops.Add(loop);

                continue;
            }

            if (tree.IsLaneLink(link))
            {
                LaneLinks.Add(link);

                continue;
            }

            if (RouteLink(link) is not { } route)
            {
                System.Diagnostics.Trace.TraceWarning($"No graph route from {link.Source}:{link.Row} to {link.Target}:{link.TargetRow}");

                continue;
            }

            AddRoute(route);

            Routes.Add(route);
        }
    }

    public GraphRouter Router { get; }

    public GraphSpacer Spacer { get; }

    public List<GraphLinkRoute> Routes { get; } = [];

    public IEnumerable<GraphLine> Lines => Routes.SelectMany(r => r.Lines);

    public List<GraphLinkRoute> Loops { get; } = [];

    private GraphLayoutTree Tree { get; }

    private GraphSceneBuilder Scene { get; }

    private List<GraphLink> LaneLinks { get; } = [];

    public HashSet<GraphConnection> GetConnections() => [.. Routes.Concat(Loops).Select(r => r.Connection)];

    internal bool CrossesHeader()
        => Scene.Containers.Values.Where(c => c.HasHeader)
                .Select(GraphRouter.GetHeaderArea)
                .Any(a => Routes.Concat(Loops).Any(r => r.Connection.Lines.Any(l => !IsHorizontal(l) && a.Intersects(GetBounds(l)))));

    public void RouteLaneLinks()
    {
        foreach (var link in LaneLinks)
        {
            if (RouteByLane(link) is not { } route)
            {
                System.Diagnostics.Trace.TraceWarning(
                    $"No graph output lane from {link.Source}:{link.Row} to {link.Target}:{link.TargetRow}");

                continue;
            }

            AddRoute(route);

            Routes.Add(route);
        }
    }

    public GraphLinkRoute? RouteLink(GraphLink link, bool isRerouting = false)
    {
        var (source, target) = (Tree.ById[link.Source], Tree.ById[link.Target]);

        var (isRightExitOnly, isRightEntryOnly, isLeftExitOnly) = GetSides(link);

        var route = Router.Route(link, source.Node, target.Node, isRightExitOnly, isRightEntryOnly, isRerouting, isLeftExitOnly);

        if (route is null)
        {
            return null;
        }

        var lines = GetStyled(route.Lines, link.IsDotted);

        var path = GetStyled(route.Path, link.IsDotted);

        var label = link.Label is { } text ? PlaceLabel(text, lines.Count > 0 ? lines : path) : null;

        return new GraphLinkRoute(link, lines, CreateConnection(link, source.Node, path), label, route.Start);
    }

    public bool HasSameSides(GraphLink first, GraphLink second) => GetSides(first) == GetSides(second);

    public void AddRoute(GraphLinkRoute route)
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

    public void RemoveRoute(GraphLinkRoute route)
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

    public void ReplaceRoute(int index, GraphLinkRoute route)
    {
        RemoveRoute(Routes[index]);

        AddRoute(route);

        Routes[index] = route;
    }

    private static GraphConnection CreateConnection(GraphLink link, GraphNode source, IReadOnlyList<GraphLine> lines)
        => new(link.Source,
               link.Row,
               link.Target,
               lines,
               source.Rows.ElementAtOrDefault(link.Row).IsOutput,
               link.IsDotted,
               link.TargetRow,
               link.From,
               link.To,
               source.Rows.ElementAtOrDefault(link.Row).IsCopy);

    private static List<GraphLine> GetStyled(List<GraphLine> lines, bool isDotted)
        => isDotted ? [.. lines.Select(l => l with { IsDotted = true })] : lines;

    private static IEnumerable<(double X, double Y, GraphLabelAlign Align)> GetLabelSpots(GraphLine line,
                                                                                          double width,
                                                                                          double height)
    {
        var (middleX, middleY) = ((line.X1 + line.X2) / 2, (line.Y1 + line.Y2) / 2);

        if (IsHorizontal(line) && Math.Abs(line.X2 - line.X1) >= width + 2 * LabelGap)
        {
            yield return (middleX - width / 2, line.Y1 - LabelOffset - height, GraphLabelAlign.Centre);

            yield return (middleX - width / 2, line.Y1 + LabelOffset, GraphLabelAlign.Centre);
        }
        else if (!IsHorizontal(line) && Math.Abs(line.Y2 - line.Y1) >= height + 2 * LabelGap)
        {
            yield return (line.X1 + LabelOffset, middleY - height / 2, GraphLabelAlign.Left);

            yield return (line.X1 - LabelOffset - width, middleY - height / 2, GraphLabelAlign.Right);
        }
    }

    private static bool IsRightRow(GraphNode node, int row) => node.Rows.ElementAtOrDefault(row).IsRight;

    private static bool IsLeftRow(GraphNode node, int row) => node.Rows.ElementAtOrDefault(row).IsLeft;

    private static bool IsCollinear(GraphLine first, GraphLine second)
        => IsHorizontal(first) == IsHorizontal(second)
           && (IsHorizontal(first)
                   ? Math.Abs(first.Y1 - second.Y1) < 1 && Shares(first.X1, first.X2, second.X1, second.X2)
                   : Math.Abs(first.X1 - second.X1) < 1 && Shares(first.Y1, first.Y2, second.Y1, second.Y2));

    private static bool Shares(double a1, double a2, double b1, double b2)
        => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)) > 1;

    private static bool IsShared(GraphConnection connection, GraphLink link)
        => (connection.Source == link.Source && connection.Row == link.Row)
           || (connection.Target == link.Target && connection.TargetRow == link.TargetRow);

    private static List<GraphLine> GetRoute(double fromX, double fromY, double lane, double toX, double toY)
    {
        var route = new List<GraphLine> { new(fromX, fromY, lane, fromY) };

        if (Math.Abs(toY - fromY) > Tolerance)
        {
            route.Add(new GraphLine(lane, fromY, lane, toY));
        }

        route.Add(new GraphLine(lane, toY, toX, toY));

        return route;
    }

    private GraphLinkRoute? RouteByLane(GraphLink link)
    {
        var (source, target) = (Tree.ById[link.Source].Node, Tree.ById[link.Target].Node);

        var middle = source.Y + GetRowMiddle(source, link.Row);

        var turn = new GraphNode
        {
            Id = LaneTurnId,
            X = OutputLane - LaneTurnWidth,
            Y = middle - GraphNode.HeaderHeight / 2,
            Width = LaneTurnWidth,
            Height = GraphNode.HeaderHeight
        };

        var route = Router.Route(link with { Target = LaneTurnId, TargetRow = -1 }, source, turn, isRightEntryOnly: true);

        List<GraphLine> path = route?.Path ?? [new GraphLine(source.X, middle, OutputLane, middle)];

        var end = path[^1];

        var lines = GetStyled([.. path, new GraphLine(end.X2, end.Y2, end.X2, target.Y + target.Height)], link.IsDotted);

        if (lines.Any(Router.CrossesHeader))
        {
            return RouteLink(link);
        }

        lines = GetLaneJoin(CreateConnection(link, source, lines), lines);

        return new GraphLinkRoute(link, lines, CreateConnection(link, source, lines), null);
    }

    private List<GraphLine> GetLaneJoin(GraphConnection connection, List<GraphLine> lines)
    {
        var (lane, entry, top) = (lines[^1].X1, lines[^1].Y1, lines[^1].Y2);

        var best = lines;

        var (bestCrossings, bestCost) = Router.GetCost(connection, lines);

        for (var index = 0; index < lines.Count - 2; index++)
        {
            var line = lines[index];

            if (!IsHorizontal(line) || line.X2 >= line.X1 || line.X2 <= lane + Tolerance || line.Y1 <= top)
            {
                continue;
            }

            List<GraphLine> added = [line with { X1 = line.X2, X2 = lane }];

            if (line.Y1 > entry + Tolerance)
            {
                added.Add(new GraphLine(lane, line.Y1, lane, entry, line.IsDotted));
            }

            if (added.Any(Router.CrossesHeader) || !Router.IsClear(connection, added))
            {
                continue;
            }

            List<GraphLine> joined =
                [.. lines.Take(index), line with { X2 = lane }, new GraphLine(lane, line.Y1, lane, top, line.IsDotted)];

            var (crossings, cost) = Router.GetCost(connection, joined);

            if (GraphLinkRefiner.IsBetter(crossings, cost, bestCrossings, bestCost))
            {
                (best, bestCrossings, bestCost) = (joined, crossings, cost);
            }
        }

        return best;
    }

    private GraphLinkRoute? RouteLoop(GraphLink link)
    {
        var node = Tree.ById[link.Source].Node;

        var right = node.X + node.Width;

        var (fromY, toY) = (node.Y + GetRowMiddle(node, link.Row), node.Y + GetRowMiddle(node, link.TargetRow));

        var shared = Scene.Connections.Where(c => IsShared(c, link)).SelectMany(c => c.Lines).ToHashSet();

        var lines = FindLoop(right, fromY, toY, shared)
                    ?? GetRoute(right, fromY, right + MaximumRouteTries * LinkGap, right, toY);

        if (lines.Exists(Router.CrossesHeader))
        {
            return null;
        }

        var styled = GetStyled(lines, link.IsDotted);

        return new GraphLinkRoute(link, styled, CreateConnection(link, node, styled), null);
    }

    internal (bool IsRightExitOnly, bool IsRightEntryOnly, bool IsLeftExitOnly) GetSides(GraphLink link)
    {
        var (source, target) = (Tree.ById[link.Source], Tree.ById[link.Target]);

        var isLeftExitOnly = Tree.IsLeftRight && (IsLeftRow(source.Node, link.Row) || Tree.IsLeavingSplit(source, target));

        var isRightExitOnly = Tree.IsLeftRight && !isLeftExitOnly && (source.IsOwned || IsRightRow(source.Node, link.Row));

        var isSameContainer = source.Container is { } container && target.Container == container;

        return (isRightExitOnly,
                Tree.IsLeftRight && (IsRightRow(target.Node, link.TargetRow) || (isRightExitOnly && isSameContainer)),
                isLeftExitOnly);
    }

    private double GetSpan(GraphLink link)
    {
        if (!Tree.ById.TryGetValue(link.Source, out var source) || !Tree.ById.TryGetValue(link.Target, out var target))
        {
            return 0;
        }

        var (from, to) = (source.Node, target.Node);

        return Tree.IsLeftRight ? Math.Abs(from.Y - to.Y) : Math.Abs(from.X + from.Width / 2 - to.X - to.Width / 2);
    }

    private GraphLabel? PlaceLabel(string text, IReadOnlyList<GraphLine> route)
    {
        var (width, height) = (text.Length * LabelCharacterWidth + 2 * LabelPadding, LabelHeight);

        GraphLabel? first = null;

        foreach (var line in route.OrderByDescending(GetLength))
        {
            foreach (var (x, y, align) in GetLabelSpots(line, width, height))
            {
                if (x < 0 || y < 0)
                {
                    continue;
                }

                var label = new GraphLabel(x, y, width, height, text, align, line);

                first ??= label;

                if (IsFree(label, route))
                {
                    return label;
                }
            }
        }

        return first;
    }

    private List<GraphLine>? FindLoop(double right, double fromY, double toY, HashSet<GraphLine> shared)
    {
        for (var attempt = 0; attempt < MaximumRouteTries; attempt++)
        {
            var lane = right + (attempt + 1) * LinkGap;

            foreach (var (exit, entry) in LoopPorts)
            {
                var lines = GetRoute(right, fromY + GraphRouter.GetPort(exit), lane, right, toY + GraphRouter.GetPort(entry));

                if (!IsTaken(lines, shared) && !lines.Exists(Router.CrossesHeader))
                {
                    return lines;
                }
            }
        }

        return null;
    }

    private bool IsTaken(List<GraphLine> lines, HashSet<GraphLine> shared)
        => lines.Exists(r => Scene.Lines.Any(l => !shared.Contains(l) && IsCollinear(l, r)));

    private bool IsFree(GraphLabel label, IReadOnlyList<GraphLine> route)
    {
        var area = new GraphArea(label.X - LabelGap,
                                 label.Y - LabelGap,
                                 label.X + label.Width + LabelGap,
                                 label.Y + label.Height + LabelGap);

        return !Scene.Nodes.Any(n => area.Intersects(GetBounds(n)))
               && !Scene.Containers.Values.Any(c => area.Intersects(GetBounds(c)))
               && !Scene.Labels.Any(l => area.Intersects(GetBounds(l)))
               && !Scene.Lines.Except(route).Any(l => area.Intersects(GetBounds(l)));
    }

}
