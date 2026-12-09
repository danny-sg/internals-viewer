using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeValueRouteTests
{
    [Fact]
    public void A_Line_Feeding_The_Place_Holding_The_Value_Is_Sourced_And_The_Line_Reading_It_Is_Actual()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [8], [8] = [9], [5] = [2], [4] = [5] },
                                           new Dictionary<long, IReadOnlyList<long>>());

        List<QueryTreeNode> nodes =
        [
        Node(1, new QueryTreeRow { Name = "Column 2", Node = 2, IsHeld = true }),
        Node(3, new QueryTreeRow { Name = "Text Field", Node = 4, IsHeld = true }),
        Node(6, new QueryTreeRow { Name = "Get Data", Node = 5 }),
        Node(8, new QueryTreeRow { Name = "Row", Node = 9 })
        ];

        var feeding = new QueryTreeConnection(8, 0, 1, [new QueryTreeLine(0, 0, 1, 0)], TargetRow: 0, From: 9, To: 2);

        var reading = new QueryTreeConnection(1, 0, 6, [new QueryTreeLine(0, 0, 1, 0)], TargetRow: 0, From: 2, To: 5);

        var scene = new QueryTreeScene(nodes, [], [feeding, reading], [], 0, 0, -1) { Lineage = lineage };

        var route = QueryTreeValueRoute.Create([5], scene);

        Assert.Equal((true, true, false, true),
                     (route.IsOnRoute(feeding), route.IsOnRoute(reading), route.IsActual(feeding), route.IsActual(reading)));
    }

    [Fact]
    public void A_Copy_Line_Is_Hit_When_The_Object_That_Hands_Its_Value_On_Was_Updated()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>>(), new Dictionary<long, IReadOnlyList<long>>());

        List<QueryTreeNode> nodes = [Node(1, new QueryTreeRow { Name = "Rowset", IsCopy = true }), Node(2), Node(3)];

        var copy = new QueryTreeConnection(1, 0, 2, [new QueryTreeLine(0, 0, 1, 0)], From: 4, IsCopy: true);

        var placed = new QueryTreeConnection(3, 0, 2, [new QueryTreeLine(0, 0, 1, 0)], IsCopy: true);

        var plain = new QueryTreeConnection(1, 0, 3, [new QueryTreeLine(0, 0, 1, 0)], From: 4);

        var scene = new QueryTreeScene(nodes, [], [copy, placed, plain], [], 0, 0, -1) { Lineage = lineage };

        string IsHit(params long[] updated)
            => string.Join(",", scene.Connections.Select(QueryTreeValueRoute.Create(updated, scene).IsCopyHit));

        Assert.Equal(("True,False,False", "False,True,False", "False,False,False"), (IsHit(4), IsHit(3), IsHit(1)));
    }

    [Fact]
    public void A_Fill_Feeds_The_Rows_It_Holds_When_The_Buffer_And_Its_Rows_Are_Traced_Together()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [20] = [10], [21] = [10] },
                                           new Dictionary<long, IReadOnlyList<long>>());

        List<QueryTreeNode> nodes =
        [
        Node(10),
        Node(20, new QueryTreeRow { Name = "Row 1", Node = 21, IsHeld = true })
        ];

        var fill = new QueryTreeConnection(10, -1, 20, [new QueryTreeLine(0, 0, 1, 0)]);

        var scene = new QueryTreeScene(nodes, [], [fill], [], 0, 0, -1) { Lineage = lineage };

        Assert.Equal((true, false),
                     (QueryTreeValueRoute.Create([20], scene).IsActual(fill), QueryTreeValueRoute.Create([20, 21], scene).IsActual(fill)));
    }

    [Fact]
    public void A_Value_Read_From_A_Fed_Node_Is_Actual_From_That_Node_And_What_Fed_It_Earlier_Is_Sourced()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>>
                                           {
                                               [2] = [1, 5],
                                               [3] = [2],
                                               [6] = [3],
                                               [4] = [6],
                                               [5] = [4]
                                           },
                                           new Dictionary<long, IReadOnlyList<long>>())
        {
            Fed = [3]
        };

        List<QueryTreeNode> nodes =
        [
        Node(10, new QueryTreeRow { Name = "Scan Slot", Node = 1, IsHeld = true }),
        Node(20, new QueryTreeRow { Name = "Binding", Node = 2 }),
        Node(30, new QueryTreeRow { Name = "Record Page", Node = 3, IsHeld = true }),
        Node(40, new QueryTreeRow { Name = "Sort Slot", Node = 4, IsHeld = true }),
        Node(50, new QueryTreeRow { Name = "Load", Node = 5 }),
        Node(60, new QueryTreeRow { Name = "Rowset", Node = 6 })
        ];

        var scene = new QueryTreeScene(nodes, [], [], [], 0, 0, -1) { Lineage = lineage };

        var route = QueryTreeValueRoute.Create([4], scene);

        Assert.Equal(("1,2,5", true, true, true),
                     (string.Join(",", route.Sourced.Order()), route.IsActualNode(3), route.IsActualNode(6), route.IsActualNode(4)));
    }

    [Fact]
    public void A_Fill_On_A_Path_The_Row_Did_Not_Take_Is_Off_The_Route_Though_Both_Its_Ends_Are_On_It()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [20] = [10], [30] = [10] },
                                           new Dictionary<long, IReadOnlyList<long>>())
        {
            IdleLinks = [(10, 20)]
        };

        List<QueryTreeNode> nodes = [Node(10), Node(20), Node(30)];

        var idle = new QueryTreeConnection(10, -1, 20, [new QueryTreeLine(0, 0, 1, 0)], From: 10, To: 20);

        var taken = new QueryTreeConnection(10, -1, 30, [new QueryTreeLine(0, 0, 1, 0)], From: 10, To: 30);

        var scene = new QueryTreeScene(nodes, [], [idle, taken], [], 0, 0, -1) { Lineage = lineage };

        var route = QueryTreeValueRoute.Create([10], scene);

        Assert.Equal((true, false, true), (route.Route.Contains(20), route.IsOnRoute(idle), route.IsOnRoute(taken)));
    }

    [Fact]
    public void Lines_Into_A_Box_That_Only_Holds_The_Row_Are_Sourced_And_The_Line_On_From_The_Rowset_Is_Actual()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1], [3] = [1, 4], [4] = [1], [5] = [2] },
                                           new Dictionary<long, IReadOnlyList<long>>())
        {
            HoldingOnlyNodes = [3, 4]
        };

        List<QueryTreeNode> nodes =
        [
        Node(2, new QueryTreeRow { Name = "Data Set Session", Node = 3 }),
        Node(3, new QueryTreeRow { Name = "Row Scanner", Node = 4 }, new QueryTreeRow { Name = "Current Row" }),
        Node(4, new QueryTreeRow { Name = "Row", Node = 1 }),
        Node(5)
        ];

        var session = new QueryTreeConnection(2, 0, 3, [new QueryTreeLine(0, 0, 1, 0)]);

        var scanner = new QueryTreeConnection(3, 0, 4, [new QueryTreeLine(0, 0, 1, 0)]);

        var current = new QueryTreeConnection(3, 1, 4, [new QueryTreeLine(0, 0, 1, 0)], TargetRow: 0, From: 3, To: 1);

        var fill = new QueryTreeConnection(2, -1, 5, [new QueryTreeLine(0, 0, 1, 0)], From: 2, To: 5);

        var scene = new QueryTreeScene(nodes, [], [session, scanner, current, fill], [], 0, 0, -1) { Lineage = lineage };

        var route = QueryTreeValueRoute.Create([1], scene);

        Assert.Equal((true, false, false, false, true, true),
                     (route.IsOnRoute(current),
                      route.IsActual(current),
                      route.IsActual(scanner),
                      route.IsActual(session),
                      route.IsActual(fill),
                      QueryTreeValueRoute.Create([3], scene).IsActualNode(3)));
    }

    private static QueryTreeNode Node(long node, params QueryTreeRow[] rows)
        => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Rows = rows };
}
