using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeSceneTests
{
    private static QueryTreeScene Scene { get; } =
        new([], [], [], [new(1, 9, 10), new(16, 24, 10), new(46, 54, 10), new(16, 24, 30)], 0, 0, -1);

    [Fact]
    public void A_Horizontal_Line_Has_The_Hops_Along_It()
        => Assert.Equal([new QueryTreeHop(1, 9, 10), new QueryTreeHop(16, 24, 10)],
                        Scene.GetHops(new QueryTreeLine(40, 10, 0, 10)).ToArray());

    [Fact]
    public void A_Vertical_Line_Has_No_Hops()
        => Assert.Equal(0, Scene.GetHops(new QueryTreeLine(20, 0, 20, 40)).Length);

    [Fact]
    public void A_Connection_Is_Found_By_Its_Target_Row_When_One_Row_Links_Twice_Into_One_Node()
    {
        var row = new QueryTreeConnection(1, 0, 2, [new QueryTreeLine(0, 0, 10, 0)], TargetRow: 0);

        var box = new QueryTreeConnection(1, 0, 2, [new QueryTreeLine(0, 0, 0, 10)]);

        var scene = new QueryTreeScene([], [], [row, box], [], 0, 0, -1);

        Assert.Same(box, scene.GetConnection(box with { Lines = [] }));
    }

    [Fact]
    public void A_Line_Is_Idle_Only_When_No_Line_Still_In_Use_Shares_It()
    {
        var shared = new QueryTreeLine(0, 0, 10, 0);

        var own = new QueryTreeLine(10, 0, 10, 20);

        var other = new QueryTreeLine(10, 0, 30, 0);

        var scene = new QueryTreeScene([],
                                       [shared, own, other],
                                       [new QueryTreeConnection(1, -1, 2, [shared, own]),
                                        new QueryTreeConnection(1, -1, 3, [shared, other])],
                                       [],
                                       0,
                                       0,
                                       -1)
        {
            Lineage = QueryTreeLineage.Empty with { IdleNodes = [2] }
        };

        Assert.Equal([own], scene.IdleLines.ToArray());
    }
}
