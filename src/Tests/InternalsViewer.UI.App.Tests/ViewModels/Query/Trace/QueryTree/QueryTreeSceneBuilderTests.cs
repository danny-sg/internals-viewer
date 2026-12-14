using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeSceneBuilderTests
{
    private const double LineY = 100;

    [Theory]
    [InlineData(-4, false, 0)]
    [InlineData(-3, false, 1)]
    [InlineData(0, true, 4)]
    [InlineData(3, true, 7)]
    [InlineData(4, true, 0)]
    public void Final_Border_Leaves_Four_Pixels_Around_A_Bend_Or_Fork(double offset, bool isFork, double growth)
    {
        var scene = ContainerScene();

        var border = scene.Containers[1].X + scene.Containers[1].Width;

        var x = border + offset;

        scene.Lines.Add(new QueryTreeLine(x - 20, LineY, isFork ? x + 20 : x, LineY));
        scene.Lines.Add(new QueryTreeLine(x, LineY, x, LineY + 10));

        scene.SetContainers(isFinal: true);

        Assert.Equal(border + growth, scene.Containers[1].X + scene.Containers[1].Width);
    }

    [Fact]
    public void Straight_Lines_Can_Cross_At_The_Border_Without_Moving_It()
    {
        var scene = ContainerScene();

        var before = scene.Containers[1];

        var x = before.X + before.Width;

        scene.Lines.Add(new QueryTreeLine(x - 20, LineY, x + 20, LineY));
        scene.Lines.Add(new QueryTreeLine(x, LineY - 10, x, LineY + 10));

        scene.SetContainers(isFinal: true);

        Assert.Equal(before, scene.Containers[1]);
    }

    private static QueryTreeSceneBuilder ContainerScene()
    {
        var node = new QueryTreeNode { Id = 1, Container = 1, Name = "Root", Detail = string.Empty, X = 60, Y = 60, Width = 80, Height = 80 };

        var scene = new QueryTreeSceneBuilder([node]);

        scene.SetContainers();

        return scene;
    }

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
    public void A_Crossing_Whose_Hop_Would_Come_Within_A_Radius_Of_A_Step_Joins_The_Step()
        => Assert.Equal([new QueryTreeHop(42, 83, LineY, 3)], GetHops([50, 62, 75], []));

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
