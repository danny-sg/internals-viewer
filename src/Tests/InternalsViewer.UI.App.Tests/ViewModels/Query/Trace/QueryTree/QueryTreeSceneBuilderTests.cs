using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeSceneBuilderTests
{
    private const double LineY = 100;

    [Fact]
    public void Three_Crossings_A_Lane_Apart_Are_Stepped_Over_Together_Level_A_Hop_Before_The_First_And_After_The_Last()
        => Assert.Equal([new QueryTreeHop(42, 82, LineY, 3)], GetHops([50, 62, 74], []));

    [Fact]
    public void A_Step_Stops_At_The_End_Of_Its_Line()
        => Assert.Equal([new QueryTreeHop(0, 38, LineY, 3)], GetHops([6, 18, 30], []));

    [Fact]
    public void Two_Crossings_A_Lane_Apart_Are_Stepped_Over_Together()
        => Assert.Equal([new QueryTreeHop(42, 70, LineY, 2)], GetHops([50, 62], []));

    [Fact]
    public void A_Crossing_On_Its_Own_Keeps_Its_Hop()
        => Assert.Equal([new QueryTreeHop(46, 54, LineY)], GetHops([50], []));

    [Fact]
    public void Crossings_More_Than_A_Lane_Apart_Keep_A_Hop_Each()
        => Assert.Equal(3, GetHops([50, 70, 90], []).Count(h => !h.IsStep));

    [Fact]
    public void A_Step_Never_Passes_Over_A_Junction()
        => Assert.DoesNotContain(GetHops([50, 62, 74, 86], [68]), h => h.Left < 68 && h.Right > 68);

    private static QueryTreeHop[] GetHops(double[] crossings, double[] junctions)
    {
        var scene = new QueryTreeSceneBuilder([]);

        scene.Connections.Add(new QueryTreeConnection(1, 0, 2, [new QueryTreeLine(0, LineY, 200, LineY)]));

        scene.Connections.AddRange(crossings.Select((x, index) => GetVertical(10 + index, x, 2 * LineY)));

        scene.Connections.AddRange(junctions.Select((x, index) => GetVertical(40 + index, x, LineY)));

        return scene.Build(1000, 1000, -1, QueryTreeLineage.Empty, [], [], []).Hops;
    }

    private static QueryTreeConnection GetVertical(long id, double x, double bottom)
        => new(id, 0, id + 100, [new QueryTreeLine(x, 0, x, bottom)]);
}
