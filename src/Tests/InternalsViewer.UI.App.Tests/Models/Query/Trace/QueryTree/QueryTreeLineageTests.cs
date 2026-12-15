using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeLineageTests
{
    [Fact]
    public void A_Route_Runs_Up_Through_Sources_And_Down_Through_Uses_But_Not_Into_Siblings()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1], [3] = [2], [4] = [1], [5] = [3] },
                                           new Dictionary<long, IReadOnlyList<long>>());

        Assert.Equal("1,2,3,5", string.Join(",", lineage.GetRoute(3).Order()));
    }

    [Fact]
    public void A_Route_Includes_The_Nodes_Its_Values_Pass_Through_Without_Following_Them()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1], [7] = [9] },
                                           new Dictionary<long, IReadOnlyList<long>> { [2] = [9] });

        Assert.Equal("1,2,9", string.Join(",", lineage.GetRoute(2).Order()));
    }

    [Fact]
    public void A_Route_From_Several_Values_Holds_The_Route_Of_Each()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1], [3] = [2], [4] = [1], [5] = [3] },
                                           new Dictionary<long, IReadOnlyList<long>> { [4] = [9] });

        Assert.Equal("1,2,3,4,5,9", string.Join(",", lineage.GetRoute([3, 4]).Order()));
    }

    [Fact]
    public void A_Route_Runs_Down_Into_A_Fed_Node_But_Not_Past_It_And_Up_Through_It()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1], [3] = [2], [4] = [3] },
                                           new Dictionary<long, IReadOnlyList<long>>())
        {
            Fed = [3]
        };

        Assert.Equal(("1,2,3", "1,2,3,4"),
                     (string.Join(",", lineage.GetRoute(1).Order()), string.Join(",", lineage.GetRoute(4).Order())));
    }

    [Fact]
    public void What_Fed_A_Node_Earlier_Is_Feeding_Except_The_Direct_Path_From_The_Value_To_It()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>>
                                           {
                                               [2] = [1, 5],
                                               [3] = [2],
                                               [6] = [3],
                                               [4] = [6],
                                               [5] = [4]
                                           },
                                           new Dictionary<long, IReadOnlyList<long>> { [2] = [7] })
        {
            Fed = [3]
        };

        Assert.Equal("1,2,5,7", string.Join(",", lineage.GetFeeding([4]).Order()));
    }

    [Fact]
    public void What_Filled_The_First_Place_Holding_The_Value_Is_Sourced_And_The_Rest_Is_Actual()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [8], [8] = [9], [5] = [2], [4] = [5] },
                                           new Dictionary<long, IReadOnlyList<long>>());

        QueryTreeNode[] nodes =
        [
        Node(1, new QueryTreeRow { Name = "Column 2", Node = 2, IsHeld = true }),
        Node(3, new QueryTreeRow { Name = "Text Field", Node = 4, IsHeld = true }),
        Node(6, new QueryTreeRow { Name = "Get Data", Node = 5 }),
        Node(8, new QueryTreeRow { Name = "Row", Node = 9 })
        ];

        var route = lineage.GetRoute(5);

        Assert.Equal("8,9", string.Join(",", lineage.GetSourced(route, nodes).Order()));
    }

    [Fact]
    public void Data_Flows_From_The_Node_Holding_A_Source_To_The_Node_Using_It()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [5] = [2] },
                                           new Dictionary<long, IReadOnlyList<long>> { [4] = [9] });

        QueryTreeNode[] nodes =
        [
        Node(1, new QueryTreeRow { Name = "Column 2", Node = 2 }),
        Node(3, new QueryTreeRow { Name = "Text Field", Node = 4 }),
        Node(6, new QueryTreeRow { Name = "Get Data", Node = 5 }),
        Node(8, new QueryTreeRow { Name = "Row", Node = 9 })
        ];

        Assert.Equal("1>6,8>3", string.Join(",", lineage.GetNodeFlows(nodes).Order().Select(f => $"{f.From}>{f.To}")));
    }

    [Theory]
    [InlineData(1, -1, 2, null, null, true)]
    [InlineData(3, 0, 4, 2L, 4L, true)]
    [InlineData(3, 0, 4, 5L, 4L, true)]
    [InlineData(3, 0, 4, 6L, 4L, false)]
    public void A_Line_Is_Idle_When_It_Touches_An_Idle_Box_Or_Is_A_Fill_On_A_Path_Not_Taken(long source,
                                                                                            int row,
                                                                                            long target,
                                                                                            long? from,
                                                                                            long? to,
                                                                                            bool expected)
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>>(), new Dictionary<long, IReadOnlyList<long>>())
        {
            IdleNodes = [2],
            IdleLinks = [(5, 4)]
        };

        var connection = new GraphConnection(source, row, target, [new GraphLine(0, 0, 1, 0)], From: from, To: to);

        Assert.Equal(expected, lineage.IsIdle(connection));
    }

    private static QueryTreeNode Node(long node, params QueryTreeRow[] rows)
        => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Rows = rows };
}
