using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeLayout
{
    public const double HeaderHeight = QueryTreeNode.HeaderHeight;

    public const double RowGap = 12;

    public const double ColumnGap = 20;

    public const double Margin = 16;

    public const double LaneGap = 6;

    public const double OwnedIndent = 24;

    public const double OwnedLaneGap = 12;

    public const double PanelPadding = 6;

    public const double ContainerMargin = 8;

    public const double LinkGap = 12;

    public const double OutputLane = Margin + LinkGap;

    public const double OutputGutter = 3 * LinkGap;

    private QueryTreeLayout(IReadOnlyList<QueryTreeLayoutItem> items,
                            IReadOnlyList<QueryTreeLink> links,
                            QueryTreeDirection direction,
                            QueryTreeLineage lineage,
                            bool hasData,
                            HashSet<long> outputs,
                            HashSet<long> corners,
                            ILogger logger)
    {
        Links = links;

        Logger = logger;

        Lineage = lineage;

        Flow = new QueryTreeFlow([.. items.Select(i => i.Node)], lineage, hasData);

        Tree = new QueryTreeLayoutTree(items, direction == QueryTreeDirection.LeftRight, outputs, corners, Flow.HasData);

        Scene = new QueryTreeSceneBuilder([.. items.Select(i => i.Node)]) { Splits = Tree.Splits };

        Placer = new QueryTreePlacer(Tree, Scene);

        Measurer = new QueryTreeMeasurer(Tree, Placer, Scene);

        Gutter = links.Any(Tree.IsLaneLink) ? OutputGutter : 0;
    }

    private IReadOnlyList<QueryTreeLink> Links { get; }

    private QueryTreeLineage Lineage { get; }

    private QueryTreeFlow Flow { get; }

    private QueryTreeLayoutTree Tree { get; }

    private QueryTreeSceneBuilder Scene { get; }

    private QueryTreePlacer Placer { get; }

    private QueryTreeMeasurer Measurer { get; }

    private double Gutter { get; }

    private double BandHeight { get; set; }

    private ILogger Logger { get; }

    private int RoutePasses { get; set; }

    public static QueryTreeScene Build(List<QueryTreeLayoutItem> items,
                                       int focus = -1,
                                       List<QueryTreeLink>? links = null,
                                       QueryTreeDirection direction = QueryTreeDirection.TopDown,
                                       QueryTreeLineage? lineage = null,
                                       bool hasData = false,
                                       ILogger? logger = null)
    {
        if (items.Count == 0)
        {
            return QueryTreeScene.Empty;
        }

        logger ??= NullLogger.Instance;

        var start = logger.IsEnabled(LogLevel.Debug) ? Stopwatch.GetTimestamp() : 0;

        QueryTreeNodeSizer.Size(items);

        links ??= [];

        var branches = GetBranches(items);

        var nodeLinks = links.Select(l => new QueryTreeEdge(l.Source, l.Row, l.Target, l.Label, l.TargetRow, l.IsDotted)).ToList();

        var outputs = direction == QueryTreeDirection.LeftRight ? FindOutputs(items, links) : [];

        foreach (var item in items.Where(i => outputs.ContainsKey(i.Node.Id)))
        {
            item.Node.Container = outputs[item.Node.Id];
        }

        (items, links) = MoveUnder(items, links, outputs, true);

        var corners = direction == QueryTreeDirection.LeftRight ? FindCorners(items) : [];

        (items, links) = MoveUnder(items, links, corners, false);

        var layout = new QueryTreeLayout(items,
                                         links,
                                         direction,
                                         lineage ?? QueryTreeLineage.Empty,
                                         hasData,
                                         [.. outputs.Keys],
                                         [.. corners.Keys],
                                         logger);

        var scene = layout.BuildScene(focus, branches, nodeLinks);

        if (logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug("Query tree layout took {Elapsed:0.0} ms: {Boxes} boxes, {Links} links, {Passes} routing passes, "
                            + "{Connections} connections, {Hops} hops",
                            Stopwatch.GetElapsedTime(start).TotalMilliseconds,
                            items.Count,
                            links.Count,
                            layout.RoutePasses,
                            scene.Connections.Count,
                            scene.Hops.Length);
        }

        return scene;
    }

    public static QueryTreeScene Place(QueryTreeScene laidOut,
                                       IEnumerable<QueryTreeNode> nodes,
                                       QueryTreeLineage? lineage = null)
    {
        var current = new Dictionary<long, QueryTreeNode>();

        foreach (var node in nodes)
        {
            current.TryAdd(node.Id, node);
        }

        return laidOut.With([.. laidOut.Nodes.Select(n => MoveTo(current[n.Id], n))],
                            lineage,
                            containers: [.. laidOut.Containers.Select(c => GetContainer(c, current))]);
    }

    private static QueryTreeContainer GetContainer(QueryTreeContainer container, Dictionary<long, QueryTreeNode> current)
        => !container.IsPanel && current.TryGetValue(container.Node, out var root)
            ? container with { Watch = root.ContainerWatch }
            : container;

    private static QueryTreeNode MoveTo(QueryTreeNode node, QueryTreeNode laidOut)
    {
        node.X = laidOut.X;

        node.Y = laidOut.Y;

        node.Width = laidOut.Width;

        node.Height = laidOut.Height;

        for (var index = 0; index < node.Rows.Count; index++)
        {
            node.Rows[index].IsVertical = laidOut.Rows[index].IsVertical;
        }

        return node;
    }

    private static (List<QueryTreeLayoutItem> Items, List<QueryTreeLink> Links) MoveUnder(List<QueryTreeLayoutItem> items,
                                                                                         List<QueryTreeLink> links,
                                                                                         Dictionary<long, long> moved,
                                                                                         bool isRowKept)
        => ([.. items.Select(i => moved.TryGetValue(i.Node.Id, out var root) ? i with { Parent = root, Row = isRowKept ? i.Row : -1 } : i)],
            [.. items.Where(i => moved.ContainsKey(i.Node.Id)).Select(i => new QueryTreeLink(i.Parent, i.Row, i.Node.Id)), .. links]);

    private static List<QueryTreeEdge> GetBranches(IReadOnlyList<QueryTreeLayoutItem> items)
    {
        var ids = items.Select(i => i.Node.Id).ToHashSet();

        return [.. items.Where(i => i.Parent != i.Node.Id && ids.Contains(i.Parent))
                        .Select(i => new QueryTreeEdge(i.Parent, i.Row, i.Node.Id))];
    }

    private static Dictionary<long, long> FindOutputs(IReadOnlyList<QueryTreeLayoutItem> items,
                                                      IReadOnlyList<QueryTreeLink> links)
    {
        var nodes = items.DistinctBy(i => i.Node.Id).ToDictionary(i => i.Node.Id, i => i.Node);

        var parents = items.DistinctBy(i => i.Node.Id).ToDictionary(i => i.Node.Id, i => i.Parent);

        var parentNodes = items.Select(i => i.Parent).ToHashSet();

        var outputs = new Dictionary<long, long>();

        foreach (var item in items.Where(i => i is { IsOwned: true, IsRight: true, Row: >= 0 } && !parentNodes.Contains(i.Node.Id)))
        {
            var containers = links.Where(l => l.Source == item.Node.Id && l.Target != item.Node.Id && nodes.ContainsKey(l.Target))
                                  .Select(l => nodes[l.Target].Container)
                                  .Distinct()
                                  .ToList();

            if (containers is [{ } container]
                && container != item.Node.Container
                && nodes.ContainsKey(container)
                && IsUnder(parents, container, item.Parent))
            {
                outputs[item.Node.Id] = container;
            }
        }

        return outputs;
    }

    private static Dictionary<long, long> FindCorners(IReadOnlyList<QueryTreeLayoutItem> items)
    {
        var parents = items.DistinctBy(i => i.Node.Id).ToDictionary(i => i.Node.Id, i => i.Parent);

        return items.DistinctBy(i => i.Node.Id)
                    .Where(i => i.Node is { IsBottomRight: true, Container: { } container }
                                && container != i.Node.Id
                                && parents.ContainsKey(container)
                                && IsUnder(parents, i.Node.Id, container))
                    .ToDictionary(i => i.Node.Id, i => i.Node.Container!.Value);
    }

    private static bool IsUnder(Dictionary<long, long> parents, long node, long ancestor)
    {
        for (var depth = 0; depth < parents.Count && parents.TryGetValue(node, out var parent); depth++)
        {
            if (parent == ancestor)
            {
                return true;
            }

            node = parent;
        }

        return false;
    }

    private QueryTreeScene BuildScene(int focus, List<QueryTreeEdge> branches, List<QueryTreeEdge> nodeLinks)
    {
        var planner = new QueryTreeOwnedSetPlanner(Tree, Links);

        planner.SetRightPlaced();

        ArrangeNodes();

        var spacer = new QueryTreeSpacer(Tree, Scene);

        var trial = new QueryTreeLinkLayout(Tree, Scene, Flow, Links, false);

        if (spacer.AddSpace(trial.Lines, trial.Loops) | spacer.AddEdgeSpace(trial.Routes))
        {
            ArrangeNodes();
        }

        if (spacer.AlignColumns())
        {
            ArrangeNodes();
        }

        planner.Order();

        var size = ArrangeNodes();

        var linkLayout = RouteLinks(false, "first");

        var isStalkProtected = spacer.IsSqueezed(linkLayout.GetConnections());

        if (isStalkProtected)
        {
            spacer.AddSideSpace(linkLayout.GetConnections());

            size = ArrangeNodes();

            linkLayout = RouteLinks(true, "squeezed stalks");
        }

        Scene.SetContainers(isFinal: true);

        if (linkLayout.CrossesHeader())
        {
            foreach (var route in linkLayout.Routes.Concat(linkLayout.Loops))
            {
                linkLayout.RemoveRoute(route);
            }

            linkLayout = RouteLinks(isStalkProtected, "crossed header");
        }

        return Scene.Build(size.Width, size.Height, focus, Lineage, linkLayout.GetConnections(), branches, nodeLinks, BandHeight);
    }

    private QueryTreeLinkLayout RouteLinks(bool isStalkProtected, string pass)
    {
        RoutePasses++;

        var start = Stopwatch.GetTimestamp();

        var layout = new QueryTreeLinkLayout(Tree, Scene, Flow, Links, true, isStalkProtected);

        var (routed, expansions) = (Stopwatch.GetTimestamp(), layout.Router.Expansions);

        new QueryTreeLinkRefiner(layout, Flow, Tree.EndLead, Logger).Refine();

        var refined = Stopwatch.GetTimestamp();

        layout.RouteLaneLinks();

        if (Logger.IsEnabled(LogLevel.Debug))
        {
            Logger.LogDebug("Route links ({Pass}) took {Elapsed:0.0} ms: route {Route:0.0} ms, refine {Refine:0.0} ms, "
                            + "lane links {Lanes:0.0} ms, {Routes} routes, {Loops} loops, {Expansions} expansions "
                            + "({Refining} refining)",
                            pass,
                            Stopwatch.GetElapsedTime(start).TotalMilliseconds,
                            Stopwatch.GetElapsedTime(start, routed).TotalMilliseconds,
                            Stopwatch.GetElapsedTime(routed, refined).TotalMilliseconds,
                            Stopwatch.GetElapsedTime(refined).TotalMilliseconds,
                            layout.Routes.Count,
                            layout.Loops.Count,
                            layout.Router.Expansions,
                            layout.Router.Expansions - expansions);
        }

        return layout;
    }

    private (double Width, double Height) ArrangeNodes()
    {
        Scene.Clear();

        var band = ArrangeBand();

        BandHeight = band.Height;

        var size = Tree.IsLeftRight ? ArrangeDown(band.Height) : ArrangeAcross(band.Height);

        Scene.SetContainers();

        return (Math.Max(band.Width, size.Width), Math.Max(band.Height, size.Height));
    }

    private (double Width, double Height) ArrangeBand()
    {
        if (Tree.BandRoots.Count == 0)
        {
            return (0, 0);
        }

        var left = Margin;

        var height = 0d;

        foreach (var root in Tree.BandRoots)
        {
            left += root.Before;

            Measurer.Measure(root);

            Placer.Place(root, left, Margin + root.Above);

            left += root.Width + ColumnGap;

            height = Math.Max(height, root.Above + root.Height);
        }

        return (left - ColumnGap + Margin, height + Margin * 2);
    }

    private (double Width, double Height) ArrangeAcross(double bandHeight)
    {
        var left = Margin + Gutter;

        var top = bandHeight + Margin;

        var height = 0d;

        foreach (var root in Tree.Roots)
        {
            left += root.Before;

            Measurer.Measure(root);

            Placer.Place(root, left, top + root.Above);

            left += root.Width + ColumnGap;

            height = Math.Max(height, root.Above + root.Height);
        }

        return (left - ColumnGap + Margin, bandHeight + height + Margin * 2);
    }

    private (double Width, double Height) ArrangeDown(double bandHeight)
    {
        var top = bandHeight + Margin;

        var width = 0d;

        foreach (var root in Tree.Roots)
        {
            top += root.Above;

            Measurer.Measure(root);

            Placer.Place(root, Margin + Gutter + root.Before, top);

            top += root.Height + ColumnGap;

            width = Math.Max(width, root.Before + root.Width);
        }

        return (Gutter + width + Margin * 2, top - ColumnGap + Margin);
    }
}
