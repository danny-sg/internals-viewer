using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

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

    [Fact]
    public void Only_The_Flows_Into_A_Flowing_Node_Are_Flowing()
    {
        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [5] = [2] },
                                           new Dictionary<long, IReadOnlyList<long>> { [4] = [9] })
        {
            Flowing = new HashSet<long> { 5 }
        };

        QueryTreeNode[] nodes =
        [
        Node(1, new QueryTreeRow { Name = "Column 2", Node = 2 }),
        Node(3, new QueryTreeRow { Name = "Text Field", Node = 4 }),
        Node(6, new QueryTreeRow { Name = "Get Data", Node = 5 }),
        Node(8, new QueryTreeRow { Name = "Row", Node = 9 })
        ];

        Assert.Equal("1>6", string.Join(",", lineage.GetFlowingNodeFlows(nodes).Order().Select(f => $"{f.From}>{f.To}")));
    }

    private static QueryTreeNode Node(long node, params QueryTreeRow[] rows)
        => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Rows = rows };
}
