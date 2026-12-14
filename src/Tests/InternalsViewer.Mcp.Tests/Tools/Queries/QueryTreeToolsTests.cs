using InternalsViewer.Mcp.Documents;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.Mcp.Tests.Documents;
using InternalsViewer.Mcp.Tools.Queries;
using ModelContextProtocol;
using static InternalsViewer.Mcp.Tests.TestRuns;

namespace InternalsViewer.Mcp.Tests.Tools.Queries;

[Trait("Category", "Unit")]
public class QueryTreeToolsTests
{
    private const long Statement = 0xA1;

    private const long QueryScan = 0xB2;

    private const long Scan = 0xC3;

    [Fact]
    public async Task Query_Tree_Prints_Each_Node_With_Its_Rows_And_What_Hangs_From_Them()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Tree();

        Assert.Equal((McpQueryTreeMode.Execution, false), commands.Opened);
        Assert.Contains("Execution Trace of Query tab q1", text);
        Assert.Contains("#A1 CXStmtSelect", text);
        Assert.Contains("r0 Query Scan", text);
        Assert.Contains("└─ #B2 CQueryScan", text);
        Assert.Contains("#C3 CQScanTableScanNew (Table Scan (Node 1))", text);
        Assert.Contains("r1 Id = 42 [current]", text);
    }

    [Fact]
    public async Task Query_Tree_Leaves_Out_Values_The_Tree_Hides()
    {
        var tree = ExecutionTree() with { Mode = McpQueryTreeMode.Compilation, Title = "Compilation Tree" };

        tree.Nodes[2] = tree.Nodes[2] with { IsValueHidden = true };

        var text = await Create(new RecordingTree(), tree).Tree("compilation");

        Assert.Contains("r1 Id [current]", text);
        Assert.DoesNotContain("42", text);
    }

    [Fact]
    public async Task Query_Tree_Find_Prints_Only_The_Matching_Nodes()
    {
        var text = await Create(new RecordingTree(), ExecutionTree()).Tree(find: "table scan");

        Assert.Contains("#C3 CQScanTableScanNew", text);
        Assert.DoesNotContain("CXStmtSelect", text);
    }

    [Fact]
    public async Task Query_Tree_Prints_What_The_User_Sees_Of_Each_Box_And_Row()
    {
        var tree = ExecutionTree();

        tree.Nodes[1] = tree.Nodes[1] with
        {
            IsSummary = true,
            IsAbsent = true,
            Badges = ["Iterator"],
            Rows = [new McpQueryTreeRow(string.Empty, string.Empty) { CurrentCall = "GetRow" }]
        };

        tree.Nodes[2] = tree.Nodes[2] with
        {
            IsContainerCollapsed = true,
            Rows =
            [
                new McpQueryTreeRow("Rowset", "dbo.Orders") { IsListCollapsed = true },
                new McpQueryTreeRow("Id", "42") { IsBreakpoint = true },
                new McpQueryTreeRow(string.Empty, string.Empty) { CurrentCall = string.Empty }
            ]
        };

        tree = tree with { Links = [new McpQueryTreeEdge(Scan, 0, Statement, "Owner") { TargetRow = 0, IsFill = true }] };

        var text = await Create(new RecordingTree(), tree).Tree();

        Assert.Contains("#B2 CQueryScan {Iterator} [not present] [summary]", text);
        Assert.Contains("r0 Current Call = GetRow", text);
        Assert.Contains("[container collapsed]", text);
        Assert.Contains("r0 Rowset = dbo.Orders [collapsed] → #A1 r0 (Owner) [fills]", text);
        Assert.Contains("r1 Id = 42 [breakpoint]", text);
        Assert.Contains("r2 Current Call = (idle)", text);
    }

    [Fact]
    public async Task Query_Tree_Says_Why_A_Tree_Is_Empty()
    {
        var tree = new McpQueryTree { Title = "Execution Trace", EmptyText = "No Query Run in This Trace" };

        Assert.Equal("No Query Run in This Trace", await Create(new RecordingTree(), tree).Tree());
    }

    [Fact]
    public async Task Query_Tree_Rejects_A_Tree_It_Does_Not_Have()
        => await Assert.ThrowsAsync<McpException>(() => Create(new RecordingTree(), ExecutionTree()).Tree("plan"));

    [Fact]
    public async Task Query_Tree_Indicate_Points_At_A_Row_By_Number_And_A_Node_By_Name()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Indicate([new QueryTreeTools.TreeTarget("#A1", "r0"),
                                                                     new QueryTreeTools.TreeTarget("table scan", Label: "Scan")],
                                                                    "The scan reads the row");

        var step = Assert.Single(commands.Indicated!.Value.Request.Steps);

        Assert.Equal(McpQueryTreeMode.Execution, commands.Indicated.Value.Mode);
        Assert.Equal((McpQueryTreeMode.Execution, true), commands.Opened);
        Assert.Equal([new McpQueryTreeIndicatorTarget(Statement, 0, null), new McpQueryTreeIndicatorTarget(Scan, -1, "Scan")],
                     step.Targets);
        Assert.Equal("The scan reads the row", step.Comment);
        Assert.Null(step.Playhead);
        Assert.Contains("points at CXStmtSelect r0 Query Scan, CQScanTableScanNew (Scan) in the Execution Trace", text);
    }

    [Fact]
    public async Task Query_Tree_Indicate_Points_At_A_Row_By_Name()
    {
        var commands = new RecordingTree();

        await Create(commands, ExecutionTree()).Indicate([new QueryTreeTools.TreeTarget("#C3", "id")], "Here");

        Assert.Equal(1, commands.Indicated!.Value.Request.Steps[0].Targets[0].Row);
    }

    [Fact]
    public async Task Query_Tree_Indicate_Moves_The_Playhead_To_A_Position()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Indicate([new QueryTreeTools.TreeTarget("#B2")], "Here", playhead: "1E:0");

        Assert.Equal(At(0x1E), commands.Indicated!.Value.Request.Steps[0].Playhead?.Position);
        Assert.Contains("playhead at 1E:0", text);
    }

    [Theory]
    [InlineData("NoSuchNode", null, "No node in the Execution Trace matches 'NoSuchNode'")]
    [InlineData("#FF", null, "No node #FF in the Execution Trace")]
    [InlineData("#XYZ", null, "is not a node id")]
    [InlineData("#C3", "r9", "has 2 rows, so there is no row r9")]
    [InlineData("#C3", "NoSuchRow", "No row of CQScanTableScanNew matches 'NoSuchRow'")]
    public async Task Query_Tree_Indicate_Reports_A_Target_That_Is_Not_In_The_Tree(string node, string? row, string expected)
    {
        var commands = new RecordingTree();

        var exception = await Assert.ThrowsAsync<McpException>(
            () => Create(commands, ExecutionTree()).Indicate([new QueryTreeTools.TreeTarget(node, row)], "Here"));

        Assert.Contains(expected, exception.Message);
        Assert.Null(commands.Indicated);
    }

    [Fact]
    public async Task Query_Tree_Indicate_Needs_A_Target_And_A_Comment()
    {
        var tools = Create(new RecordingTree(), ExecutionTree());

        await Assert.ThrowsAsync<McpException>(() => tools.Indicate([], "Here"));
        await Assert.ThrowsAsync<McpException>(() => tools.Indicate([new QueryTreeTools.TreeTarget("#A1")], " "));
    }

    [Fact]
    public async Task Query_Tree_Indicate_Moves_To_A_Result_Row_Only_In_The_Execution_Trace()
    {
        var tree = ExecutionTree() with { Mode = McpQueryTreeMode.Compilation, Title = "Compilation Tree" };

        var exception = await Assert.ThrowsAsync<McpException>(
            () => Create(new RecordingTree(), tree).Indicate([new QueryTreeTools.TreeTarget("#A1")],
                                                             "Here",
                                                             tree: "compilation",
                                                             playhead: "row 1"));

        Assert.Contains("row N moves the playhead to a result row of the Execution Trace", exception.Message);
    }

    [Fact]
    public async Task Query_Tree_Walkthrough_Gives_Every_Step_But_The_Last_A_Next_Button()
    {
        var commands = new RecordingTree();

        var steps = new List<QueryTreeTools.TreeWalkthroughStep>
        {
            new([new QueryTreeTools.TreeTarget("#A1")], "First"),
            new([new QueryTreeTools.TreeTarget("#C3", "r1")], "Second")
        };

        var text = await Create(commands, ExecutionTree()).Walkthrough(steps, wait: 0);

        Assert.Equal([true, false], commands.Indicated!.Value.Request.Steps.Select(s => s.HasNext));
        Assert.Contains("with 2 steps in the Execution Trace", text);
        Assert.Contains("2. CQScanTableScanNew r1 Id", text);
    }

    [Fact]
    public async Task Query_Tree_Walkthrough_Needs_Steps_Within_The_Limit()
    {
        var tools = Create(new RecordingTree(), ExecutionTree());

        var step = new QueryTreeTools.TreeWalkthroughStep([new QueryTreeTools.TreeTarget("#A1")], "Here");

        await Assert.ThrowsAsync<McpException>(() => tools.Walkthrough([]));
        await Assert.ThrowsAsync<McpException>(() => tools.Walkthrough([.. Enumerable.Repeat(step, 21)]));
    }

    [Fact]
    public async Task Query_Tree_Indicate_Wait_Says_How_It_Closed()
    {
        var commands = new RecordingTree { Close = new McpIndicatorResult(McpIndicatorClose.Stopped, 1, 4) };

        var id = Guid.NewGuid();

        var text = await Create(commands, ExecutionTree()).IndicateWait(id.ToString(), seconds: 20);

        Assert.Equal((id, TimeSpan.FromSeconds(20)), commands.Waited);
        Assert.Contains("The user closed the walkthrough at step 2 of 4.", text);
    }

    [Fact]
    public async Task Query_Tree_Indicate_Wait_Is_Bounded_And_Says_When_It_Is_Still_Open()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).IndicateWait(Guid.NewGuid().ToString(), seconds: 600);

        Assert.Equal(TimeSpan.FromSeconds(50), commands.Waited?.Timeout);
        Assert.Contains("Still open after 50 seconds. Call query_tree_indicate_wait", text);
    }

    [Fact]
    public async Task Query_Tree_Indicate_Wait_Needs_An_Indicator_Id()
        => await Assert.ThrowsAsync<McpException>(() => Create(new RecordingTree(), ExecutionTree()).IndicateWait("not-an-id"));

    [Fact]
    public async Task Query_Tree_Indicate_Clear_Says_Whether_One_Was_Open()
    {
        Assert.Equal("Cleared the indicator.", await Create(new RecordingTree { HasIndicator = true }, ExecutionTree()).IndicateClear());
        Assert.Equal("No indicator was open.", await Create(new RecordingTree(), ExecutionTree()).IndicateClear());
    }

    private static McpQueryTree ExecutionTree() => new()
    {
        Mode = McpQueryTreeMode.Execution,
        Title = "Execution Trace",
        PathName = "Query",
        Nodes =
        [
            new McpQueryTreeNode(Statement, "CXStmtSelect", string.Empty) { Rows = [new McpQueryTreeRow("Query Scan", string.Empty)] },
            new McpQueryTreeNode(QueryScan, "CQueryScan", string.Empty),
            new McpQueryTreeNode(Scan, "CQScanTableScanNew", string.Empty)
            {
                Operator = "Table Scan (Node 1)",
                Rows =
                [
                    new McpQueryTreeRow("Rowset", "dbo.Orders"),
                    new McpQueryTreeRow("Id", "42") { IsData = true, IsCurrent = true }
                ]
            }
        ],
        Branches = [new McpQueryTreeEdge(Statement, 0, QueryScan, null), new McpQueryTreeEdge(QueryScan, -1, Scan, null)]
    };

    private static QueryTreeTools Create(RecordingTree commands, McpQueryTree tree)
    {
        var document = new TestDocument { Run = TestRuns.Create(), TreeCommands = commands, Trees = [tree] };

        return new QueryTreeTools(new McpDocumentResolver(new TestDocumentSource(document)));
    }
}
