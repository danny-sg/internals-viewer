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

        CompilationTreeBox[] boxes = [dataSource, source, dataTarget, target];

        var router = new CompilationTreeRouter(boxes, 12, new Dictionary<long, CompilationTreePanel>(), Flow(boxes, 1, 3));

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

    [Fact]
    public void A_Row_With_Every_Right_Port_Taken_Still_Gets_A_Route()
    {
        var source = Box(1, 0, 0);

        var other = Box(2, 400, 0);

        var target = Box(3, 400, 300);

        var router = new CompilationTreeRouter([source, other, target], 12, new Dictionary<long, CompilationTreePanel>());

        foreach (var y in new[] { 27d, 32d, 37d })
        {
            router.Add(new CompilationTreeConnection(1, 0, 2, [new CompilationTreeLine(100, y, 400, y, false)]), true);
        }

        Assert.NotNull(router.Route(source, 0, target, isRightExitOnly: true));
    }

    [Theory]
    [InlineData(306, false)]
    [InlineData(330, true)]
    public void A_Line_Is_Not_Clear_When_Another_Route_Ends_Just_Before_It_On_The_Same_Line(double start, bool expected)
    {
        var (source, other, target, end) = (Box(1, 0, 400), Box(2, 0, 600), Box(3, 600, 400), Box(4, 600, 600));

        var router = new CompilationTreeRouter([source, other, target, end], 12, new Dictionary<long, CompilationTreePanel>());

        router.Add(new CompilationTreeConnection(2, -1, 4, [new CompilationTreeLine(200, 100, 300, 100, false)]), true);

        var isClear = router.IsClear(new CompilationTreeConnection(1, -1, 3, []), [new CompilationTreeLine(start, 100, 400, 100, false)]);

        Assert.Equal(expected, isClear);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Data_Link_Has_A_Straight_Lead_Long_Enough_For_An_Arrowhead_Where_The_Data_Arrives(bool isIntoSource)
    {
        var (source, target) = (Box(1, 0, 0), Box(2, 400, 300));

        CompilationTreeBox[] boxes = [source, target];

        var flow = isIntoSource ? Flow(boxes, 2, 1) : Flow(boxes, 1, 2);

        var router = new CompilationTreeRouter(boxes, 12, new Dictionary<long, CompilationTreePanel>(), flow);

        var route = router.Route(source, -1, target)!;

        var lead = isIntoSource ? route.Lines[0] : route.Lines[^1];

        Assert.True(Math.Abs(lead.X2 - lead.X1) + Math.Abs(lead.Y2 - lead.Y1) >= 12);
    }

    [Theory]
    [InlineData(390, false)]
    [InlineData(386, true)]
    public void A_Line_Is_Not_Clear_In_Front_Of_The_Arrowhead_On_A_Data_Link(double x, bool expected)
    {
        var (source, target, other, end) = (Box(1, 0, 0), Box(2, 400, 0), Box(3, 0, 400), Box(4, 600, 400));

        CompilationTreeBox[] boxes = [source, target, other, end];

        var router = new CompilationTreeRouter(boxes, 12, new Dictionary<long, CompilationTreePanel>(), Flow(boxes, 1, 2));

        router.Add(new CompilationTreeConnection(1, -1, 2, [new CompilationTreeLine(100, 11, 400, 11, false)]), true);

        var isClear = router.IsClear(new CompilationTreeConnection(3, -1, 4, []), [new CompilationTreeLine(x, -60, x, 80, false)]);

        Assert.Equal(expected, isClear);
    }

    private static CompilationTreeFlow Flow(IReadOnlyList<CompilationTreeBox> boxes, long from, long to)
        => new(boxes, new CompilationTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [to] = [from] },
                                                 new Dictionary<long, IReadOnlyList<long>>()));

    private static bool IsVertical(CompilationTreeLine line) => Math.Abs(line.X1 - line.X2) < 0.5 && Math.Abs(line.Y1 - line.Y2) > 0.5;

    private static CompilationTreeBox Box(long node, double x, double y, double height = 40)
        => new() { Node = node, Name = $"Node {node}", Detail = string.Empty, Panel = Group, X = x, Y = y, Width = 100, Height = height };
}
