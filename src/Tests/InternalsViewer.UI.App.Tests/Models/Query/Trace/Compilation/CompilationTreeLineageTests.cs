using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.Compilation;

public class CompilationTreeLineageTests
{
    [Fact]
    public void A_Route_Runs_Up_Through_Sources_And_Down_Through_Uses_But_Not_Into_Siblings()
    {
        var lineage = new CompilationTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1], [3] = [2], [4] = [1], [5] = [3] },
                                                 new Dictionary<long, IReadOnlyList<long>>());

        Assert.Equal("1,2,3,5", string.Join(",", lineage.GetRoute(3).Order()));
    }

    [Fact]
    public void A_Route_Includes_The_Boxes_Its_Values_Pass_Through_Without_Following_Them()
    {
        var lineage = new CompilationTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [1], [7] = [9] },
                                                 new Dictionary<long, IReadOnlyList<long>> { [2] = [9] });

        Assert.Equal("1,2,9", string.Join(",", lineage.GetRoute(2).Order()));
    }

    [Fact]
    public void What_Filled_The_First_Place_Holding_The_Value_Is_Sourced_And_The_Rest_Is_Actual()
    {
        var lineage = new CompilationTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [2] = [8], [8] = [9], [5] = [2], [4] = [5] },
                                                 new Dictionary<long, IReadOnlyList<long>>());

        CompilationTreeBox[] boxes =
        [
            Box(1, new CompilationTreeRow { Name = "Column 2", Node = 2, IsHeld = true }),
            Box(3, new CompilationTreeRow { Name = "Text Field", Node = 4, IsHeld = true }),
            Box(6, new CompilationTreeRow { Name = "Get Data", Node = 5 }),
            Box(8, new CompilationTreeRow { Name = "Row", Node = 9 })
        ];

        var route = lineage.GetRoute(5);

        Assert.Equal("8,9", string.Join(",", lineage.GetSourced(route, boxes).Order()));
    }

    [Fact]
    public void Data_Flows_From_The_Box_Holding_A_Source_To_The_Box_Using_It()
    {
        var lineage = new CompilationTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [5] = [2] },
                                                 new Dictionary<long, IReadOnlyList<long>> { [4] = [9] });

        CompilationTreeBox[] boxes =
        [
            Box(1, new CompilationTreeRow { Name = "Column 2", Node = 2 }),
            Box(3, new CompilationTreeRow { Name = "Text Field", Node = 4 }),
            Box(6, new CompilationTreeRow { Name = "Get Data", Node = 5 }),
            Box(8, new CompilationTreeRow { Name = "Row", Node = 9 })
        ];

        Assert.Equal("1>6,8>3", string.Join(",", lineage.GetBoxFlows(boxes).Order().Select(f => $"{f.From}>{f.To}")));
    }

    private static CompilationTreeBox Box(long node, params CompilationTreeRow[] rows)
        => new() { Node = node, Name = $"Box {node}", Detail = string.Empty, Rows = rows };
}
