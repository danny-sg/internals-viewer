using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeSceneBuilderTests
{
    private const double LineY = 100;

    [Fact]
    public void Three_Crossings_A_Lane_Apart_Are_Stepped_Over_Together()
        => Assert.Equal([new QueryTreeHop(46, 78, LineY, 3)], GetHops([50, 62, 74], []));

    [Fact]
    public void Two_Crossings_A_Lane_Apart_Keep_A_Hop_Each()
        => Assert.Equal([new QueryTreeHop(46, 54, LineY), new QueryTreeHop(58, 66, LineY)], GetHops([50, 62], []));

    [Fact]
    public void Crossings_More_Than_A_Lane_Apart_Keep_A_Hop_Each()
        => Assert.Equal(3, GetHops([50, 70, 90], []).Count(h => !h.IsStep));

    [Fact]
    public void A_Run_Of_Crossings_Is_Not_Stepped_Over_A_Junction()
        => Assert.DoesNotContain(GetHops([50, 62, 74, 86], [68]), h => h.IsStep);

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
