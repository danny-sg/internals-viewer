using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeExpanderTests
{
    private static readonly QueryTreeCollapseItem[] Items =
    [
        new(0, -1, false),
        new(1, 0, false),
        new(2, 1, false),
        new(3, 2, false),
        new(4, 0, false)
    ];

    private static readonly (long Node, int Row)[] Rows = [(0, 0), (0, 1), (1, 0), (3, 2)];

    private static readonly QueryTreeExpander Expander =
        new(QueryTreeCollapse.Build(Items, new HashSet<long>()),
            Rows.ToLookup(r => r.Node, r => r.Row),
            new HashSet<(long Node, int Row)> { (1, 0) },
            new Dictionary<long, bool> { [1] = true, [2] = false });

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
    public void Expand_All_On_The_Tree_Opens_Every_Object_Row_And_Container_And_Keeps_Containers_Of_Other_Positions()
    {
        var collapsed = new HashSet<long> { 0, 1, 2 };

        var toggled = new HashSet<(long Node, int Row)> { (0, 1) };

        var containers = new HashSet<long> { 2, 5 };

        Expander.ExpandAll(collapsed, toggled, containers);

        Assert.Equal((string.Empty, "(1, 0)", "1, 5"), (Show(collapsed), Show(toggled), Show(containers)));
    }

    [Fact]
    public void Collapse_All_On_The_Tree_Closes_Every_Container_And_Keeps_Containers_Of_Other_Positions()
    {
        var containers = new HashSet<long> { 1, 5 };

        Expander.CollapseContainers(containers);

        Assert.Equal("2, 5", Show(containers));
    }

    [Fact]
    public void Only_An_Object_With_Something_To_Collapse_Can_Expand_All()
        => Assert.Equal((true, true, false), (Expander.HasToggles(1), Expander.HasToggles(3), Expander.HasToggles(4)));

    private static string Show<T>(IEnumerable<T> items) => string.Join(", ", items.Order());
}
