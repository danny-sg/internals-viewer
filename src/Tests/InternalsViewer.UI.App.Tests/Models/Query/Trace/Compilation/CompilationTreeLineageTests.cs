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
}
