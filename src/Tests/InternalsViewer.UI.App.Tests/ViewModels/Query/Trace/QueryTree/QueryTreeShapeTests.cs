using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeShapeTests
{
    [Fact]
    public void A_Tree_With_The_Same_Boxes_Rows_And_Links_Has_The_Same_Shape_Whatever_Its_Values()
    {
        var shape = new QueryTreeShape([Item(1, -1, "1"), Item(2, 1, "1")], [new QueryTreeLink(1, 0, 2)]);

        Assert.True(shape.Matches(new QueryTreeShape([Item(2, 1, "5"), Item(1, -1, "9")], [new QueryTreeLink(1, 0, 2)])));
    }

    [Fact]
    public void A_Box_That_Appears_Moves_Or_Changes_Its_Rows_Or_A_New_Link_Changes_The_Shape()
    {
        var shape = new QueryTreeShape([Item(1, -1, "1"), Item(2, 1, "1")], [new QueryTreeLink(1, 0, 2)]);

        Assert.Equal((false, false, false, false),
                     (shape.Matches(new QueryTreeShape([Item(1, -1, "1"), Item(2, 1, "1"), Item(3, 1, "1")], [new QueryTreeLink(1, 0, 2)])),
                      shape.Matches(new QueryTreeShape([Item(1, -1, "1"), Item(2, -1, "1")], [new QueryTreeLink(1, 0, 2)])),
                      shape.Matches(new QueryTreeShape([Item(1, -1, "1"), Item(2, 1, "1", "2")], [new QueryTreeLink(1, 0, 2)])),
                      shape.Matches(new QueryTreeShape([Item(1, -1, "1"), Item(2, 1, "1")], []))));
    }

    private static QueryTreeLayoutItem Item(long node, long parent, params string[] values)
        => new(new QueryTreeNode
               {
                   Id = node,
                   Name = $"Node {node}",
                   Detail = string.Empty,
                   Rows = [.. values.Select(v => new QueryTreeRow { Name = "Value", Detail = v })]
               },
               parent,
               false);
}
