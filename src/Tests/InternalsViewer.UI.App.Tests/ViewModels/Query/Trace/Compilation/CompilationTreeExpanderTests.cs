using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeExpanderTests
{
    private static readonly CompilationTreeCollapseItem[] Items =
    [
        new(0, -1, false),
        new(1, 0, false),
        new(2, 1, false),
        new(3, 2, false),
        new(4, 0, false)
    ];

    private static readonly (long Node, int Row)[] Rows = [(0, 0), (0, 1), (1, 0), (3, 2)];

    private static readonly (long Node, int Row, long Box)[] Anchors = [(0, 0, 1), (0, 1, 4), (1, 0, 2)];

    private static readonly CompilationTreeExpander Expander =
        new(CompilationTreeCollapse.Build(Items, new HashSet<long>()),
            Rows.ToLookup(r => r.Node, r => r.Row),
            Anchors.ToLookup(a => (a.Node, a.Row), a => a.Box),
            new HashSet<(long Node, int Row)> { (1, 0) });

    [Fact]
    public void Expand_All_On_An_Object_Opens_It_And_Everything_Below_It()
    {
        var collapsed = new HashSet<long> { 0, 1, 2 };

        var toggled = new HashSet<(long Node, int Row)> { (0, 1) };

        Expander.SetNode(0, true, collapsed, toggled);

        Assert.Equal((string.Empty, "(1, 0)"), (Show(collapsed), Show(toggled)));
    }

    [Fact]
    public void Collapse_All_On_An_Object_Closes_It_And_Everything_Below_It_But_Leaves_Its_Parent()
    {
        var collapsed = new HashSet<long>();

        var toggled = new HashSet<(long Node, int Row)> { (1, 0) };

        Expander.SetNode(1, false, collapsed, toggled);

        Assert.Equal(("1, 2", "(3, 2)"), (Show(collapsed), Show(toggled)));
    }

    [Fact]
    public void Expand_All_On_A_Variable_Opens_What_It_Holds_But_Not_The_Other_Variables()
    {
        var collapsed = new HashSet<long> { 2 };

        var toggled = new HashSet<(long Node, int Row)> { (0, 0), (0, 1) };

        Expander.SetRow(0, 0, true, collapsed, toggled);

        Assert.Equal((string.Empty, "(0, 1), (1, 0)"), (Show(collapsed), Show(toggled)));
    }

    [Fact]
    public void Collapse_All_On_A_Variable_Closes_It_And_What_It_Holds()
    {
        var collapsed = new HashSet<long>();

        var toggled = new HashSet<(long Node, int Row)> { (1, 0) };

        Expander.SetRow(0, 0, false, collapsed, toggled);

        Assert.Equal(("1, 2", "(0, 0), (3, 2)"), (Show(collapsed), Show(toggled)));
    }

    [Fact]
    public void Only_An_Object_With_Something_To_Collapse_Can_Expand_All()
        => Assert.Equal((true, true, false), (Expander.HasToggles(1), Expander.HasToggles(3), Expander.HasToggles(4)));

    private static string Show<T>(IEnumerable<T> items) => string.Join(", ", items.Order());
}
