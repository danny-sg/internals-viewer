using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeRouterTests
{
    private const long Group = 7;

    [Fact]
    public void A_Line_In_A_Group_Passes_Straight_Over_A_Box_Nine_Pixels_Below_It()
    {
        var source = Box(1, 0, 0);

        var below = Box(2, 160, 20);

        var target = Box(3, 400, 0);

        var groups = new Dictionary<long, CompilationTreePanel> { [Group] = new(-6, -6, 512, 72) };

        var route = new CompilationTreeRouter([source, below, target], 12, groups).Route(source, -1, target);

        Assert.Equal([(100d, 11d, 400d, 11d)], route?.Lines.Select(l => (l.X1, l.Y1, l.X2, l.Y2)) ?? []);
    }

    [Fact]
    public void A_Line_Between_Two_Boxes_In_A_Group_Stays_Inside_It()
    {
        var source = Box(1, 100, 200);

        var wall = Box(2, 240, 194, 300);

        var target = Box(3, 400, 200);

        var groups = new Dictionary<long, CompilationTreePanel> { [Group] = new(94, 188, 412, 400) };

        var route = new CompilationTreeRouter([source, wall, target], 12, groups).Route(source, -1, target);

        Assert.DoesNotContain(route?.Lines ?? [], l => Math.Min(l.Y1, l.Y2) < 188 || Math.Min(l.X1, l.X2) < 94);
    }

    [Fact]
    public void A_Link_Keeps_Two_Lanes_Clear_Of_A_Data_Link_Beside_It()
    {
        var (dataSource, source) = (Box(1, 0, 0), Box(2, 0, 60));

        var (dataTarget, target) = (Box(3, 400, 300), Box(4, 400, 360));

        HashSet<(long, long)> data = [(1, 3), (3, 1)];

        var router = new CompilationTreeRouter([dataSource, source, dataTarget, target],
                                               12,
                                               new Dictionary<long, CompilationTreePanel>(),
                                               data);

        var dataRoute = router.Route(dataSource, -1, dataTarget)!;

        router.Add(new CompilationTreeConnection(1, -1, 3, dataRoute.Path), true);

        var route = router.Route(source, -1, target)!;

        var lanes = (dataRoute.Lines.Single(IsVertical).X1, route.Lines.Single(IsVertical).X1);

        Assert.True(Math.Abs(lanes.Item1 - lanes.Item2) >= 24);
    }

    [Fact]
    public void A_Link_To_A_Row_Enters_The_Target_Beside_That_Row()
    {
        var source = Box(1, 0, 0);

        var target = Box(2, 400, 0, 100);

        var route = new CompilationTreeRouter([source, target], 12, new Dictionary<long, CompilationTreePanel>())
            .Route(source, -1, target, targetRow: 2);

        var end = route!.Lines[^1];

        Assert.Equal((400d, 72d), (end.X2, end.Y2));
    }

    private static bool IsVertical(CompilationTreeLine line) => Math.Abs(line.X1 - line.X2) < 0.5 && Math.Abs(line.Y1 - line.Y2) > 0.5;

    private static CompilationTreeBox Box(long node, double x, double y, double height = 40)
        => new() { Node = node, Name = $"Node {node}", Detail = string.Empty, Panel = Group, X = x, Y = y, Width = 100, Height = height };
}
