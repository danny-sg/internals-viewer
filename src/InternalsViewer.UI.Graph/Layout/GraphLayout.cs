using System.Diagnostics;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.UI.Graph.Layout;

public sealed class GraphLayout
{
    public const double HeaderHeight = GraphNode.HeaderHeight;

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

    public const double FoldedHeight = GraphNode.ContainerHeaderHeight - 2 * PanelPadding;

    private GraphLayout(IReadOnlyList<GraphItem> items,
                        IReadOnlyList<GraphLink> links,
                        GraphDirection direction,
                        GraphFlow flow,
                        ILogger logger,
                        GraphSearchBuffer buffer)
    {
        SearchBuffer = buffer;

        Logger = logger;

        Flow = flow;

        Tree = new GraphLayoutTree(items, direction == GraphDirection.LeftRight, Flow.HasData);

        Links = [.. links, .. Tree.DroppedLinks];

        Scene = new GraphSceneBuilder([.. items.Select(i => i.Node)]) { Splits = Tree.Splits };

        Placer = new GraphPlacer(Tree, Scene);

        Measurer = new GraphMeasurer(Tree, Placer, Scene);

        Gutter = links.Any(Tree.IsLaneLink) ? OutputGutter : 0;
    }

    private IReadOnlyList<GraphLink> Links { get; }

    private GraphFlow Flow { get; }

    private GraphLayoutTree Tree { get; }

    private GraphSceneBuilder Scene { get; }

    private GraphPlacer Placer { get; }

    private GraphMeasurer Measurer { get; }

    private double Gutter { get; }

    private double BandHeight { get; set; }

    private ILogger Logger { get; }

    private int RoutePasses { get; set; }

    private GraphSearchBuffer SearchBuffer { get; }

    public static GraphScene Build(GraphLayoutInput input, ILogger? logger = null, GraphSearchBuffer? buffer = null)
    {
        if (input.Items.Count == 0)
        {
            return GraphScene.Empty;
        }

        logger ??= NullLogger.Instance;

        var start = logger.IsEnabled(LogLevel.Debug) ? Stopwatch.GetTimestamp() : 0;

        var items = input.CopyItems();

        var links = input.Links;

        var shared = buffer is not null && buffer.Gate.TryEnter() ? buffer : null;

        try
        {
            var layout = new GraphLayout(items, links, input.Direction, input.Flow, logger, shared ?? new GraphSearchBuffer());

            var scene = layout.BuildScene();

            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug("Graph layout took {Elapsed:0.0} ms: {Boxes} boxes, {Links} links, {Passes} routing passes, "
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
        finally
        {
            shared?.Gate.Exit();
        }
    }

    private GraphScene BuildScene()
    {
        var planner = new GraphOwnedSetPlanner(Tree, Links);

        planner.SetRightPlaced();

        ArrangeNodes();

        var spacer = new GraphSpacer(Tree, Scene);

        var trial = new GraphLinkLayout(Tree, Scene, Flow, Links, false, buffer: SearchBuffer);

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

        return Scene.Build(size.Width, size.Height, linkLayout.GetConnections(), BandHeight);
    }

    private GraphLinkLayout RouteLinks(bool isStalkProtected, string pass)
    {
        RoutePasses++;

        var start = Stopwatch.GetTimestamp();

        var layout = new GraphLinkLayout(Tree, Scene, Flow, Links, true, isStalkProtected, SearchBuffer);

        var (routed, expansions) = (Stopwatch.GetTimestamp(), layout.Router.Expansions);

        new GraphLinkRefiner(layout, Flow, Tree.EndLead, Logger).Refine();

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
