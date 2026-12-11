using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeLinkLayoutTests
{
    [Fact]
    public void A_Link_Between_Two_Rows_Of_One_Node_Loops_Out_Of_Its_Right_Side_From_One_Row_Into_The_Other()
    {
        var node = new QueryTreeNode
        {
            Id = 1,
            Name = "Node 1",
            Detail = string.Empty,
            Rows = [.. new[] { "a", "b", "c" }.Select(r => new QueryTreeRow { Name = r })]
        };

        List<QueryTreeLayoutItem> items = [new(node, -1)];

        QueryTreeNodeSizer.Size(items);

        (node.X, node.Y) = (100, 50);

        var tree = new QueryTreeLayoutTree(items, false, [], [], false);

        var scene = new QueryTreeSceneBuilder([node]);

        scene.SetContainers();

        var links = new QueryTreeLinkLayout(tree, scene, QueryTreeFlow.Empty, [new QueryTreeLink(1, 0, 1, TargetRow: 2)], true);

        var connection = Assert.Single(links.GetConnections());

        var right = node.X + node.Width;

        var (from, to) = (node.Y + QueryTreeGeometry.GetRowMiddle(node, 0), node.Y + QueryTreeGeometry.GetRowMiddle(node, 2));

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
        var (node, connections) = RouteLoops(new QueryTreeLink(1, 0, 1, TargetRow: 2), new QueryTreeLink(1, 0, 1, TargetRow: 4));

        var lanes = connections.Select(c => c.Lines[1].X1).Distinct().ToList();

        Assert.Equal((2, 1, node.X + node.Width + QueryTreeLayout.LinkGap), (connections.Count, lanes.Count, lanes[0]));
    }

    [Fact]
    public void A_Loop_Leaving_The_Row_Another_Loop_Enters_Leaves_Beside_Its_Arrow_In_The_Lane_Nearest_The_Node()
    {
        var (node, connections) = RouteLoops(new QueryTreeLink(1, 0, 1, TargetRow: 2), new QueryTreeLink(1, 2, 1, TargetRow: 4));

        var onward = connections.Single(c => c.Row == 2);

        var middle = node.Y + QueryTreeGeometry.GetRowMiddle(node, 2);

        Assert.Equal((true, node.X + node.Width + QueryTreeLayout.LinkGap),
                     (Math.Abs(onward.Lines[0].Y1 - middle) >= QueryTreeRouter.PortGap - 0.5, onward.Lines[1].X1));
    }

    [Fact]
    public void Loops_That_Cannot_Share_A_Lane_Are_A_Lane_Apart_So_Hops_Across_Them_Keep_Their_Gap()
    {
        var (_, connections) = RouteLoops(new QueryTreeLink(1, 0, 1, TargetRow: 3), new QueryTreeLink(1, 1, 1, TargetRow: 4));

        var lanes = connections.Select(c => c.Lines[1].X1).Order().ToList();

        Assert.Equal(QueryTreeLayout.LinkGap, lanes[1] - lanes[0], 0.5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Row_Links_Avoid_An_Obstacle_And_Only_Draw_Reachable_Connections(bool isBlocked)
    {
        var nodes = new List<QueryTreeNode>
        {
            Box(1, 100, 100), Box(2, 550, 100), Box(3, isBlocked ? 90 : 280, 80), Box(4, 550, 320)
        };

        nodes[2].Width = 140;
        nodes[2].Height = 120;

        var items = nodes.Select(n => new QueryTreeLayoutItem(n, -1)).ToList();

        var scene = new QueryTreeSceneBuilder(nodes);

        var flow = new QueryTreeFlow(nodes, new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1] },
                                                                 new Dictionary<long, IReadOnlyList<long>>()));

        List<QueryTreeLink> links = [new(1, 0, 2, Label: "Data", TargetRow: 1), new(1, 0, 4, IsDotted: true, TargetRow: 0), new(2, 0, 4)];

        var layout = new QueryTreeLinkLayout(new QueryTreeLayoutTree(items, false, [], [], true), scene, flow, links, true);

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

        Assert.DoesNotContain(scene.Lines, l => QueryTreeGeometry.GetBounds(nodes[2]).Intersects(QueryTreeGeometry.GetBounds(l)));

        static QueryTreeNode Box(long id, double x, double y) => new()
        {
            Id = id, Name = $"Node {id}", Detail = string.Empty, X = x, Y = y, Width = 100, Height = 80,
            Rows = [new() { Name = "First" }, new() { Name = "Second" }]
        };
    }

    private static (QueryTreeNode Node, List<QueryTreeConnection> Connections) RouteLoops(params QueryTreeLink[] links)
    {
        var node = new QueryTreeNode
        {
            Id = 1,
            Name = "Node 1",
            Detail = string.Empty,
            Rows = [.. new[] { "a", "b", "c", "d", "e" }.Select(r => new QueryTreeRow { Name = r })]
        };

        List<QueryTreeLayoutItem> items = [new(node, -1)];

        QueryTreeNodeSizer.Size(items);

        (node.X, node.Y) = (100, 50);

        var scene = new QueryTreeSceneBuilder([node]);

        scene.SetContainers();

        var layout = new QueryTreeLinkLayout(new QueryTreeLayoutTree(items, false, [], [], false),
                                             scene,
                                             QueryTreeFlow.Empty,
                                             [.. links],
                                             true);

        return (node, [.. layout.GetConnections()]);
    }
}
