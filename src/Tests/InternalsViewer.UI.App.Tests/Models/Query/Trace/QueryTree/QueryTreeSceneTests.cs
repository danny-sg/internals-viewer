using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeSceneTests
{
    private static QueryTreeScene Scene { get; } =
        new([], [], [], [new(1, 9, 10), new(16, 24, 10), new(46, 54, 10), new(16, 24, 30)], 0, 0, -1);

    [Fact]
    public void A_Horizontal_Line_Has_The_Hops_Along_It()
        => Assert.Equal([new GraphHop(1, 9, 10), new GraphHop(16, 24, 10)],
                        Scene.GetHops(new GraphLine(40, 10, 0, 10)).ToArray());

    [Fact]
    public void A_Vertical_Line_Has_No_Hops()
        => Assert.Equal(0, Scene.GetHops(new GraphLine(20, 0, 20, 40)).Length);

    [Fact]
    public void A_Connection_Is_Found_By_Its_Target_Row_When_One_Row_Links_Twice_Into_One_Node()
    {
        var row = new GraphConnection(1, 0, 2, [new GraphLine(0, 0, 10, 0)], TargetRow: 0);

        var box = new GraphConnection(1, 0, 2, [new GraphLine(0, 0, 0, 10)]);

        var scene = new QueryTreeScene([], [], [row, box], [], 0, 0, -1);

        Assert.Same(box, scene.GetConnection(box with { Lines = [] }));
    }

    [Fact]
    public void A_Line_Is_Idle_Only_When_No_Line_Still_In_Use_Shares_It()
    {
        var shared = new GraphLine(0, 0, 10, 0);

        var own = new GraphLine(10, 0, 10, 20);

        var other = new GraphLine(10, 0, 30, 0);

        var scene = new QueryTreeScene([],
                                       [shared, own, other],
                                       [new GraphConnection(1, -1, 2, [shared, own]),
                                        new GraphConnection(1, -1, 3, [shared, other])],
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
