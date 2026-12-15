using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeRouterTests
{
    private const long PanelId = 7;

    [Fact]
    public void A_Connection_Goes_Around_The_Hash_Match_Header_To_Its_Row()
    {
        var source = Node(1, 200, 80);

        var target = Node(2, 200, 220);

        var container = Panel(100, 150, 320, 200) with { Operator = "Hash Match" };

        var router = new QueryTreeRouter([source, target], new Dictionary<long, QueryTreeContainer> { [PanelId] = container });

        var route = router.Route(Link(source, 0, target, 0), source, target);

        Assert.NotNull(route);

        var header = QueryTreeArea.FromSize(100, 150, 320, QueryTreeNode.OperatorHeight);

        Assert.DoesNotContain(route.Path, l => header.Intersects(QueryTreeGeometry.GetBounds(l)));
        Assert.Equal(target.Y + QueryTreeGeometry.GetRowMiddle(target, 0), route.Path[^1].Y2);
    }

    [Fact]
    public void A_Line_In_A_Container_Passes_Straight_Over_A_Node_Nine_Pixels_Below_It()
    {
        var source = Node(1, 0, 0);

        var below = Node(2, 160, 20);

        var target = Node(3, 400, 0);

        var containers = new Dictionary<long, QueryTreeContainer> { [PanelId] = Panel(-6, -6, 512, 72) };

        var route = new QueryTreeRouter([source, below, target], containers).Route(Link(source, -1, target), source, target);

        Assert.Equal([(100d, 11d, 400d, 11d)], route?.Lines.Select(l => (l.X1, l.Y1, l.X2, l.Y2)) ?? []);
    }

    [Fact]
    public void A_Line_Between_Two_Nodes_In_A_Container_Stays_Inside_It()
    {
        var source = Node(1, 100, 200);

        var wall = Node(2, 240, 194, 300);

        var target = Node(3, 400, 200);

        var containers = new Dictionary<long, QueryTreeContainer> { [PanelId] = Panel(94, 188, 412, 400) };

        var route = new QueryTreeRouter([source, wall, target], containers).Route(Link(source, -1, target), source, target);

        Assert.DoesNotContain(route?.Lines ?? [], l => Math.Min(l.Y1, l.Y2) < 188 || Math.Min(l.X1, l.X2) < 94);
    }

    [Fact]
    public void A_Link_Reaches_A_Node_That_Sits_In_A_Container_Without_Belonging_To_It()
    {
        var member = Node(1, 0, 0);

        var inside = new QueryTreeNode { Id = 2, Name = "Node 2", Detail = string.Empty, X = 150, Y = 150, Width = 100, Height = 40 };

        var containers = new Dictionary<long, QueryTreeContainer> { [PanelId] = Panel(-6, -6, 262, 202) };

        var route = new QueryTreeRouter([member, inside], containers).Route(Link(member, -1, inside), member, inside);

        Assert.NotNull(route);

        Assert.DoesNotContain(route.Lines, l => Math.Min(l.X1, l.X2) < -6 || Math.Max(l.X1, l.X2) > 256 || Math.Max(l.Y1, l.Y2) > 196);
    }

    [Fact]
    public void A_Link_Between_Nodes_In_A_Container_Goes_Round_Outside_It_When_That_Is_Much_Simpler()
    {
        var (source, wall, target) = (Node(1, 40, 20, 60), Node(2, 30, 120, 80), Node(3, 150, 260, 60));

        (source.Width, wall.Width, target.Width) = (260, 422, 200);

        var containers = new Dictionary<long, QueryTreeContainer> { [PanelId] = Panel(0, 0, 460, 500) };

        var route = new QueryTreeRouter([source, wall, target], containers)
            .Route(Link(source, 0, target), source, target, isRightExitOnly: true);

        Assert.NotNull(route);

        Assert.Equal((3, target.X + target.Width), (route.Lines.Count, route.Lines[^1].X2));
    }

    [Fact]
    public void A_Link_That_Goes_Round_Outside_Its_Container_Keeps_Clear_Of_The_Edge()
    {
        var (source, wall, target) = (Node(1, 40, 20, 60), Node(2, 30, 120, 80), Node(3, 150, 260, 60));

        (source.Width, wall.Width, target.Width) = (260, 422, 200);

        var containers = new Dictionary<long, QueryTreeContainer> { [PanelId] = Panel(0, 0, 460, 500) };

        var route = new QueryTreeRouter([source, wall, target], containers)
            .Route(Link(source, 0, target), source, target, isRightExitOnly: true);

        Assert.NotNull(route);

        Assert.True(route.Lines.Single(IsVertical).X1 >= 460 + 6);
    }

    [Fact]
    public void A_Link_Keeps_Two_Lanes_Clear_Of_A_Data_Link_Beside_It()
    {
        var (dataSource, source) = (Node(1, 0, 0), Node(2, 0, 60));

        var (dataTarget, target) = (Node(3, 400, 300), Node(4, 400, 360));

        List<QueryTreeNode> nodes = [dataSource, source, dataTarget, target];

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>(), Flow(nodes, 1, 3));

        var dataRoute = router.Route(Link(dataSource, -1, dataTarget), dataSource, dataTarget)!;

        router.Add(new QueryTreeConnection(1, -1, 3, dataRoute.Path), true);

        var route = router.Route(Link(source, -1, target), source, target)!;

        var lanes = (dataRoute.Lines.Single(IsVertical).X1, route.Lines.Single(IsVertical).X1);

        Assert.True(Math.Abs(lanes.Item1 - lanes.Item2) >= 24);
    }

    [Fact]
    public void A_Link_Crosses_Another_Route_Rather_Than_Run_Closer_Than_A_Lane_Beside_It()
    {
        var (source, target, other, end) = (Node(1, 0, 0), Node(2, 0, 120), Node(3, 300, -300), Node(4, 300, 300));

        var router = new QueryTreeRouter([source, target, other, end], new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(3, -1, 4, [new QueryTreeLine(111, -100, 111, 25)]), true);

        var route = router.Route(Link(source, -1, target), source, target, isRightExitOnly: true, isRightEntryOnly: true)!;

        Assert.DoesNotContain(route.Path, l => IsVertical(l) && Math.Abs(l.X1 - 111) < 12 && Math.Min(l.Y1, l.Y2) < 25);
    }

    [Fact]
    public void A_Link_Hemmed_In_Closer_Than_A_Lane_On_Every_Side_Still_Gets_A_Route()
    {
        var (source, target, other, end) = (Node(1, 0, 0), Node(2, 0, 120), Node(3, 300, -300), Node(4, 300, 300));

        var router = new QueryTreeRouter([source, target, other, end], new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(3,
                                           -1,
                                           4,
                                           [
                                               new QueryTreeLine(100, 5, 400, 5),
                                               new QueryTreeLine(400, 5, 400, 17),
                                               new QueryTreeLine(400, 17, 100, 17)
                                           ]),
                   true);

        router.Add(new QueryTreeConnection(3, -1, 4, [new QueryTreeLine(111, -300, 111, 300)]), true);

        Assert.NotNull(router.Route(Link(source, -1, target), source, target, isRightExitOnly: true, isRightEntryOnly: true));
    }

    [Fact]
    public void A_Link_To_A_Row_Enters_The_Target_Beside_That_Row()
    {
        var source = Node(1, 0, 0);

        var target = Node(2, 400, 0, 100);

        var route = new QueryTreeRouter([source, target], new Dictionary<long, QueryTreeContainer>())
            .Route(Link(source, -1, target, 2), source, target);

        var end = route!.Lines[^1];

        Assert.Equal((400d, 72d), (end.X2, end.Y2));
    }

    [Fact]
    public void A_Link_To_A_Row_Entered_Only_From_The_Right_Goes_Round_To_Its_Right_End()
    {
        var source = Node(1, 0, 0);

        var target = Node(2, 400, 0, 100);

        var route = new QueryTreeRouter([source, target], new Dictionary<long, QueryTreeContainer>())
            .Route(Link(source, -1, target, 2), source, target, isRightEntryOnly: true);

        var end = route!.Lines[^1];

        Assert.Equal((500d, 72d), (end.X2, end.Y2));
    }

    [Fact]
    public void A_Fill_Into_A_Box_Enters_The_Right_Of_Its_Header()
    {
        var (target, source) = (Node(1, 300, 100, 60), Node(2, 100, 400));

        var route = new QueryTreeRouter([target, source], new Dictionary<long, QueryTreeContainer>())
            .Route(new QueryTreeLink(2, -1, 1, IsDotted: true), source, target);

        var end = route!.Lines[^1];

        Assert.Equal((target.X + target.Width, true), (end.X2, end.Y2 > target.Y && end.Y2 < target.Y + QueryTreeNode.HeaderHeight));
    }

    [Fact]
    public void A_Row_With_Every_Right_Port_Taken_Still_Gets_A_Route()
    {
        var source = Node(1, 0, 0);

        var other = Node(2, 400, 0);

        var target = Node(3, 400, 300);

        var router = new QueryTreeRouter([source, other, target], new Dictionary<long, QueryTreeContainer>());

        foreach (var y in new[] { 27d, 32d, 37d })
        {
            router.Add(new QueryTreeConnection(1, 0, 2, [new QueryTreeLine(100, y, 400, y)]), true);
        }

        Assert.NotNull(router.Route(Link(source, 0, target), source, target, isRightExitOnly: true));
    }

    [Theory]
    [InlineData(306, false)]
    [InlineData(330, true)]
    public void A_Line_Is_Not_Clear_When_Another_Route_Ends_Just_Before_It_On_The_Same_Line(double start, bool expected)
    {
        var (source, other, target, end) = (Node(1, 0, 400), Node(2, 0, 600), Node(3, 600, 400), Node(4, 600, 600));

        var router = new QueryTreeRouter([source, other, target, end], new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(2, -1, 4, [new QueryTreeLine(200, 100, 300, 100)]), true);

        var isClear = router.IsClear(new QueryTreeConnection(1, -1, 3, []), [new QueryTreeLine(start, 100, 400, 100)]);

        Assert.Equal(expected, isClear);
    }

    [Theory]
    [InlineData(105, false)]
    [InlineData(112, true)]
    public void A_Line_Is_Not_Clear_Closer_Than_A_Lane_Beside_Another_Route(double y, bool expected)
    {
        var (source, other, target, end) = (Node(1, 0, 400), Node(2, 0, 600), Node(3, 600, 400), Node(4, 600, 600));

        var router = new QueryTreeRouter([source, other, target, end], new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(2, -1, 4, [new QueryTreeLine(200, 100, 300, 100)]), true);

        var isClear = router.IsClear(new QueryTreeConnection(1, -1, 3, []), [new QueryTreeLine(150, y, 350, y)]);

        Assert.Equal(expected, isClear);
    }

    [Theory]
    [InlineData(110, null, true)]
    [InlineData(110, 14d, false)]
    [InlineData(114, 14d, true)]
    public void A_Line_Is_Only_Clear_Beside_A_Node_It_Does_Not_Connect_Outside_The_Side_Clearance(double x,
                                                                                                   double? sideClearance,
                                                                                                   bool expected)
    {
        var (source, target, other) = (Node(1, 0, 400), Node(2, 600, 400), Node(3, 0, 100));

        var router = new QueryTreeRouter([source, target, other], new Dictionary<long, QueryTreeContainer>(), sideClearance: sideClearance);

        var isClear = router.IsClear(new QueryTreeConnection(1, -1, 2, []), [new QueryTreeLine(x, 60, x, 180)]);

        Assert.Equal(expected, isClear);
    }

    [Theory]
    [InlineData(306, false)]
    [InlineData(320, true)]
    public void A_Line_Is_Not_Clear_When_It_Stops_Short_Of_Another_Route_Closer_Than_A_Lane(double start, bool expected)
    {
        var (source, other, target, end) = (Node(1, 0, 400), Node(2, 0, 600), Node(3, 600, 400), Node(4, 600, 600));

        var router = new QueryTreeRouter([source, other, target, end], new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(2, -1, 4, [new QueryTreeLine(200, 100, 300, 100)]), true);

        var isClear = router.IsClear(new QueryTreeConnection(1, -1, 3, []), [new QueryTreeLine(start, 105, 450, 105)]);

        Assert.Equal(expected, isClear);
    }

    [Fact]
    public void A_Link_That_Stops_Short_Of_Another_Link_Closer_Than_A_Lane_Costs_More_Than_One_A_Lane_Away()
    {
        List<QueryTreeNode> nodes = [Node(1, 0, 0), Node(2, 600, 0), Node(3, 0, 400), Node(4, 600, 400)];

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(1, -1, 2, [new QueryTreeLine(200, 100, 300, 100)]), true);

        var link = new QueryTreeConnection(3, -1, 4, []);

        var (near, away) = (router.GetCost(link, [new QueryTreeLine(306, 105, 406, 105)]),
                            router.GetCost(link, [new QueryTreeLine(320, 105, 420, 105)]));

        Assert.True(near.Cost > away.Cost);
    }

    [Fact]
    public void A_Line_Whose_Hop_Would_Rise_Into_The_Line_Above_It_Costs_More_Than_One_Above_That_Line()
    {
        var (router, y) = GetHopRouter();

        router.Add(new QueryTreeConnection(1, 0, 2, [new QueryTreeLine(100, y, 140, y)]), true);

        var link = new QueryTreeConnection(1, 0, 3, []);

        var (below, above) = (router.GetCost(link, [new QueryTreeLine(100, y + 5, 200, y + 5)]),
                              router.GetCost(link, [new QueryTreeLine(100, y - 5, 200, y - 5)]));

        Assert.True(below.Cost > above.Cost);
    }

    [Fact]
    public void A_Line_Just_Above_The_Hop_Of_Another_Line_Costs_More_Than_One_Clear_Of_It()
    {
        var (router, y) = GetHopRouter();

        router.Add(new QueryTreeConnection(1, 0, 3, [new QueryTreeLine(100, y + 5, 200, y + 5)]), true);

        var link = new QueryTreeConnection(1, 0, 2, []);

        var (near, clear) = (router.GetCost(link, [new QueryTreeLine(100, y, 140, y)]),
                             router.GetCost(link, [new QueryTreeLine(100, y - 5, 140, y - 5)]));

        Assert.True(near.Cost > clear.Cost);
    }

    [Fact]
    public void A_Line_Too_Close_To_A_Data_Link_Costs_As_Much_As_One_Too_Close_To_Any_Link()
    {
        List<QueryTreeNode> nodes = [Node(1, 0, 0), Node(2, 600, 0), Node(3, 0, 400), Node(4, 600, 400), Node(5, 0, 800), Node(6, 600, 800)];

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>(), Flow(nodes, 1, 2));

        router.Add(new QueryTreeConnection(1, -1, 2, [new QueryTreeLine(200, 100, 400, 100)]), true);

        router.Add(new QueryTreeConnection(3, -1, 4, [new QueryTreeLine(200, 300, 400, 300)]), true);

        var link = new QueryTreeConnection(5, -1, 6, []);

        var (nearData, nearLink) = (router.GetCost(link, [new QueryTreeLine(200, 105, 400, 105)]),
                                    router.GetCost(link, [new QueryTreeLine(200, 305, 400, 305)]));

        Assert.Equal(nearLink, nearData);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void A_Line_Is_Only_Clear_Along_Another_Link_When_Both_Go_Into_The_Same_Row(int targetRow, bool expected)
    {
        var (source, other, target) = (Node(1, 0, 0, 100), Node(2, 0, 300, 100), Node(3, 400, 150, 100));

        var router = new QueryTreeRouter([source, other, target], new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(2, 0, 3, [new QueryTreeLine(250, 300, 250, 180)], TargetRow: 1), true);

        var isClear = router.IsClear(new QueryTreeConnection(1, 0, 3, [], TargetRow: targetRow),
                                     [new QueryTreeLine(250, 100, 250, 250)]);

        Assert.Equal(expected, isClear);
    }

    [Fact]
    public void Links_Into_Different_Rows_Of_One_Node_Never_Share_A_Line()
    {
        var (source, target) = (Node(1, 0, 0, 100), Node(2, 400, 120, 100));

        var router = new QueryTreeRouter([source, target], new Dictionary<long, QueryTreeContainer>());

        var first = router.Route(Link(source, 0, target, 0), source, target)!;

        router.Add(new QueryTreeConnection(1, 0, 2, first.Path, TargetRow: 0), true);

        var second = router.Route(Link(source, 1, target, 1), source, target)!;

        Assert.DoesNotContain(second.Lines, l => first.Lines.Any(f => IsShared(f, l)));
    }

    [Fact]
    public void A_Link_From_Another_Row_Into_The_Same_Row_Joins_The_First_Just_Outside_The_Node()
    {
        var (target, source) = (Node(1, 0, 0, 160), Node(2, 500, 150, 100));

        var router = new QueryTreeRouter([target, source], new Dictionary<long, QueryTreeContainer>());

        var first = router.Route(Link(source, 0, target, 4), source, target, isRightEntryOnly: true)!;

        router.Add(new QueryTreeConnection(2, 0, 1, first.Path, TargetRow: 4), true);

        var second = router.Route(Link(source, 1, target, 4), source, target, isRightEntryOnly: true)!;

        Assert.All(second.Lines, l => Assert.InRange(Math.Min(l.X1, l.X2), source.X - 24, source.X));
    }

    [Fact]
    public void A_Link_From_The_Same_Row_Into_Another_Row_Branches_Off_The_First_Just_Outside_The_Node()
    {
        var (source, target) = (Node(1, 0, 0, 60), Node(2, 400, 200, 120));

        var router = new QueryTreeRouter([source, target], new Dictionary<long, QueryTreeContainer>());

        var first = router.Route(Link(source, 0, target, 0), source, target)!;

        router.Add(new QueryTreeConnection(1, 0, 2, first.Path, TargetRow: 0), true);

        var second = router.Route(Link(source, 0, target, 2), source, target)!;

        Assert.Equal((first.Path[0].X1, first.Path[0].Y1), (second.Path[0].X1, second.Path[0].Y1));

        Assert.All(second.Lines, l => Assert.InRange(Math.Min(l.X1, l.X2), target.X - 24, target.X));
    }

    [Fact]
    public void A_Link_From_The_Same_Row_Into_Another_Node_Forks_Off_The_First_Within_A_Stalk_Of_The_Row()
    {
        var (source, first, second) = (Node(1, 0, 0, 60), Node(2, 400, 200), Node(3, 400, 320));

        var router = new QueryTreeRouter([source, first, second], new Dictionary<long, QueryTreeContainer>());

        var trunk = router.Route(Link(source, 0, first), source, first)!;

        router.Add(new QueryTreeConnection(1, 0, 2, trunk.Path), true);

        var branch = router.Route(Link(source, 0, second), source, second)!;

        var fork = branch.Lines[0];

        Assert.Equal(((trunk.Path[0].X1, trunk.Path[0].Y1), true),
                     ((branch.Path[0].X1, branch.Path[0].Y1), fork.X1 - (source.X + source.Width) <= QueryTreeRouter.StalkLength));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Data_Link_Has_A_Straight_Lead_Long_Enough_For_An_Arrowhead_Where_The_Data_Arrives(bool isIntoSource)
    {
        var (source, target) = (Node(1, 0, 0), Node(2, 400, 300));

        List<QueryTreeNode> nodes = [source, target];

        var flow = isIntoSource ? Flow(nodes, 2, 1) : Flow(nodes, 1, 2);

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>(), flow);

        var route = router.Route(Link(source, -1, target), source, target)!;

        var lead = isIntoSource ? route.Lines[0] : route.Lines[^1];

        Assert.True(Math.Abs(lead.X2 - lead.X1) + Math.Abs(lead.Y2 - lead.Y1) >= 12);
    }

    [Fact]
    public void In_A_Tree_With_Data_Both_Ends_Of_A_Link_Have_A_Lead_Long_Enough_For_An_Arrowhead_Before_Any_Data_Flows()
    {
        var (source, target) = (Node(1, 0, 0), Node(2, 0, 200));

        List<QueryTreeNode> nodes = [source, target];

        var router = new QueryTreeRouter(nodes,
                                         new Dictionary<long, QueryTreeContainer>(),
                                         new QueryTreeFlow(nodes, QueryTreeLineage.Empty, true));

        var route = router.Route(Link(source, -1, target), source, target, true, true)!;

        var (first, last) = (route.Lines[0], route.Lines[^1]);

        Assert.True(Math.Abs(first.X2 - first.X1) >= 12 && Math.Abs(last.X2 - last.X1) >= 12);
    }

    [Theory]
    [InlineData(390, false)]
    [InlineData(386, true)]
    public void A_Line_Is_Not_Clear_In_Front_Of_The_Arrowhead_On_A_Data_Link(double x, bool expected)
    {
        var (source, target, other, end) = (Node(1, 0, 0), Node(2, 400, 0), Node(3, 0, 400), Node(4, 600, 400));

        List<QueryTreeNode> nodes = [source, target, other, end];

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>(), Flow(nodes, 1, 2));

        router.Add(new QueryTreeConnection(1, -1, 2, [new QueryTreeLine(100, 11, 400, 11)]), true);

        var isClear = router.IsClear(new QueryTreeConnection(3, -1, 4, []), [new QueryTreeLine(x, -60, x, 80)]);

        Assert.Equal(expected, isClear);
    }

    [Theory]
    [InlineData(387, true)]
    [InlineData(383, false)]
    public void A_Line_Crossing_A_Lead_Into_A_Node_Costs_More_Until_Its_Hop_Clears_An_Arrowhead(double x, bool isNear)
        => Assert.Equal(isNear, GetCrossingCost(x, false) > GetCrossingCost(250, false));

    [Theory]
    [InlineData(387, true)]
    [InlineData(383, false)]
    public void A_Lead_Into_A_Node_Crossing_A_Line_Costs_More_Until_Its_Hop_Clears_An_Arrowhead(double x, bool isNear)
        => Assert.Equal(isNear, GetCrossingCost(x, true) > GetCrossingCost(250, true));

    [Fact]
    public void A_Link_From_The_Same_Row_Branches_Off_The_First_Where_It_Crosses_A_Link_Into_The_Same_Target()
    {
        var (source, target, other) = (Node(1, 0, 0, 120), Node(2, 20, 200), Node(3, 20, 320));

        var router = new QueryTreeRouter([source, target, other], new Dictionary<long, QueryTreeContainer>());

        var (upper, lower) = (source.Y + QueryTreeGeometry.GetRowMiddle(source, 2), source.Y + QueryTreeGeometry.GetRowMiddle(source, 3));

        var targetY = target.Y + QueryTreeGeometry.GetRowMiddle(target, -1);

        var otherY = other.Y + QueryTreeGeometry.GetRowMiddle(other, -1);

        router.Add(new QueryTreeConnection(1,
                                           3,
                                           3,
                                           [
                                               new QueryTreeLine(100, lower, 180, lower),
                                               new QueryTreeLine(180, lower, 180, otherY),
                                               new QueryTreeLine(180, otherY, 120, otherY)
                                           ]),
                   true);

        router.Add(new QueryTreeConnection(1,
                                           2,
                                           2,
                                           [
                                               new QueryTreeLine(100, upper, 150, upper),
                                               new QueryTreeLine(150, upper, 150, targetY),
                                               new QueryTreeLine(150, targetY, 120, targetY)
                                           ]),
                   true);

        var route = router.Route(Link(source, 3, target), source, target, isRightExitOnly: true, isRightEntryOnly: true)!;

        Assert.Equal((0, 150d, lower), (route.Lines.Count, route.Path[0].X2, route.Path[0].Y2));
    }

    // Router test helpers
    [Fact]
    public void Discarding_A_Route_Does_Not_Reserve_Its_Ports()
    {
        var (source, target) = (Node(1, 50, 50), Node(2, 400, 50));

        var router = new QueryTreeRouter([source, target], new Dictionary<long, QueryTreeContainer>());

        var link = Link(source, 0, target, 0);

        var first = router.Route(link, source, target)!;

        Assert.Equal(first.Path.ToArray(), router.Route(link, source, target)!.Path.ToArray());
    }

    [Theory]
    [InlineData(700, true)]
    [InlineData(701, false)]
    public void A_Shared_Input_Draws_The_Route_Onto_A_Parallel_Track(long value, bool follows)
    {
        var (source, target) = (Node(1, 50, 100), Node(2, 500, 300));

        var router = new QueryTreeRouter([source, target], new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(3, 0, 4, [new QueryTreeLine(267, 155, 267, 305)], From: 700), true);

        var link = Link(source, 0, target, 0) with { From = value };

        var route = router.Route(link, source, target, isRightExitOnly: true)!;

        Assert.Equal(follows, route.Lines.Any(l => IsVertical(l) && Math.Abs(l.X1 - 267) == QueryTreeLayout.LinkGap
                                                               && Math.Min(l.Y1, l.Y2) <= 155 && Math.Max(l.Y1, l.Y2) >= 305));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_Arrival_Uses_The_Existing_Trunk_Into_The_Same_Row(bool reversed)
    {
        var (receiver, first, second) = (Node(1, 50, 100), Node(2, 650, 100), Node(3, 500, 300));

        List<QueryTreeNode> nodes = [receiver, first, second];

        var flow = new QueryTreeFlow(nodes, new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [1] = [2, 3] },
                                                                 new Dictionary<long, IReadOnlyList<long>>()));

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>(), flow);

        var trunk = reversed ? new QueryTreeLine(150, 132, 650, 132) : new QueryTreeLine(650, 132, 150, 132);

        router.Add(new QueryTreeConnection(reversed ? 1 : 2, 0, reversed ? 2 : 1, [trunk], TargetRow: 0), isLink: false);

        var source = reversed ? receiver : second;

        var target = reversed ? second : receiver;

        var route = router.Route(Link(source, 0, target, 0), source, target);

        Assert.NotNull(route);

        var shared = reversed ? route.Path[0] : route.Path[^1];

        Assert.Equal(132, shared.Y1);
        Assert.Equal(132, shared.Y2);
        Assert.Equal(150, Math.Min(shared.X1, shared.X2));
        Assert.True(Math.Max(shared.X1, shared.X2) >= second.X - QueryTreeLayout.LinkGap);
        Assert.DoesNotContain(shared, route.Lines);
    }

    private static double GetCrossingCost(double x, bool isLeadRouted)
    {
        List<QueryTreeNode> nodes = [Node(1, 0, 0), Node(2, 400, 0), Node(3, 0, 400), Node(4, 600, 400)];

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>());

        var (lead, across) = (new QueryTreeLine(100, 11, 400, 11), new QueryTreeLine(x, -60, x, 80));

        var (leadLink, acrossLink) = (new QueryTreeConnection(1, -1, 2, [lead]), new QueryTreeConnection(3, -1, 4, [across]));

        router.Add(isLeadRouted ? acrossLink : leadLink, true);

        return isLeadRouted ? router.GetCost(leadLink, [lead]).Cost : router.GetCost(acrossLink, [across]).Cost;
    }

    private static (QueryTreeRouter Router, double Y) GetHopRouter()
    {
        var source = Node(1, 0, 0, 60);

        List<QueryTreeNode> nodes = [source, Node(2, 300, 300), Node(3, 300, 400), Node(4, 0, -300)];

        var router = new QueryTreeRouter(nodes, new Dictionary<long, QueryTreeContainer>());

        router.Add(new QueryTreeConnection(4, -1, 2, [new QueryTreeLine(112, -200, 112, 250)]), true);

        return (router, source.Y + QueryTreeGeometry.GetRowMiddle(source, 0));
    }

    private static QueryTreeFlow Flow(List<QueryTreeNode> nodes, long from, long to)
        => new(nodes, new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [to] = [from] },
                                           new Dictionary<long, IReadOnlyList<long>>()));

    private static QueryTreeLink Link(QueryTreeNode source, int row, QueryTreeNode target, int targetRow = -1)
        => new(source.Id, row, target.Id, TargetRow: targetRow);

    private static bool IsVertical(QueryTreeLine line) => Math.Abs(line.X1 - line.X2) < 0.5 && Math.Abs(line.Y1 - line.Y2) > 0.5;

    private static bool IsShared(QueryTreeLine first, QueryTreeLine second)
    {
        if (IsVertical(first) != IsVertical(second))
        {
            return false;
        }

        var (at, other) = IsVertical(first) ? (first.X1, second.X1) : (first.Y1, second.Y1);

        var (low, high) = IsVertical(first) ? (Math.Min(first.Y1, first.Y2), Math.Max(first.Y1, first.Y2))
                                            : (Math.Min(first.X1, first.X2), Math.Max(first.X1, first.X2));

        var (start, end) = IsVertical(first) ? (Math.Min(second.Y1, second.Y2), Math.Max(second.Y1, second.Y2))
                                             : (Math.Min(second.X1, second.X2), Math.Max(second.X1, second.X2));

        return Math.Abs(at - other) <= 1 && Math.Min(high, end) - Math.Max(low, start) > 0;
    }

    private static QueryTreeContainer Panel(double x, double y, double width, double height)
        => new(PanelId, x, y, width, height, null, null, null, null);

    private static QueryTreeNode Node(long node, double x, double y, double height = 40)
        => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Panel = PanelId, X = x, Y = y, Width = 100, Height = height };
}
