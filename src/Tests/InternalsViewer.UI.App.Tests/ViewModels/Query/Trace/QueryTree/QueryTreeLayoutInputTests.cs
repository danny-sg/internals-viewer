using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using Windows.UI;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeLayoutInputTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Copied_Layout_Lays_Out_The_Same(bool hasData)
    {
        var input = CreateInput(hasData);

        var laidOut = input.Build();

        var copied = GraphLayout.Build(GraphLayoutInput.FromJson(input.Graph!.ToJson()));

        var isRouted = laidOut.Containers.Count > 0 && laidOut.Connections.Count(c => c.Source == 6 && c.Lines.Count > 1) == 3;

        Assert.Equal((Describe(laidOut), true), (Describe(copied), isRouted));
    }

    [Fact]
    public void A_Copied_Layout_Keeps_The_Size_The_App_Gave_Each_Box()
    {
        var input = CreateInput(true);

        input.Build();

        var sized = CreateInput(true).Items;

        QueryTreeNodeSizer.Size(sized);

        var copy = GraphLayoutInput.FromJson(input.Graph!.ToJson());

        var (scan, program) = (copy.Items.First(i => i.Node.Id == 1).Node, copy.Items.First(i => i.Node.Id == 6).Node);

        var (scanSize, programSize) = (sized[1].Node, sized[6].Node);

        Assert.Equal(("CQueryScan", (long?)2, scanSize.Width, scanSize.Height, true, (long?)5, programSize.Width, programSize.Height),
                     (scan.Name,
                      scan.Container,
                      scan.Width,
                      scan.Height,
                      program.HasContainerHeader,
                      program.Panel,
                      program.Width,
                      program.Height));
    }

    [Fact]
    public void A_Layout_Input_Lays_Out_With_The_Search_Buffer_It_Is_Given()
    {
        var buffer = new GraphSearchBuffer();

        CreateInput(true).Build(buffer: buffer);

        Assert.NotEmpty(buffer.States);
    }

    private static QueryTreeLayoutInput CreateInput(bool hasData)
    {
        static QueryTreeRow Row(string name, int depth = 0) => new() { Name = name, Depth = depth };

        var statement = new QueryTreeNode
        {
            Id = 0,
            Name = "CXStmtSelect",
            Detail = string.Empty,
            Rows = [Row("Statement"), Row("Query Scan"), Row("Output Executor")]
        };

        var scan = new QueryTreeNode
        {
            Id = 1,
            Name = "CQueryScan",
            Detail = string.Empty,
            Container = 2,
            Watch = new QueryTreeWatch(true, false, () => { }) { Watches = [new TraceTreeWatch(1, 8, 4)] },
            Badges = [new QueryTreeBadge("Scan", Color.FromArgb(255, 10, 20, 30))],
            Activity = new QueryTreeActivity([new QueryTreeActivitySpan(0, 0.5, null)], []),
            Rows = [Row("Execution Context"), Row("Query"), Row("Query Execution Context"), Row("Root Iterator")]
        };

        var profile = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 2,
            ContainerColour = Color.FromArgb(255, 200, 100, 50),
            Rows = [Row("Inputs")]
        };

        var top = new QueryTreeNode
        {
            Id = 3,
            Name = "CQScanTopSortNew",
            Detail = string.Empty,
            Container = 2,
            Rows = [Row("Top Count"), Row("Inputs"), Row("Rowset"), Row("Prefetch Buffer")]
        };

        var buffer = new QueryTreeNode
        {
            Id = 4,
            Name = "Prefetch Buffer",
            Detail = string.Empty,
            Container = 2,
            Rows = [Row("Column 1"), Row("Column 2"), Row("Column 3"), Row("Column 4")]
        };

        var output = new QueryTreeNode
        {
            Id = 5,
            Name = "Output Executor",
            Detail = string.Empty,
            Panel = 5,
            Rows = [Row("Evaluator"), Row("Current Instruction")]
        };

        var program = new QueryTreeNode
        {
            Id = 6,
            Name = "CEsComp",
            Detail = string.Empty,
            Panel = 5,
            Operator = "Compare",
            FixedWidth = 40,
            Rows =
            [
                new QueryTreeRow { Name = "I", Headings = ["Handler", "Operand"] },
                new QueryTreeRow
                {
                    Index = "0",
                    Name = "GetDataFromXvar8 With A Long Name",
                    Detail = "1",
                    Depth = 1,
                    Cells = [new QueryTreeCell("Push 1")],
                    OuterLabels = [new QueryTreeOuterLabel("Left")]
                },
                Row("GetDataFromXvar", 1),
                Row("SetMultData", 1),
                Row("End", 1)
            ]
        };

        var lineage = new QueryTreeLineage(new Dictionary<long, IReadOnlyList<long>> { [4] = [6] },
                                           new Dictionary<long, IReadOnlyList<long>> { [4] = [2] })
        {
            IdleLinks = [(6, 4)]
        };

        return new QueryTreeLayoutInput([new(statement, -1),
                                         new(scan, 0, 1, IsOwned: true),
                                         new(profile, 1, 3),
                                         new(top, 2, 0, IsOwned: true, IsRight: true),
                                         new(buffer, 3, 3, IsOwned: true),
                                         new(output, 0, 2, IsOwned: true),
                                         new(program, 5, -1, IsOwned: true)],
                                        -1,
                                        [new(6, 1, 4, TargetRow: 1),
                                         new(6, 2, 4, TargetRow: 2),
                                         new(6, 3, 4, IsDotted: true, TargetRow: 3),
                                         new(1, 2, 3, Label: "Rows")],
                                        GraphDirection.LeftRight,
                                        lineage,
                                        hasData);
    }

    private static string Describe(QueryTreeScene scene)
        => string.Join(Environment.NewLine,
        [
            .. scene.Nodes.Select(n => $"{n.Id} {n.X} {n.Y} {n.Width} {n.Height}"),
            .. scene.Containers.Select(c => $"{c.Node} {c.X} {c.Y} {c.Width} {c.Height}"),
            .. scene.Connections.Select(c => $"{c.Source} {c.Row} {c.Target} {string.Join(" ", c.Lines.Select(Describe))}"),
            $"{scene.Width} {scene.Height} {scene.Hops.Length}"
        ]);

    private static string Describe(GraphScene scene)
        => string.Join(Environment.NewLine,
        [
            .. scene.Nodes.Select(n => $"{n.Id} {n.X} {n.Y} {n.Width} {n.Height}"),
            .. scene.Containers.Select(c => $"{c.Node} {c.X} {c.Y} {c.Width} {c.Height}"),
            .. scene.Connections.Select(c => $"{c.Source} {c.Row} {c.Target} {string.Join(" ", c.Lines.Select(Describe))}"),
            $"{scene.Width} {scene.Height} {scene.Hops.Length}"
        ]);

    private static string Describe(GraphLine line) => $"{line.X1},{line.Y1},{line.X2},{line.Y2}";
}
