using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeCollapseTests
{
    private static readonly CompilationTreeCollapseItem[] Items =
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
        var collapse = Build([1]);

        Assert.Equal((true, true, false), (collapse.IsCollapsed(1), collapse.HasNewInside(1), collapse.HasNewInside(4)));
    }

    [Fact]
    public void An_Object_Without_Children_Is_Never_Collapsed()
        => Assert.False(Build([4]).IsCollapsed(4));

    [Fact]
    public void A_Subtree_Holds_An_Object_And_Everything_Below_It_Even_When_Collapsed()
        => Assert.Equal([1, 2, 3], Build([1]).GetSubtree(1).Order().ToArray());

    [Fact]
    public void A_Collapsed_Container_Hides_Its_Own_Boxes_And_Hangs_Inner_Operators_From_Its_Root()
    {
        (long, long, bool)[] boxes = [(1, -1, true), (2, 1, false), (3, 2, false), (4, 2, true), (5, 4, false), (6, 1, true)];

        var (inside, moved) = CompilationTreeCollapse.GetContainerCollapse(boxes, new HashSet<long> { 1 });

        Assert.Equal(("2,3", "4>1"), (string.Join(",", inside.Order()), string.Join(",", moved.Select(p => $"{p.Key}>{p.Value}"))));
    }

    private static CompilationTreeCollapse Build(long[] collapsed)
        => CompilationTreeCollapse.Build(Items, new HashSet<long>(collapsed));

    private static long[] GetVisible(CompilationTreeCollapse collapse) => [.. Items.Select(i => i.Node).Where(collapse.IsVisible)];
}
