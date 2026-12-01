using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeFlowTests
{
    [Fact]
    public void An_Arrow_Points_Where_Data_Arrives_Even_Through_A_Node_Between()
    {
        var flow = new QueryTreeFlow([Node(1), Node(2), Node(3)], Lineage(new() { [2] = [1], [3] = [2] }));

        Assert.Equal((QueryTreeArrow.Target, QueryTreeArrow.Source), (flow.GetArrow(1, 3), flow.GetArrow(3, 1)));
    }

    [Fact]
    public void A_Node_Holding_Both_Ends_Of_A_Flow_Takes_Data_From_One_And_Passes_It_To_The_Other()
    {
        var holder = Node(3, Row("Rowset", 1), Row("Prefetch Buffer", 2));

        var flow = new QueryTreeFlow([Node(1), Node(2), holder], Lineage(new() { [2] = [1] }));

        Assert.Equal((QueryTreeArrow.Source, QueryTreeArrow.Target), (flow.GetArrow(3, 1), flow.GetArrow(3, 2)));
    }

    [Fact]
    public void A_Line_With_No_Known_Flow_Has_No_Arrow_Unless_One_Is_Asked_For_At_Its_Target()
    {
        var flow = new QueryTreeFlow([Node(1), Node(2), Node(4)], Lineage(new() { [2] = [1] }));

        Assert.Equal((QueryTreeArrow.None, QueryTreeArrow.Target), (flow.GetArrow(4, 1), flow.GetArrow(4, 1, hasArrow: true)));
    }

    [Fact]
    public void A_Link_Follows_The_Flow_Between_Its_Own_End_Nodes_When_Its_Nodes_Have_None()
    {
        var flow = new QueryTreeFlow([Node(1), Node(2, Row("Column 3", 5))], Lineage(new() { [9] = [5] }));

        Assert.Equal(QueryTreeArrow.Source, flow.GetArrow(1, 2, 9, 5));
    }

    [Fact]
    public void A_Line_Flows_From_Either_End_Only_When_Data_Arrived_At_Its_Target()
    {
        var lineage = Lineage(new() { [2] = [1], [3] = [1] }) with { Flowing = new HashSet<long> { 2 } };

        var flow = new QueryTreeFlow([Node(1), Node(2), Node(3)], lineage);

        Assert.Equal((true, true, false), (flow.IsFlowing(1, 2), flow.IsFlowing(2, 1), flow.IsFlowing(1, 3)));
    }

    private static QueryTreeLineage Lineage(Dictionary<long, IReadOnlyList<long>> sources)
        => new(sources, new Dictionary<long, IReadOnlyList<long>>());

    private static QueryTreeRow Row(string name, long node) => new() { Name = name, Node = node };

    private static QueryTreeNode Node(long node, params QueryTreeRow[] rows)
        => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Rows = rows };
}
