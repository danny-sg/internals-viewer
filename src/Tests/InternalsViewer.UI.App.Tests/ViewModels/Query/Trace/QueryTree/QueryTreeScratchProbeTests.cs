using System.Text;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeScratchProbeTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Probe(bool isValueContained, bool isPositioned)
    {
        static QueryTreeNode Member(int id, long? container, string name, params string[] rows) => new()
        {
            Id = id,
            Name = name,
            Detail = string.Empty,
            Container = container,
            Rows = [.. rows.Select(r => new QueryTreeRow { Name = r })]
        };

        var rowset = new QueryTreeNode
        {
            Id = 10,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Container = 10,
            Align = "Storage Engine",
            Rows = [.. new[] { "Data Set Session", "HoBt Id", "Predicate", "Row" }.Select(r => new QueryTreeRow { Name = r })]
        };

        var session = Member(11, 10, "IndexDataSetSession", "Row Scanner", "Current Row", "Key Range", "B-Tree Manager", "Shared HoBt");

        var value = Member(5, isValueContained ? null : null, "CValSetRange", "Range Interval", "Rowset");

        List<QueryTreeLayoutItem> items =
        [
            new(Member(1, null, "Owner", "Rowset", "Value"), -1),
            new(rowset, 1, 0),
            new(session, 10, 0, IsOwned: true, IsRight: isPositioned),
            new(value, 1, 1, IsOwned: true)
        ];

        var scene = QueryTreeLayout.Build(items, links: [new(5, 1, 10)], direction: QueryTreeDirection.LeftRight);

        var text = new StringBuilder();

        foreach (var node in scene.Nodes)
        {
            text.AppendLine($"{node.Id,3} {node.Name,-24} x {node.X,7:0.#} y {node.Y,7:0.#} r {node.X + node.Width,7:0.#} b {node.Y + node.Height,7:0.#}");
        }

        foreach (var container in scene.Containers)
        {
            text.AppendLine($"container {container.Node} x {container.X:0.#} y {container.Y:0.#} r {container.X + container.Width:0.#} b {container.Y + container.Height:0.#}");
        }

        foreach (var connection in scene.Connections.Where(c => c.Source == 5 && c.Target == 10))
        {
            foreach (var line in connection.Lines)
            {
                var gapX = Math.Max(Math.Max(session.X - Math.Max(line.X1, line.X2), Math.Min(line.X1, line.X2) - session.X - session.Width), 0);

                var gapY = Math.Max(Math.Max(session.Y - Math.Max(line.Y1, line.Y2), Math.Min(line.Y1, line.Y2) - session.Y - session.Height), 0);

                text.AppendLine($"line {line.X1:0.#},{line.Y1:0.#} -> {line.X2:0.#},{line.Y2:0.#} from session {Math.Max(gapX, gapY):0.#}");
            }
        }

        Assert.Fail(text.ToString());
    }
}
