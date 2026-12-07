using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreePinnedBandTests
{
    private const double BandHeight = 72;

    private static QueryTreeLine Across { get; } = new(52, 200, 28, 200, false);

    private static QueryTreeLine Up { get; } = new(28, 200, 28, 56, false);

    private static QueryTreeLine TreeLine { get; } = new(60, 120, 60, 160, false);

    private static QueryTreeLine BandLine { get; } = new(116, 30, 140, 30, false);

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

        Assert.Equal([Across, new QueryTreeLine(28, 200, 28, 114, false)], band.Tree.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Line_Into_The_Band_Steps_Across_In_The_Band_To_Its_Box()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 10, 50);

        Assert.Equal([new QueryTreeLine(18, 150, 18, 64, false),
                      new QueryTreeLine(18, 64, 28, 64, false),
                      new QueryTreeLine(28, 64, 28, 56, false)],
                     band.Band.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Line_Into_The_Band_Has_No_Step_Until_The_Tree_Scrolls_Across()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 0, 50);

        Assert.Equal([new QueryTreeLine(28, 150, 28, 64, false), new QueryTreeLine(28, 64, 28, 56, false)],
                     band.Band.Connections.Single().Lines.ToArray());
    }

    [Fact]
    public void A_Line_From_A_Box_Scrolled_Under_The_Band_Starts_At_The_Bottom_Of_The_Band()
    {
        var band = new QueryTreePinnedBand(CreateScene(), 0, 180);

        Assert.Equal(new QueryTreeLine(28, BandHeight, 28, 64, false), band.Band.Connections.Single().Lines[0]);
    }

    [Fact]
    public void A_Line_Out_Of_The_Band_Keeps_Its_Direction()
    {
        var scene = CreateScene([new QueryTreeConnection(1, -1, 2, [new QueryTreeLine(28, 56, 28, 200, false)])]);

        var band = new QueryTreePinnedBand(scene, 10, 50);

        Assert.Equal([new QueryTreeLine(28, 114, 28, 200, false),
                      new QueryTreeLine(28, 56, 28, 64, false),
                      new QueryTreeLine(28, 64, 18, 64, false),
                      new QueryTreeLine(18, 64, 18, 150, false)],
                     [.. band.Tree.Connections.Single().Lines, .. band.Band.Connections.Single().Lines]);
    }

    [Fact]
    public void Labels_Split_Between_The_Tree_And_The_Band()
    {
        var scene = new QueryTreeScene([], [], [], [], 400, 400, -1)
        {
            OutputBandHeight = BandHeight,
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
            OutputBandHeight = BandHeight
        };
}
