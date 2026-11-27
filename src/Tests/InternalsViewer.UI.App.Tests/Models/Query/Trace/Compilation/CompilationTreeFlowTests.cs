using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation.Enums;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.Compilation;

public class CompilationTreeFlowTests
{
    [Fact]
    public void An_Arrow_Points_Where_Data_Arrives_Even_Through_A_Box_Between()
    {
        var flow = new CompilationTreeFlow([Box(1), Box(2), Box(3)], Lineage(new() { [2] = [1], [3] = [2] }));

        Assert.Equal((CompilationTreeArrow.Target, CompilationTreeArrow.Source), (flow.GetArrow(1, 3), flow.GetArrow(3, 1)));
    }

    [Fact]
    public void A_Box_Holding_Both_Ends_Of_A_Flow_Takes_Data_From_One_And_Passes_It_To_The_Other()
    {
        var holder = Box(3, Row("Rowset", 1), Row("Prefetch Buffer", 2));

        var flow = new CompilationTreeFlow([Box(1), Box(2), holder], Lineage(new() { [2] = [1] }));

        Assert.Equal((CompilationTreeArrow.Source, CompilationTreeArrow.Target), (flow.GetArrow(3, 1), flow.GetArrow(3, 2)));
    }

    [Fact]
    public void A_Line_With_No_Known_Flow_Has_No_Arrow_Unless_One_Is_Asked_For_At_Its_Target()
    {
        var flow = new CompilationTreeFlow([Box(1), Box(2), Box(4)], Lineage(new() { [2] = [1] }));

        Assert.Equal((CompilationTreeArrow.None, CompilationTreeArrow.Target), (flow.GetArrow(4, 1), flow.GetArrow(4, 1, hasArrow: true)));
    }

    [Fact]
    public void A_Link_Follows_The_Flow_Between_Its_Own_End_Nodes_When_Its_Boxes_Have_None()
    {
        var flow = new CompilationTreeFlow([Box(1), Box(2, Row("Column 3", 5))], Lineage(new() { [9] = [5] }));

        Assert.Equal(CompilationTreeArrow.Source, flow.GetArrow(1, 2, 9, 5));
    }

    private static CompilationTreeLineage Lineage(Dictionary<long, IReadOnlyList<long>> sources)
        => new(sources, new Dictionary<long, IReadOnlyList<long>>());

    private static CompilationTreeRow Row(string name, long node) => new() { Name = name, Node = node };

    private static CompilationTreeBox Box(long node, params CompilationTreeRow[] rows)
        => new() { Node = node, Name = $"Box {node}", Detail = string.Empty, Rows = rows };
}
