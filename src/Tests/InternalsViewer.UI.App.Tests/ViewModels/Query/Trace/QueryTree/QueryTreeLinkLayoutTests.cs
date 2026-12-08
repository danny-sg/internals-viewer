using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeLinkLayoutTests
{
    [Fact]
    public void A_Link_Between_Two_Rows_Of_One_Node_Loops_Out_Of_Its_Right_Side_From_One_Row_Into_The_Other()
    {
        var node = new QueryTreeNode
        {
            Id = 1,
            Name = "Node 1",
            Detail = string.Empty,
            Rows = [.. new[] { "a", "b", "c" }.Select(r => new QueryTreeRow { Name = r })]
        };

        List<QueryTreeLayoutItem> items = [new(node, -1)];

        QueryTreeNodeSizer.Size(items);

        (node.X, node.Y) = (100, 50);

        var tree = new QueryTreeLayoutTree(items, false, [], [], [], false);

        var scene = new QueryTreeSceneBuilder([node]);

        scene.SetContainers();

        var links = new QueryTreeLinkLayout(tree, scene, QueryTreeFlow.Empty, [new QueryTreeLink(1, 0, 1, TargetRow: 2)], true);

        var connection = Assert.Single(links.GetConnections());

        var right = node.X + node.Width;

        var (from, to) = (node.Y + QueryTreeGeometry.GetRowMiddle(node, 0), node.Y + QueryTreeGeometry.GetRowMiddle(node, 2));

        Assert.Equal((right, from, right, to, true),
                     (connection.Lines[0].X1,
                      connection.Lines[0].Y1,
                      connection.Lines[^1].X2,
                      connection.Lines[^1].Y2,
                      connection.Lines.All(l => Math.Min(l.X1, l.X2) >= right)));
    }
}
