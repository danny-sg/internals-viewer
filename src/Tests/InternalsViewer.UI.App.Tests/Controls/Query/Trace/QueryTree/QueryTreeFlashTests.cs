using InternalsViewer.UI.App.Controls.Query;
using InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.App.Tests.Controls.Query.Trace.QueryTree;

public class QueryTreeFlashTests
{
    [Fact]
    public void A_Flash_Keeps_The_Arrow_It_Was_Lit_With_While_It_Fades_Where_Its_Line_Carries_No_Value()
    {
        List<QueryTreeNode> nodes =
        [
        Node(1, new QueryTreeRow { Name = "Column 1", Node = 2, IsHeld = true }),
        Node(3, new QueryTreeRow { Name = "Get Data", Node = 4 }),
        Node(6, new QueryTreeRow { Name = "Id", Node = 5, IsHeld = true })
        ];

        var reading = new GraphConnection(3, 0, 1, [new GraphLine(0, 0, 1, 0)], TargetRow: 0, From: 4, To: 2);

        var program = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [4] = [2], [5] = [4] },
                                           new Dictionary<long, IReadOnlyList<long>>());

        var direct = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [5] = [2] },
                                          new Dictionary<long, IReadOnlyList<long>>())
        {
            IdleNodes = [4]
        };

        var scene = new QueryTreeScene(nodes, [], [reading], [], 0, 0, -1) { Lineage = program };

        var flash = QueryTreeFlash.Light(new HighlightFade(),
                                         reading,
                                         QueryTreeValueRoute.Create([5], scene),
                                         new QueryTreeFlow(nodes, program),
                                         false,
                                         0);

        var redrawn = new QueryTreeFlow(nodes, direct).GetArrow(reading.Source, reading.Target, reading.From, reading.To, true);

        Assert.Equal((GraphArrow.Source, GraphArrow.Target), (flash.Arrow, redrawn));
    }

    private static QueryTreeNode Node(long node, params QueryTreeRow[] rows)
        => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Rows = rows };
}
