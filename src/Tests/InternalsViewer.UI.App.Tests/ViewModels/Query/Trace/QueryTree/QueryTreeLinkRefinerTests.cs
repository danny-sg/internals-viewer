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
            [.. new[] { source, side, target, wall, floor }.Select(n => new QueryTreeLayoutItem(n, -1))];

        QueryTreeNodeSizer.Size(items);

        (source.X, source.Y, side.X, side.Y, target.X, target.Y) = (300, 40, 90, 200, 150, 700);

        (wall.X, wall.Y, wall.Height) = (500, 0, 600);

        (floor.X, floor.Y, floor.Width, floor.Height) = (0, 832, 700, 100);

        var tree = new QueryTreeLayoutTree(items, true, [], [], false);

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

        List<QueryTreeLayoutItem> items = [.. nodes.Select(n => new QueryTreeLayoutItem(n, -1))];

        QueryTreeNodeSizer.Size(items);

        var positions = new (double X, double Y)[] { (340, 120), (240, 0), (360, 300), (420, 430), (450, 520), (200, 720), (170, 850) };

        for (var index = 0; index < nodes.Count; index++)
        {
            (nodes[index].X, nodes[index].Y) = positions[index];
        }

        var tree = new QueryTreeLayoutTree(items, true, [], [], false);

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

    [Fact]
    public void Links_From_Each_Row_Of_A_Node_Up_To_The_Same_Row_Of_A_Node_On_The_Left_Nest_Under_A_Container_Above()
    {
        var rows = Enumerable.Range(0, 10).Select(r => $"r{r}").ToArray();

        var (source, target, above) = (Node(2, null, false, rows), Node(3, null, true, [.. rows, "r10"]), Node(4, ContainerId, false, "i"));

        List<QueryTreeLayoutItem> items = [.. new[] { source, target, above }.Select(n => new QueryTreeLayoutItem(n, -1))];

        QueryTreeNodeSizer.Size(items);

        (target.X, target.Y) = (0, 100);

        (source.X, source.Y) = (target.Width + 390, 165);

        (above.X, above.Y, above.Width) = (target.Width + 31, 119 - above.Height, 250);

        var tree = new QueryTreeLayoutTree(items, true, [], [], false);

        var scene = new QueryTreeSceneBuilder([source, target, above]);

        scene.SetContainers();

        var links = new QueryTreeLinkLayout(tree,
                                            scene,
                                            QueryTreeFlow.Empty,
                                            [.. Enumerable.Range(0, 10).Select(r => new QueryTreeLink(2, r, 3, TargetRow: r))],
                                            true);

        new QueryTreeLinkRefiner(links, QueryTreeFlow.Empty, tree.EndLead).Refine();

        Assert.Empty(scene.Build(1000, 1000, -1, QueryTreeLineage.Empty, links.GetConnections(), [], []).Hops);
    }

    [Fact]
    public void Links_From_One_Row_Into_Several_Rows_Of_A_Node_Leave_It_As_One_Line_And_Branch_Off_It()
    {
        var (source, target) = (Node(2, null, false, "a", "b"), Node(3, null, false, "r0", "r1", "r2", "r3"));

        List<QueryTreeLayoutItem> items = [.. new[] { source, target }.Select(n => new QueryTreeLayoutItem(n, -1))];

        QueryTreeNodeSizer.Size(items);

        (source.X, source.Y, target.X, target.Y) = (0, 0, 400, 200);

        var tree = new QueryTreeLayoutTree(items, true, [], [], false);

        var scene = new QueryTreeSceneBuilder([source, target]);

        scene.SetContainers();

        var links = new QueryTreeLinkLayout(tree,
                                            scene,
                                            QueryTreeFlow.Empty,
                                            [.. new[] { 0, 1, 2 }.Select(r => new QueryTreeLink(2, 1, 3, TargetRow: r))],
                                            true);

        new QueryTreeLinkRefiner(links, QueryTreeFlow.Empty, tree.EndLead).Refine();

        Assert.Single(links.Routes.Select(r => (r.Connection.Lines[0].X1, r.Connection.Lines[0].Y1)).Distinct());

        foreach (var route in links.Routes.Where(r => r.Connection.Lines[0] != r.Lines[0]))
        {
            var (x, y) = (route.Lines[0].X1, route.Lines[0].Y1);

            Assert.Contains(links.Routes, o => o != route && o.Lines.Any(l => IsOn(l, x, y)));
        }
    }

    [Fact]
    public void Links_From_One_Row_Into_Different_Nodes_Leave_It_As_One_Line_And_Branch_Off_It()
    {
        List<QueryTreeNode> nodes = [Node(2, null, false, "a", "b"), Node(3, null, false, "r0", "r1"), Node(4, null, false, "r0", "r1")];

        List<QueryTreeLayoutItem> items = [.. nodes.Select(n => new QueryTreeLayoutItem(n, -1))];

        QueryTreeNodeSizer.Size(items);

        (nodes[0].X, nodes[0].Y, nodes[1].X, nodes[1].Y, nodes[2].X, nodes[2].Y) = (0, 0, 400, 200, 400, 340);

        var tree = new QueryTreeLayoutTree(items, true, [], [], false);

        var scene = new QueryTreeSceneBuilder(nodes);

        scene.SetContainers();

        var links = new QueryTreeLinkLayout(tree,
                                            scene,
                                            QueryTreeFlow.Empty,
                                            [
                                                new QueryTreeLink(2, 1, 3, TargetRow: 0),
                                                new QueryTreeLink(2, 1, 4, TargetRow: 0),
                                                new QueryTreeLink(2, 1, 4, TargetRow: 1)
                                            ],
                                            true);

        new QueryTreeLinkRefiner(links, QueryTreeFlow.Empty, tree.EndLead).Refine();

        Assert.Single(links.Routes.Select(r => (r.Connection.Lines[0].X1, r.Connection.Lines[0].Y1)).Distinct());

        foreach (var route in links.Routes.Where(r => r.Connection.Lines[0] != r.Lines[0]))
        {
            var (x, y) = (route.Lines[0].X1, route.Lines[0].Y1);

            Assert.Contains(links.Routes, o => o != route && o.Lines.Any(l => IsOn(l, x, y)));
        }
    }

    [Theory]
    [InlineData(true, true, 290)]
    [InlineData(false, true, 242)]
    [InlineData(false, false, 254)]
    public void A_Channel_Assigns_Neighbouring_Tracks_By_Value_Then_Node_Then_Container(bool sameValue, bool sameNode, double expected)
    {
        List<QueryTreeNode> nodes = [.. Enumerable.Range(1, 6).Select(i => Node(i, i is 1 or 5 ? ContainerId : null, false, "Value"))];

        foreach (var node in nodes)
        {
            (node.X, node.Y, node.Width, node.Height) = (100, 700, 100, 80);
        }

        nodes[0].Y = 50;
        (nodes[1].X, nodes[1].Y) = (350, 250);

        var tree = new QueryTreeLayoutTree([.. nodes.Select(n => new QueryTreeLayoutItem(n, -1))], false, [], [], false);

        var layout = new QueryTreeLinkLayout(tree, new QueryTreeSceneBuilder(nodes), QueryTreeFlow.Empty, [], true);

        Add(new(3, 0, 4, From: sameValue ? 100 : 101), [new(302, 102, 302, 262)]);
        Add(new(sameNode ? 1 : 3, 0, 4, From: 102), [new(230, 102, 230, 262)]);
        Add(new(5, 0, 6, From: 103), [new(266, 102, 266, 262)]);
        Add(new(1, 0, 2, TargetRow: 0, From: 100), [new(200, 82, 258, 82), new(258, 82, 258, 282), new(258, 282, 350, 282)]);

        new QueryTreeLinkRefiner(layout, QueryTreeFlow.Empty, tree.EndLead).AssignLanes();

        Assert.Equal(new QueryTreeLine(expected, 82, expected, 282), layout.Routes[^1].Lines[1]);

        void Add(QueryTreeLink link, List<QueryTreeLine> lines)
        {
            var connection = new QueryTreeConnection(link.Source, link.Row, link.Target, lines, TargetRow: link.TargetRow, From: link.From);

            var route = new QueryTreeLinkRoute(link, lines, connection, null);

            layout.AddRoute(route);
            layout.Routes.Add(route);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Lookup_Rises_Beside_The_Seek_And_Their_Three_Values_Travel_Together_To_Query_Output(bool reversed)
    {
        var output = Node(10, 100, true, "Instruction 0", "Instruction 1", "Instruction 2");
        var seek = Node(1, 200, false, "Column 1", "Column 2");
        var lookup = Node(3, 300, false, "Column 3");
        var join = Node(4, 400, false, "Nested loops");

        (output.X, output.Y, output.Width, output.Height) = (100, 160, 200, 100);
        (seek.X, seek.Y, seek.Width, seek.Height) = (880, 290, 200, 80);
        (lookup.X, lookup.Y, lookup.Width, lookup.Height) = (900, 920, 200, 60);
        (join.X, join.Y, join.Width, join.Height) = (410, 110, 340, 110);

        List<QueryTreeNode> nodes = [output, seek, lookup, join];

        var flow = new QueryTreeFlow(nodes, new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [10] = [1, 3] },
                                                                 new Dictionary<long, IReadOnlyList<long>>()));

        var scene = new QueryTreeSceneBuilder(nodes);
        scene.SetContainers();

        var existing = new QueryTreeLine(861, 470, 861, 720);

        scene.Lines.Add(existing);
        scene.Connections.Add(new QueryTreeConnection(join.Id, -1, lookup.Id, [existing]));

        var tree = new QueryTreeLayoutTree([.. nodes.Select(n => new QueryTreeLayoutItem(n, -1))], true, [], [], true);

        var inputs = Enumerable.Range(0, 3).Select(i =>
        {
            var producer = i == 2 ? lookup.Id : seek.Id;
            var row = i == 2 ? 0 : i;

            return reversed ? new QueryTreeLink(10, i, producer, TargetRow: row, From: 20 + i, To: 30 + i)
                            : new QueryTreeLink(producer, row, 10, TargetRow: i, From: 30 + i, To: 20 + i);
        }).ToList();

        var layout = new QueryTreeLinkLayout(tree, scene, flow, inputs, true);

        new QueryTreeLinkRefiner(layout, flow, tree.EndLead).Refine();

        var levels = new List<double>();

        foreach (var input in inputs)
        {
            var path = layout.Routes.Single(r => r.Link == input).Connection.Lines;

            var run = Assert.Single(path.Where(l => QueryTreeGeometry.IsHorizontal(l)
                                                    && Math.Min(l.X1, l.X2) <= 375 && Math.Max(l.X1, l.X2) >= 800));

            levels.Add(run.Y1);

            var port = reversed ? path[0].Y1 : path[^1].Y2;

            Assert.Equal(output.Y + QueryTreeGeometry.GetRowMiddle(output, reversed ? input.Row : input.TargetRow), port);
        }

        Assert.Equal(new[] { QueryTreeLayout.LinkGap, QueryTreeLayout.LinkGap }, levels.Zip(levels.Skip(1), (a, b) => b - a));
        Assert.InRange(levels[2], output.Y, seek.Y + seek.Height + QueryTreeLayout.LinkGap);
        Assert.Empty(scene.Build(1200, 1100, -1, QueryTreeLineage.Empty, layout.GetConnections(), [], []).Hops);
    }

    private static bool IsOn(QueryTreeLine line, double x, double y)
        => x >= Math.Min(line.X1, line.X2) - 0.5
           && x <= Math.Max(line.X1, line.X2) + 0.5
           && y >= Math.Min(line.Y1, line.Y2) - 0.5
           && y <= Math.Max(line.Y1, line.Y2) + 0.5;

    private static QueryTreeNode Node(long id, long? container, bool isRight, params string[] rows) => new()
    {
        Id = id,
        Name = $"Node {id}",
        Detail = string.Empty,
        Container = container,
        Rows = [.. rows.Select(r => new QueryTreeRow { Name = r, IsRight = isRight })]
    };
}
