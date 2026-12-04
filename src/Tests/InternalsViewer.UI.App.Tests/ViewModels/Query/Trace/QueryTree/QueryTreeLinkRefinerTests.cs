using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeLinkRefinerTests
{
    private const long ContainerId = 10;

    private const long TargetContainerId = 20;

    [Fact]
    public void Links_Between_Rows_Of_Two_Nodes_Take_Their_Lanes_In_Row_Order_And_Never_Cross_Each_Other()
    {
        var (source, side, target, wall, floor) = (Node(2, ContainerId, false, "r0", "r1", "r2", "r3"),
                                                    Node(5, ContainerId, false, "x"),
                                                    Node(3, null, true, "r0", "r1", "r2", "r3", "r4"),
                                                    Node(6, ContainerId, false, "w"),
                                                    Node(8, null, false, "f"));

        List<QueryTreeLayoutItem> items =
            [.. new[] { source, side, target, wall, floor }.Select(n => new QueryTreeLayoutItem(n, -1, false))];

        QueryTreeNodeSizer.Size(items);

        (source.X, source.Y, side.X, side.Y, target.X, target.Y) = (300, 40, 90, 200, 150, 700);

        (wall.X, wall.Y, wall.Height) = (500, 0, 600);

        (floor.X, floor.Y, floor.Width, floor.Height) = (0, 832, 700, 100);

        var tree = new QueryTreeLayoutTree(items, true, [], false);

        var scene = new QueryTreeSceneBuilder([.. items.Select(i => i.Node)]);

        scene.SetContainers();

        var links = new QueryTreeLinkLayout(tree,
                                            scene,
                                            QueryTreeFlow.Empty,
                                            [.. new[] { 1, 2, 3 }.Select(r => new QueryTreeLink(2, r, 3, TargetRow: r))],
                                            true);

        new QueryTreeLinkRefiner(links, QueryTreeFlow.Empty, tree.EndLead).Refine();

        Assert.Empty(scene.Build(1000, 1000, -1, QueryTreeLineage.Empty, links.GetConnections(), [], []).Hops);
    }

    [Fact]
    public void Links_Between_Rows_Of_Two_Nodes_That_Took_Different_Sides_Are_Routed_Together_Without_Crossing()
    {
        List<QueryTreeNode> nodes =
        [
            Node(2, ContainerId, false, "c1", "c2", "c3", "c4"),
            Node(4, ContainerId, false, "t"),
            Node(5, ContainerId, false, "a", "b"),
            Node(6, null, false, "s", "d"),
            Node(7, null, false, "a", "b", "c"),
            Node(8, TargetContainerId, false, "e"),
            Node(3, TargetContainerId, true, "r0", "r1", "r2", "r3")
        ];

        List<QueryTreeLayoutItem> items = [.. nodes.Select(n => new QueryTreeLayoutItem(n, -1, false))];

        QueryTreeNodeSizer.Size(items);

        var positions = new (double X, double Y)[] { (340, 120), (240, 0), (360, 300), (420, 430), (450, 520), (200, 720), (170, 850) };

        for (var index = 0; index < nodes.Count; index++)
        {
            (nodes[index].X, nodes[index].Y) = positions[index];
        }

        var tree = new QueryTreeLayoutTree(items, true, [], false);

        var scene = new QueryTreeSceneBuilder(nodes);

        scene.SetContainers();

        var links = new QueryTreeLinkLayout(tree,
                                            scene,
                                            QueryTreeFlow.Empty,
                                            [.. new[] { 1, 2, 3 }.Select(r => new QueryTreeLink(2, r, 3, TargetRow: r - 1))],
                                            true);

        new QueryTreeLinkRefiner(links, QueryTreeFlow.Empty, tree.EndLead).Refine();

        Assert.Empty(scene.Build(2000, 2000, -1, QueryTreeLineage.Empty, links.GetConnections(), [], []).Hops);
    }

    private static QueryTreeNode Node(long id, long? container, bool isRight, params string[] rows) => new()
    {
        Id = id,
        Name = $"Node {id}",
        Detail = string.Empty,
        Container = container,
        Rows = [.. rows.Select(r => new QueryTreeRow { Name = r, IsRight = isRight })]
    };
}
