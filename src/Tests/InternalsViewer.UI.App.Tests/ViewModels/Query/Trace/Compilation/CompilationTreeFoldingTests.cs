using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeFoldingTests
{
    private static readonly CompilationTreeFoldItem[] Items =
    [
        new(0, -1, false),
        new(1, 0, false),
        new(2, 1, false),
        new(3, 2, true),
        new(4, 0, false)
    ];

    [Fact]
    public void Everything_Is_Visible_By_Default()
        => Assert.Equal([0, 1, 2, 3, 4], GetVisible(Build([])));

    [Fact]
    public void A_Collapsed_Object_Hides_Everything_Below_It()
        => Assert.Equal([0, 1, 4], GetVisible(Build([1])));

    [Fact]
    public void A_Collapsed_Object_Knows_Something_New_Is_Inside()
    {
        var folding = Build([1]);

        Assert.Equal((true, true, false), (folding.IsCollapsed(1), folding.HasNewInside(1), folding.HasNewInside(4)));
    }

    [Fact]
    public void An_Object_Without_Children_Is_Never_Collapsed()
        => Assert.False(Build([4]).IsCollapsed(4));

    [Fact]
    public void A_Subtree_Holds_An_Object_And_Everything_Below_It_Even_When_Collapsed()
        => Assert.Equal([1, 2, 3], Build([1]).GetSubtree(1).Order().ToArray());

    private static CompilationTreeFolding Build(long[] collapsed)
        => CompilationTreeFolding.Build(Items, new HashSet<long>(collapsed));

    private static long[] GetVisible(CompilationTreeFolding folding) => [.. Items.Select(i => i.Node).Where(folding.IsVisible)];
}
