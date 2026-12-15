using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreePinnedBandTests
{
    private const double BandHeight = 72;

    private static QueryTreeLine Across { get; } = new(52, 200, 28, 200);

    private static QueryTreeLine Up { get; } = new(28, 200, 28, 56);

    private static QueryTreeLine TreeLine { get; } = new(60, 120, 60, 160);

    private static QueryTreeLine BandLine { get; } = new(116, 30, 140, 30);

    private static QueryTreeLine Rising { get; } = new(300, 200, 300, 27);

    private static QueryTreeLine Along { get; } = new(300, 27, 116, 27);

    [Fact]
    public void Boxes_Split_Between_The_Tree_And_The_Band()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 0, 0);

        Assert.Equal((2L, 1L), (band.Tree.Nodes.Single().Id, band.Band.Nodes.Single().Id));
    }

    [Fact]
    public void Lines_Stay_In_The_Area_They_Are_Drawn_In()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 10, 50);

        Assert.Equal((true, false, true, false),
                     (band.Tree.Lines.Contains(TreeLine),
                      band.Tree.Lines.Contains(BandLine),
                      band.Band.Lines.Contains(BandLine),
                      band.Band.Lines.Contains(TreeLine)));
    }

    [Fact]
    public void A_Line_Into_The_Band_Rises_In_The_Tree_To_Where_The_Band_Is_Pinned()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 10, 50);

        Assert.Equal([Across, new QueryTreeLine(28, 200, 28, 114)], band.Tree.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Line_Into_The_Band_Has_Its_Arrowhead_At_Its_Box_And_None_Where_The_Band_Cuts_It()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 10, 50);

        Assert.Equal(((QueryTreeLine?)null, new QueryTreeLine(28, 64, 28, 56)),
                     (band.Tree.GetArrowLine(band.Tree.Connections.Single(), QueryTreeArrow.Target),
                      band.Band.GetArrowLine(band.Band.Connections.Single(), QueryTreeArrow.Target)));
    }

    [Fact]
    public void A_Line_Into_The_Band_Steps_Across_In_The_Band_To_Its_Box()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 10, 50);

        Assert.Equal([new QueryTreeLine(18, 150, 18, 64),
                      new QueryTreeLine(18, 64, 28, 64),
                      new QueryTreeLine(28, 64, 28, 56)],
                     band.Band.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Line_Into_The_Band_Has_No_Step_Until_The_Tree_Scrolls_Across()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 0, 50);

        Assert.Equal([new QueryTreeLine(28, 150, 28, 64), new QueryTreeLine(28, 64, 28, 56)],
                     band.Band.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Line_From_A_Box_Scrolled_Under_The_Band_Starts_At_The_Bottom_Of_The_Band()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 0, 180);

        Assert.Equal(new QueryTreeLine(28, BandHeight, 28, 64), band.Band.Connections.Single().Lines[0]);
    }

    [Fact]
    public void A_Line_Out_Of_The_Band_Keeps_Its_Direction()
    {
        var scene = CreateScene([new QueryTreeConnection(1, -1, 2, [new QueryTreeLine(28, 56, 28, 200)])]);

        var band = new QueryTreePinnedBand(scene, 10, 50);

        Assert.Equal([new QueryTreeLine(28, 114, 28, 200),
                      new QueryTreeLine(28, 56, 28, 64),
                      new QueryTreeLine(28, 64, 18, 64),
                      new QueryTreeLine(18, 64, 18, 150)],
                     [.. band.Tree.Connections.Single().Lines, .. band.Band.Connections.Single().Lines]);
    }

    [Fact]
    public void A_Line_That_Turns_Along_The_Band_Into_Its_Box_Turns_Where_It_Comes_Up_With_No_Step()
    {
        var band = new QueryTreePinnedBand(CreateSideScene(), 100, 50);

        Assert.Equal([new QueryTreeLine(200, 150, 200, 64), new QueryTreeLine(200, 64, 200, 27), new QueryTreeLine(200, 27, 116, 27)],
                     band.Band.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Line_Along_The_Band_Is_Drawn_From_Where_It_Turns()
    {
        var band = new QueryTreePinnedBand(CreateSideScene(), 100, 50);

        Assert.Equal((true, false), (band.Band.Lines.Contains(new QueryTreeLine(200, 27, 116, 27)), band.Band.Lines.Contains(Along)));
    }

    [Fact]
    public void A_Line_Scrolled_Under_Its_Box_Steps_Out_Only_Far_Enough_To_Turn_Into_It()
    {
        var band = new QueryTreePinnedBand(CreateSideScene(), 250, 50);

        Assert.Equal([new QueryTreeLine(50, 150, 50, 64),
                      new QueryTreeLine(50, 64, 128, 64),
                      new QueryTreeLine(128, 64, 128, 27),
                      new QueryTreeLine(128, 27, 116, 27)],
                     band.Band.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Label_On_A_Line_Along_The_Band_Stays_Centred_On_What_Is_Left_Of_It()
    {
        var band = new QueryTreePinnedBand(CreateSideScene(), 100, 50);

        Assert.Equal(138, band.Band.Labels.Single().X);
    }

    [Fact]
    public void A_Label_Is_Left_Out_When_Its_Line_Along_The_Band_Is_Too_Short_For_It()
    {
        var band = new QueryTreePinnedBand(CreateSideScene(), 160, 50);

        Assert.Empty(band.Band.Labels);
    }

    [Fact]
    public void Labels_Split_Between_The_Tree_And_The_Band()
    {
        var scene = new QueryTreeScene([], [], [], [], 400, 400, -1)
        {
            PinnedBandHeight = BandHeight,
            Labels = [new QueryTreeLabel(30, 60, 40, 16, "Band"), new QueryTreeLabel(30, 120, 40, 16, "Tree")]
        };

        var band = new QueryTreePinnedBand(scene, 0, 0);

        Assert.Equal(("Tree", "Band"), (band.Tree.Labels.Single().Text, band.Band.Labels.Single().Text));
    }

    private static QueryTreeScene CreateScene(List<QueryTreeConnection>? connections = null)
        => new([new QueryTreeNode { Id = 1, Name = "Output", Detail = string.Empty, X = 16, Y = 16, Width = 100, Height = 40 },
                new QueryTreeNode { Id = 2, Name = "Scan", Detail = string.Empty, X = 52, Y = 88, Width = 100, Height = 140 }],
               [Across, Up, TreeLine, BandLine],
               connections ?? [new QueryTreeConnection(2, 0, 1, [Across, Up])],
               [],
               400,
               400,
               -1)
        {
            PinnedBandHeight = BandHeight
        };

    private static QueryTreeScene CreateSideScene()
        => new([new QueryTreeNode { Id = 1, Name = "Output", Detail = string.Empty, X = 16, Y = 16, Width = 100, Height = 40 },
                new QueryTreeNode { Id = 2, Name = "Scan", Detail = string.Empty, X = 200, Y = 88, Width = 100, Height = 140 }],
               [Rising, Along],
               [new QueryTreeConnection(2, -1, 1, [Rising, Along])],
               [],
               400,
               400,
               -1)
        {
            PinnedBandHeight = BandHeight,
            Labels = [new QueryTreeLabel(188, 9, 40, 16, "Direct Select", Line: Along)]
        };
}
