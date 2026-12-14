using InternalsViewer.Mcp.Documents;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.Mcp.Tests.Documents;
using InternalsViewer.Mcp.Tools.Queries;
using ModelContextProtocol;
using static InternalsViewer.Mcp.Tests.TestRuns;

namespace InternalsViewer.Mcp.Tests.Tools.Queries;

[Trait("Category", "Unit")]
public class QueryTreeCommandToolsTests
{
    private const long Statement = 0xA1;

    private const long Hash = 0xB2;

    private const long Scan = 0xC3;

    [Fact]
    public async Task Expand_Collapses_What_A_Row_Leads_To()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Expand(false, node: "#A1", row: "r0");

        Assert.Equal((McpQueryTreeMode.Execution, McpQueryTreeToggle.Row, Statement, 0), commands.Toggled);
        Assert.Equal("Collapsed Query Scan of CXStmtSelect in the Execution Trace.", text);
    }

    [Fact]
    public async Task Expand_Leaves_A_Row_That_Is_Already_Expanded()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Expand(node: "#A1", row: "r0");

        Assert.Null(commands.Toggled);
        Assert.Equal("Query Scan of CXStmtSelect is already expanded.", text);
    }

    [Fact]
    public async Task Expand_Opens_The_Elements_Of_A_List_Row()
    {
        var commands = new RecordingTree();

        await Create(commands, ExecutionTree()).Expand(node: "#C3", row: "Keys");

        Assert.Equal((McpQueryTreeMode.Execution, McpQueryTreeToggle.List, Scan, 1), commands.Toggled);
    }

    [Fact]
    public async Task Expand_Switches_A_Summary_Box_To_Its_Detail()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Expand(part: "detail", node: "CQScanHash");

        Assert.Equal((McpQueryTreeMode.Execution, McpQueryTreeToggle.Summary, Hash, -1), commands.Toggled);
        Assert.Equal("CQScanHash (Hash Match (Node 0)) now shows its detail in the Execution Trace.", text);
    }

    [Fact]
    public async Task Expand_Collapses_The_Container_A_Box_Sits_In()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Expand(false, part: "container", node: "#C3");

        Assert.Equal((McpQueryTreeMode.Execution, McpQueryTreeToggle.Container, Hash, -1), commands.Toggled);
        Assert.Contains("Collapsed the container of CQScanHash (Hash Match (Node 0))", text);
    }

    [Fact]
    public async Task Expand_Without_A_Node_Expands_The_Whole_Tree()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Expand();

        Assert.Equal((McpQueryTreeMode.Execution, (long?)null, true), commands.Expanded);
        Assert.Equal("Expanded everything in the Execution Trace.", text);
    }

    [Fact]
    public async Task Expand_All_Under_A_Box_Collapses_Everything_Below_It()
    {
        var commands = new RecordingTree();

        await Create(commands, ExecutionTree()).Expand(false, part: "all", node: "#A1");

        Assert.Equal((McpQueryTreeMode.Execution, (long?)Statement, false), commands.Expanded);
    }

    [Theory]
    [InlineData("box", "#C3", null, "Nothing hangs from CQScanTableScanNew")]
    [InlineData("detail", "#A1", null, "CXStmtSelect has no Summary and Detail")]
    [InlineData("container", "#A1", null, "CXStmtSelect is not in a plan operator's container")]
    [InlineData("row", "#C3", "r0", "Rowset of CQScanTableScanNew (Table Scan (Node 1)) does not lead to anything")]
    [InlineData("all", "#C3", null, "Nothing under CQScanTableScanNew (Table Scan (Node 1)) expands or collapses")]
    [InlineData("row", "#A1", null, "part row needs a row of CXStmtSelect")]
    [InlineData("hinge", "#A1", null, "'hinge' is not a part")]
    public async Task Expand_Reports_A_Part_The_Target_Does_Not_Have(string part, string node, string? row, string expected)
    {
        var commands = new RecordingTree();

        var exception = await Assert.ThrowsAsync<McpException>(
            () => Create(commands, ExecutionTree()).Expand(part: part, node: node, row: row));

        Assert.Contains(expected, exception.Message);
        Assert.Null(commands.Toggled);
        Assert.Null(commands.Expanded);
    }

    [Fact]
    public async Task Fields_Lists_The_Menu_With_The_Shown_Fields_Ticked()
    {
        var text = await Create(new RecordingTree { Choices = Menu() }, ExecutionTree()).Fields("#C3");

        Assert.Contains("Fields of CQScanTableScanNew (Table Scan (Node 1)) in the Execution Trace", text);
        Assert.Contains("[x] Rowset (default)", text);
        Assert.Contains("[ ] Keys", text);
        Assert.Contains("Calls" + Environment.NewLine + "  GetRow" + Environment.NewLine + "    Arguments", text);
        Assert.Contains("      [ ] pRow", text);
        Assert.Contains("    [ ] Return", text);
    }

    [Fact]
    public async Task Fields_Shows_And_Hides_Fields_By_Their_Names_In_The_Menu()
    {
        var commands = new RecordingTree { Choices = Menu() };

        var text = await Create(commands, ExecutionTree()).Fields("#C3", show: ["keys", "Calls › GetRow › Return"], hide: ["Rowset"]);

        Assert.Equal([(Scan, -1, ["Keys"], true), (Scan, -1, ["Calls", "GetRow", "Return"], true), (Scan, -1, ["Rowset"], false)],
                     commands.FieldChanges.Select(c => (c.Node, c.Row, c.Path, c.IsVisible)),
                     new FieldChangeComparer());
        Assert.Contains("Showed Calls › GetRow › Return.", text);
        Assert.Contains("Hid Rowset.", text);
        Assert.Contains("[x] Keys", text);
    }

    [Fact]
    public async Task Fields_Finds_A_Call_Field_By_Its_Last_Name_When_Only_One_Has_It()
    {
        var commands = new RecordingTree { Choices = Menu() };

        await Create(commands, ExecutionTree()).Fields("#C3", show: ["pRow"]);

        Assert.Equal(["Calls", "GetRow", "Arguments", "pRow"], Assert.Single(commands.FieldChanges).Path);
    }

    [Fact]
    public async Task Fields_Leaves_A_Field_That_Is_Already_Shown()
    {
        var commands = new RecordingTree { Choices = Menu() };

        var text = await Create(commands, ExecutionTree()).Fields("#C3", show: ["Rowset"]);

        Assert.Empty(commands.FieldChanges);
        Assert.Contains("Rowset is already shown.", text);
    }

    [Theory]
    [InlineData("Calls", "Calls is a submenu. Pick one of Calls › GetRow › Arguments › pRow, Calls › GetRow › Return")]
    [InlineData("NoSuchField", "No field 'NoSuchField' in the menu of CQScanTableScanNew")]
    public async Task Fields_Changes_Nothing_When_A_Name_Is_Not_A_Field(string field, string expected)
    {
        var commands = new RecordingTree { Choices = Menu() };

        var exception = await Assert.ThrowsAsync<McpException>(
            () => Create(commands, ExecutionTree()).Fields("#C3", show: ["Keys", field]));

        Assert.Contains(expected, exception.Message);
        Assert.Empty(commands.FieldChanges);
    }

    [Fact]
    public async Task Fields_Reset_Undoes_The_Changes_For_The_Box()
    {
        var commands = new RecordingTree { Choices = Menu() };

        var text = await Create(commands, ExecutionTree()).Fields("#C3", reset: true);

        Assert.Equal((Scan, -1), commands.FieldsReset);
        Assert.Contains("Put back the fields of CQScanTableScanNew", text);
    }

    [Fact]
    public async Task Fields_Needs_A_Box_With_A_Field_Menu()
    {
        var exception = await Assert.ThrowsAsync<McpException>(() => Create(new RecordingTree(), ExecutionTree()).Fields("#A1"));

        Assert.Contains("CXStmtSelect has no field menu", exception.Message);
    }

    [Fact]
    public async Task Step_By_Change_Says_Where_It_Moved_And_What_Changed()
    {
        var after = ExecutionTree() with { Position = At(0x1E) };

        after.Nodes[2] = after.Nodes[2] with
        {
            Rows = [new McpQueryTreeRow("Rowset", "dbo.Orders"), new McpQueryTreeRow("Keys", "43") { IsNew = true }]
        };

        List<McpQueryTree> trees = [ExecutionTree()];

        var commands = new RecordingTree { Trees = trees, AfterStep = after };

        var text = await Create(commands, trees).Step();

        Assert.Equal((McpQueryTreeStep.Change, true, (long?)null, -1), commands.Stepped);
        Assert.Contains("Moved to the next change of a value on screen at 1E:0.", text);
        Assert.Contains("#C3 CQScanTableScanNew (Table Scan (Node 1)) r1 Keys = 43", text);
    }

    [Fact]
    public async Task Step_By_Change_Goes_To_The_Next_Breakpoint_When_Breakpoints_Are_Set()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree() with { HasBreakpoints = true }).Step(forward: false);

        Assert.Equal((McpQueryTreeStep.Change, false, (long?)null, -1), commands.Stepped);
        Assert.Contains("Moved to the previous breakpoint", text);
    }

    [Fact]
    public async Task Step_Says_When_There_Is_Nothing_To_Step_To()
    {
        var text = await Create(new RecordingTree { IsMoved = false }, ExecutionTree() with { Position = At(0x2A) }).Step("row");

        Assert.Equal("There is no next result row from the playhead at 2A:0.", text);
    }

    [Fact]
    public async Task Step_By_Value_Steps_The_Row_Given()
    {
        var commands = new RecordingTree();

        var text = await Create(commands, ExecutionTree()).Step("value", node: "#C3", row: "Rowset");

        Assert.Equal((McpQueryTreeStep.Value, true, (long?)Scan, 0), commands.Stepped);
        Assert.Contains("Moved to the next change of Rowset of CQScanTableScanNew (Table Scan (Node 1))", text);
    }

    [Theory]
    [InlineData("value", "#C3", null, "Stepping by value needs the node and the row")]
    [InlineData("value", "#C3", "Keys", "Keys of CQScanTableScanNew (Table Scan (Node 1)) does not step")]
    [InlineData("breakpoint", null, null, "No breakpoints are set in the Execution Trace")]
    [InlineData("page", null, null, "'page' is not a step")]
    public async Task Step_Reports_A_Step_It_Cannot_Take(string by, string? node, string? row, string expected)
    {
        var commands = new RecordingTree();

        var exception = await Assert.ThrowsAsync<McpException>(() => Create(commands, ExecutionTree()).Step(by, node: node, row: row));

        Assert.Contains(expected, exception.Message);
        Assert.Null(commands.Stepped);
    }

    private static McpQueryTree ExecutionTree() => new()
    {
        Mode = McpQueryTreeMode.Execution,
        Title = "Execution Trace",
        Nodes =
        [
            new McpQueryTreeNode(Statement, "CXStmtSelect", string.Empty)
            {
                CanExpandAll = true,
                Rows = [new McpQueryTreeRow("Query Scan", string.Empty) { CanCollapse = true }]
            },
            new McpQueryTreeNode(Hash, "CQScanHash", string.Empty)
            {
                Operator = "Hash Match (Node 0)",
                Container = Hash,
                IsSummary = true,
                HasDetail = true,
                CanCollapse = true,
                CanCollapseContainer = true
            },
            new McpQueryTreeNode(Scan, "CQScanTableScanNew", string.Empty)
            {
                Operator = "Table Scan (Node 1)",
                Container = Hash,
                HasFields = true,
                Rows =
                [
                    new McpQueryTreeRow("Rowset", "dbo.Orders") { CanStep = true },
                    new McpQueryTreeRow("Keys", string.Empty) { CanCollapseList = true, IsListCollapsed = true }
                ]
            }
        ],
        Branches = [new McpQueryTreeEdge(Statement, 0, Hash, null), new McpQueryTreeEdge(Hash, -1, Scan, null)]
    };

    private static List<McpQueryTreeFieldChoice> Menu() =>
    [
        new("Rowset", true, true),
        new("Keys", false, false),
        new("Calls", false, false)
        {
            Choices =
            [
                new McpQueryTreeFieldChoice("GetRow", false, false)
                {
                    Choices =
                    [
                        new McpQueryTreeFieldChoice("Arguments", false, false)
                        {
                            Choices = [new McpQueryTreeFieldChoice("pRow", false, false)]
                        },
                        new McpQueryTreeFieldChoice("Return", false, false)
                    ]
                }
            ]
        }
    ];

    private static QueryTreeCommandTools Create(RecordingTree commands, McpQueryTree tree) => Create(commands, [tree]);

    private static QueryTreeCommandTools Create(RecordingTree commands, List<McpQueryTree> trees)
    {
        var document = new TestDocument { Run = TestRuns.Create(), TreeCommands = commands, Trees = trees };

        return new QueryTreeCommandTools(new McpDocumentResolver(new TestDocumentSource(document)));
    }

    private sealed class FieldChangeComparer : IEqualityComparer<(long Node, int Row, List<string> Path, bool IsVisible)>
    {
        public bool Equals((long Node, int Row, List<string> Path, bool IsVisible) x,
                           (long Node, int Row, List<string> Path, bool IsVisible) y)
            => x.Node == y.Node && x.Row == y.Row && x.Path.SequenceEqual(y.Path) && x.IsVisible == y.IsVisible;

        public int GetHashCode((long Node, int Row, List<string> Path, bool IsVisible) change)
            => HashCode.Combine(change.Node, change.Row);
    }
}
