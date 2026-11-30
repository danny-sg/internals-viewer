using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeRouterTests
{
    private const long PanelId = 7;

    [Fact]
    public void A_Line_In_A_Container_Passes_Straight_Over_A_Node_Nine_Pixels_Below_It()
    {
        var source = Node(1, 0, 0);

        var below = Node(2, 160, 20);

        var target = Node(3, 400, 0);

        var containers = new Dictionary<long, QueryTreePanel> { [PanelId] = new(-6, -6, 512, 72) };

        var route = new QueryTreeRouter([source, below, target], 12, containers).Route(source, -1, target);

        Assert.Equal([(100d, 11d, 400d, 11d)], route?.Lines.Select(l => (l.X1, l.Y1, l.X2, l.Y2)) ?? []);
    }

    [Fact]
    public void A_Line_Between_Two_Nodes_In_A_Container_Stays_Inside_It()
    {
        var source = Node(1, 100, 200);

        var wall = Node(2, 240, 194, 300);

        var target = Node(3, 400, 200);

        var containers = new Dictionary<long, QueryTreePanel> { [PanelId] = new(94, 188, 412, 400) };

        var route = new QueryTreeRouter([source, wall, target], 12, containers).Route(source, -1, target);

        Assert.DoesNotContain(route?.Lines ?? [], l => Math.Min(l.Y1, l.Y2) < 188 || Math.Min(l.X1, l.X2) < 94);
    }

    [Fact]
    public void A_Link_Keeps_Two_Lanes_Clear_Of_A_Data_Link_Beside_It()
    {
        var (dataSource, source) = (Node(1, 0, 0), Node(2, 0, 60));

        var (dataTarget, target) = (Node(3, 400, 300), Node(4, 400, 360));

        QueryTreeNode[] nodes = [dataSource, source, dataTarget, target];

        var router = new QueryTreeRouter(nodes, 12, new Dictionary<long, QueryTreePanel>(), Flow(nodes, 1, 3));

        var dataRoute = router.Route(dataSource, -1, dataTarget)!;

        router.Add(new QueryTreeConnection(1, -1, 3, dataRoute.Path), true);

        var route = router.Route(source, -1, target)!;

        var lanes = (dataRoute.Lines.Single(IsVertical).X1, route.Lines.Single(IsVertical).X1);

        Assert.True(Math.Abs(lanes.Item1 - lanes.Item2) >= 24);
    }

    [Fact]
    public void A_Link_To_A_Row_Enters_The_Target_Beside_That_Row()
    {
        var source = Node(1, 0, 0);

        var target = Node(2, 400, 0, 100);

        var route = new QueryTreeRouter([source, target], 12, new Dictionary<long, QueryTreePanel>())
            .Route(source, -1, target, targetRow: 2);

        var end = route!.Lines[^1];

        Assert.Equal((400d, 72d), (end.X2, end.Y2));
    }

    [Fact]
    public void A_Row_With_Every_Right_Port_Taken_Still_Gets_A_Route()
    {
        var source = Node(1, 0, 0);

        var other = Node(2, 400, 0);

        var target = Node(3, 400, 300);

        var router = new QueryTreeRouter([source, other, target], 12, new Dictionary<long, QueryTreePanel>());

        foreach (var y in new[] { 27d, 32d, 37d })
        {
            router.Add(new QueryTreeConnection(1, 0, 2, [new QueryTreeLine(100, y, 400, y, false)]), true);
        }

        Assert.NotNull(router.Route(source, 0, target, isRightExitOnly: true));
    }

    [Theory]
    [InlineData(306, false)]
    [InlineData(330, true)]
    public void A_Line_Is_Not_Clear_When_Another_Route_Ends_Just_Before_It_On_The_Same_Line(double start, bool expected)
    {
        var (source, other, target, end) = (Node(1, 0, 400), Node(2, 0, 600), Node(3, 600, 400), Node(4, 600, 600));

        var router = new QueryTreeRouter([source, other, target, end], 12, new Dictionary<long, QueryTreePanel>());

        router.Add(new QueryTreeConnection(2, -1, 4, [new QueryTreeLine(200, 100, 300, 100, false)]), true);

        var isClear = router.IsClear(new QueryTreeConnection(1, -1, 3, []), [new QueryTreeLine(start, 100, 400, 100, false)]);

        Assert.Equal(expected, isClear);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Data_Link_Has_A_Straight_Lead_Long_Enough_For_An_Arrowhead_Where_The_Data_Arrives(bool isIntoSource)
    {
        var (source, target) = (Node(1, 0, 0), Node(2, 400, 300));

        QueryTreeNode[] nodes = [source, target];

        var flow = isIntoSource ? Flow(nodes, 2, 1) : Flow(nodes, 1, 2);

        var router = new QueryTreeRouter(nodes, 12, new Dictionary<long, QueryTreePanel>(), flow);

        var route = router.Route(source, -1, target)!;

        var lead = isIntoSource ? route.Lines[0] : route.Lines[^1];

        Assert.True(Math.Abs(lead.X2 - lead.X1) + Math.Abs(lead.Y2 - lead.Y1) >= 12);
    }

    [Theory]
    [InlineData(390, false)]
    [InlineData(386, true)]
    public void A_Line_Is_Not_Clear_In_Front_Of_The_Arrowhead_On_A_Data_Link(double x, bool expected)
    {
        var (source, target, other, end) = (Node(1, 0, 0), Node(2, 400, 0), Node(3, 0, 400), Node(4, 600, 400));

        QueryTreeNode[] nodes = [source, target, other, end];

        var router = new QueryTreeRouter(nodes, 12, new Dictionary<long, QueryTreePanel>(), Flow(nodes, 1, 2));

        router.Add(new QueryTreeConnection(1, -1, 2, [new QueryTreeLine(100, 11, 400, 11, false)]), true);

        var isClear = router.IsClear(new QueryTreeConnection(3, -1, 4, []), [new QueryTreeLine(x, -60, x, 80, false)]);

        Assert.Equal(expected, isClear);
    }

    private static QueryTreeFlow Flow(IReadOnlyList<QueryTreeNode> nodes, long from, long to)
        => new(nodes, new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [to] = [from] },
                                           new Dictionary<long, IReadOnlyList<long>>()));

    private static bool IsVertical(QueryTreeLine line) => Math.Abs(line.X1 - line.X2) < 0.5 && Math.Abs(line.Y1 - line.Y2) > 0.5;

    private static QueryTreeNode Node(long node, double x, double y, double height = 40)
        => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Panel = PanelId, X = x, Y = y, Width = 100, Height = height };
}
