using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Tests.Helpers;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Tests.Layout;

public class GraphLinkLayoutTests
{
    [Fact]
    public void A_Link_Between_Two_Rows_Of_One_Node_Loops_Out_Of_Its_Right_Side_From_One_Row_Into_The_Other()
    {
        var node = new GraphNode
        {
            Id = 1,
                        Rows = [.. new[] { "a", "b", "c" }.Select(r => new GraphRow())]
        };

        List<GraphItem> items = [new(node, -1)];

        GraphNodeHelper.Size(items);

        (node.X, node.Y) = (100, 50);

        var tree = new GraphLayoutTree(items, false, false);

        var scene = new GraphSceneBuilder([node]);

        scene.SetContainers();

        var links = new GraphLinkLayout(tree, scene, GraphFlow.Empty, [new GraphLink(1, 0, 1, TargetRow: 2)], true);

        var connection = Assert.Single(links.GetConnections());

        var right = node.X + node.Width;

        var (from, to) = (node.Y + GraphGeometry.GetRowMiddle(node, 0), node.Y + GraphGeometry.GetRowMiddle(node, 2));

        Assert.Equal((right, from, right, to, true),
                     (connection.Lines[0].X1,
                      connection.Lines[0].Y1,
                      connection.Lines[^1].X2,
                      connection.Lines[^1].Y2,
                      connection.Lines.All(l => Math.Min(l.X1, l.X2) >= right)));
    }

    [Fact]
    public void Loops_Leaving_One_Row_Share_The_Lane_Nearest_The_Node()
    {
        var (node, connections) = RouteLoops(new GraphLink(1, 0, 1, TargetRow: 2), new GraphLink(1, 0, 1, TargetRow: 4));

        var lanes = connections.Select(c => c.Lines[1].X1).Distinct().ToList();

        Assert.Equal((2, 1, node.X + node.Width + GraphLayout.LinkGap), (connections.Count, lanes.Count, lanes[0]));
    }

    [Fact]
    public void A_Loop_Leaving_The_Row_Another_Loop_Enters_Leaves_Beside_Its_Arrow_In_The_Lane_Nearest_The_Node()
    {
        var (node, connections) = RouteLoops(new GraphLink(1, 0, 1, TargetRow: 2), new GraphLink(1, 2, 1, TargetRow: 4));

        var onward = connections.Single(c => c.Row == 2);

        var middle = node.Y + GraphGeometry.GetRowMiddle(node, 2);

        Assert.Equal((true, node.X + node.Width + GraphLayout.LinkGap),
                     (Math.Abs(onward.Lines[0].Y1 - middle) >= GraphRouter.PortGap - 0.5, onward.Lines[1].X1));
    }

    [Fact]
    public void Loops_That_Cannot_Share_A_Lane_Are_A_Lane_Apart_So_Hops_Across_Them_Keep_Their_Gap()
    {
        var (_, connections) = RouteLoops(new GraphLink(1, 0, 1, TargetRow: 3), new GraphLink(1, 1, 1, TargetRow: 4));

        var lanes = connections.Select(c => c.Lines[1].X1).Order().ToList();

        Assert.Equal(GraphLayout.LinkGap, lanes[1] - lanes[0], 0.5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Row_Links_Avoid_An_Obstacle_And_Only_Draw_Reachable_Connections(bool isBlocked)
    {
        var nodes = new List<GraphNode>
        {
            Box(1, 100, 100), Box(2, 550, 100), Box(3, isBlocked ? 90 : 280, 80), Box(4, 550, 320)
        };

        nodes[2].Width = 140;
        nodes[2].Height = 120;

        var items = nodes.Select(n => new GraphItem(n, -1)).ToList();

        var scene = new GraphSceneBuilder(nodes);

        var flow = new GraphFlow(true, [new(1, 2, true, GraphArrow.Target), new(2, 1, true, GraphArrow.Source)]);

        List<GraphLink> links = [new(1, 0, 2, Label: "Data", TargetRow: 1), new(1, 0, 4, IsDotted: true, TargetRow: 0), new(2, 0, 4)];

        var layout = new GraphLinkLayout(new GraphLayoutTree(items, false, true), scene, flow, links, true);

        if (isBlocked)
        {
            Assert.Equal(2, Assert.Single(layout.GetConnections()).Source);
            Assert.Empty(scene.Labels);
        }
        else
        {
            Assert.Equal(links.Count, layout.GetConnections().Count);
            Assert.Equal("Data", Assert.Single(scene.Labels).Text);
            Assert.All(scene.Connections.Single(c => c.IsDotted).Lines, l => Assert.True(l.IsDotted));
        }

        Assert.DoesNotContain(scene.Lines, l => GraphGeometry.GetBounds(nodes[2]).Intersects(GraphGeometry.GetBounds(l)));

        static GraphNode Box(long id, double x, double y) => new()
        {
            Id = id, X = x, Y = y, Width = 100, Height = 80,
            Rows = [new(), new()]
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Row_Set_To_The_Left_Leaves_The_Left_Of_Its_Box_Even_When_Its_Target_Is_To_The_Right(bool isLeft)
    {
        var source = new GraphNode { Id = 1, X = 100, Y = 100, Width = 100, Height = 80, Rows = [new(), new(IsLeft: isLeft)] };

        var target = new GraphNode { Id = 2, X = 550, Y = 100, Width = 100, Height = 80, Rows = [new()] };

        List<GraphItem> items = [new(source, -1), new(target, -1)];

        var scene = new GraphSceneBuilder([source, target]);

        scene.SetContainers();

        var layout = new GraphLinkLayout(new GraphLayoutTree(items, true, false), scene, GraphFlow.Empty, [new GraphLink(1, 1, 2)], true);

        var start = Assert.Single(layout.GetConnections()).Lines[0];

        Assert.Equal(isLeft ? source.X : source.X + source.Width, start.X1);
    }

    private static (GraphNode Node, List<GraphConnection> Connections) RouteLoops(params GraphLink[] links)
    {
        var node = new GraphNode
        {
            Id = 1,
                        Rows = [.. new[] { "a", "b", "c", "d", "e" }.Select(r => new GraphRow())]
        };

        List<GraphItem> items = [new(node, -1)];

        GraphNodeHelper.Size(items);

        (node.X, node.Y) = (100, 50);

        var scene = new GraphSceneBuilder([node]);

        scene.SetContainers();

        var layout = new GraphLinkLayout(new GraphLayoutTree(items, false, false),
                                             scene,
                                             GraphFlow.Empty,
                                             [.. links],
                                             true);

        return (node, [.. layout.GetConnections()]);
    }
}
