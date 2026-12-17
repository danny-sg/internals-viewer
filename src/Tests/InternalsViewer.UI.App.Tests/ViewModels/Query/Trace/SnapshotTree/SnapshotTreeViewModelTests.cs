using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

public class SnapshotTreeViewModelTests
{
    [Fact]
    public void A_Link_Ends_On_The_Row_Of_The_Field_It_Reads()
    {
        var instruction = Node(4, 0, TraceTreeNodeType.EmbeddedObject, "GetData") with { Sources = [3] };

        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, 0, TraceTreeNodeType.LinkedObject, "Prefetch Buffer"),
            Node(2, 1, TraceTreeNodeType.EmbeddedObject, "Column 1", "Slots", 0),
            Node(3, 1, TraceTreeNodeType.EmbeddedObject, "Column 2", "Slots", 1)
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth });

        Dictionary<long, long> owners = new() { [2] = 1, [3] = 1 };

        Assert.Equal((plan.EmbeddedRows[3], 3L), SnapshotTreeViewModel.GetTargetRow(instruction, 1, owners, plan));
    }

    [Fact]
    public void A_Link_Ends_On_The_Row_It_Points_At_Before_That_Row_Holds_A_Value()
    {
        var instruction = Node(4, 0, TraceTreeNodeType.EmbeddedObject, "GetData") with
        {
            LinkMembers = new Dictionary<long, List<long>> { [1] = [3] }
        };

        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, 0, TraceTreeNodeType.LinkedObject, "Prefetch Buffer"),
            Node(2, 1, TraceTreeNodeType.EmbeddedObject, "Column 1", "Slots", 0),
            Node(3, 1, TraceTreeNodeType.EmbeddedObject, "Column 2", "Slots", 1)
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth });

        Dictionary<long, long> owners = new() { [2] = 1, [3] = 1 };

        Assert.Equal((plan.EmbeddedRows[3], 3L), SnapshotTreeViewModel.GetTargetRow(instruction, 1, owners, plan));
    }

    [Fact]
    public void A_Link_To_A_Collapsed_Node_Ends_On_The_Row_It_Is_Collapsed_Under()
    {
        static (long Box, int Row) GetShown(long node, int row) => node == 5 ? (1, 3) : (node, row);

        Assert.Equal(new GraphLink(2, 0, 1, TargetRow: 3),
                     SnapshotTreeViewModel.GetShownLink(new GraphLink(2, 0, 5, TargetRow: 0), GetShown));
    }

    [Fact]
    public void A_Link_Collapsed_Into_One_Node_Is_Not_Drawn()
        => Assert.Null(SnapshotTreeViewModel.GetShownLink(new GraphLink(5, 0, 6), (_, _) => (1, 3)));

    [Fact]
    public void A_Link_Between_Two_Rows_Of_One_Node_Is_Drawn()
        => Assert.Equal(new GraphLink(1, 2, 1, TargetRow: 5),
                        SnapshotTreeViewModel.GetShownLink(new GraphLink(1, 2, 1, TargetRow: 5), (n, r) => (n, r)));

    [Fact]
    public void A_Link_To_An_Embedded_Object_Ends_On_Its_Row_In_The_Node_That_Holds_It()
    {
        var session = Node(1, 0, TraceTreeNodeType.LinkedObject, "HeapDataSetSession") with
        {
            Links = [2],
            LinkFields = new Dictionary<long, string> { [2] = "Active Row Scanner" }
        };

        TraceTreeSnapshotNode[] nodes = [session, Node(2, 1, TraceTreeNodeType.EmbeddedObject, "HeapRowScanner", "Row Scanner")];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth });

        Dictionary<long, long> owners = new() { [1] = 0, [2] = 1 };

        var link = SnapshotTreeViewModel.GetLink(session, 2, owners, plan);

        Assert.Equal((1L, 1L, plan.EmbeddedRows[2], 2L), (link.Source, link.Target, link.TargetRow, link.To));
    }

    [Fact]
    public void A_Fill_From_An_Embedded_Object_Leaves_From_Its_Row_In_The_Node_That_Holds_It()
    {
        var row = Node(2, 1, TraceTreeNodeType.EmbeddedObject, "BTreeRow", "Row") with { Fills = [3] };

        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, 0, TraceTreeNodeType.LinkedObject, "IndexRowScanner"),
            row,
            Node(3, 0, TraceTreeNodeType.LinkedObject, "Prefetch Buffer")
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth });

        Dictionary<long, long> owners = new() { [1] = 0, [2] = 1, [3] = 0 };

        var link = SnapshotTreeViewModel.GetFillLink(row, 3, owners, plan);

        Assert.Equal((1L, plan.EmbeddedRows[2], 3L, 2L), (link.Source, link.Row, link.Target, link.From));
    }

    [Fact]
    public void A_Link_From_A_Property_That_Points_Into_A_Field_Runs_From_The_Property_Row_To_The_Row_Of_The_Field()
    {
        var concat = Node(1, 0, TraceTreeNodeType.LinkedObject, "CQScanConcatNew") with
        {
            Properties = [new TraceTreeProperty("Opened", "True"), new TraceTreeProperty("Current Input", "1")]
        };

        var selector = Node(3, 2, TraceTreeNodeType.EmbeddedObject, "CValSwitch", "Operand Values", 0) with
        {
            IsNested = true,
            Properties = [new TraceTreeProperty("Selector", "1")],
            Links = [1],
            LinkFields = new Dictionary<long, string> { [1] = "Selector" },
            LinkTargetFields = new Dictionary<long, string> { [1] = "Current Input" }
        };

        TraceTreeSnapshotNode[] nodes = [concat, Node(2, 0, TraceTreeNodeType.LinkedObject, "CEsExec"), selector];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth
                                             });

        Dictionary<long, long> owners = new() { [1] = 0, [2] = 0, [3] = 2 };

        var link = SnapshotTreeViewModel.GetLink(selector, 1, owners, plan);

        Assert.Equal(("CValSwitch,Selector", 2L, 1, 1L, 1),
                     (string.Join(",", plan.Rows[2].Select(r => r.Name)), link.Source, link.Row, link.Target, link.TargetRow));
    }

    [Fact]
    public void A_Row_Tab_Is_Held_On_The_Row_Its_Roots_Hang_From_And_A_Container_Tab_Is_Not()
    {
        var row = new SnapshotTreeTab([20, 21], false, "Row Scanner");

        var container = new SnapshotTreeTab([30], true, "Hash Match");

        Dictionary<long, int> anchors = new() { [20] = 2, [21] = 2, [30] = 4 };

        Dictionary<long, long> owners = new() { [20] = 1, [21] = 1, [30] = 1 };

        var rows = SnapshotTreeViewModel.GetTabRows([row, container], anchors, owners);

        Assert.Equal(((1L, 2), true), (rows.Keys.Single(), ReferenceEquals(rows[(1, 2)], row)));
    }

    [Fact]
    public void A_Label_Names_The_Object_It_Starts_And_A_List_Label_Does_Not()
    {
        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, TraceTreeNodeType.LinkedObject, "HeapRowObject"),
            Node(2, 1, TraceTreeNodeType.EmbeddedObject, "RowLocator", "Primary") with
            {
                IsNested = true,
                Properties = [new TraceTreeProperty("Record", "(1:18976:43)")]
            },
            Node(3, 1, TraceTreeNodeType.EmbeddedObject, "Column 1", "Slots", 0)
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth
                                             });

        Dictionary<long, long> owners = new() { [1] = -1, [2] = 1, [3] = 1 };

        var rows = SnapshotTreeViewModel.GetObjectRows(plan, owners, [.. nodes])
                                        .Select(r => (r.Row, IsLabel: SnapshotTreeViewModel.IsObjectLabel(r.Row, r.Snapshot)))
                                        .Select(r => $"{r.Row.Name} {r.Row.Label} {r.IsLabel}");

        Assert.Equal("Record Primary True, Column 1 Slots False", string.Join(", ", rows));
    }

    [Fact]
    public void Calls_Turns_On_The_Current_Call_Of_Every_Class_That_Has_One_And_An_Object_Keeps_Its_Own_Choice()
    {
        Dictionary<string, bool> settings = new() { ["CQScanTopNew"] = true, ["CQScanSortNew"] = false };

        bool IsVisible(string path, bool isCallsVisible, bool isClassOn)
            => SnapshotTreeViewModel.IsObjectCurrentCallVisible(settings, path, isCallsVisible, isClassOn);

        Assert.Equal((true, false, true, false, false, false),
                     (IsVisible("CQScanTopNew", false, true),
                      IsVisible("CQScanSortNew", true, true),
                      IsVisible("CQScanProfileNew", true, true),
                      IsVisible("CQScanProfileNew", false, true),
                      IsVisible("CXStmtQuery", true, false),
                      IsVisible("CQScanSortNew", false, true)));
    }

    [Fact]
    public void Only_A_Tab_Of_One_Embedded_Object_Closes_That_Object()
    {
        List<TraceTreeSnapshotNode> nodes =
        [
            Node(1, -1, TraceTreeNodeType.LinkedObject, "HeapDataSetSession"),
            Node(2, 1, TraceTreeNodeType.EmbeddedObject, "HeapRowObject", "Heap Row"),
            Node(3, 1, TraceTreeNodeType.EmbeddedObject, "HeapRowScanner", "Row Scanner"),
            Node(4, 1, TraceTreeNodeType.LinkedObject, "LockOwner")
        ];

        List<SnapshotTreeTab> tabs =
        [
            new([2], false, "Heap Row"),
            new([3], true, "Row Scanner"),
            new([2, 3], false, "Session"),
            new([4], false, "LockOwner")
        ];

        var objectTabs = SnapshotTreeViewModel.GetObjectTabs(tabs, nodes);

        Assert.Equal((2L, true), (objectTabs.Keys.Single(), ReferenceEquals(objectTabs[2], tabs[0])));
    }

    [Fact]
    public void A_Panel_The_Run_Does_Not_Use_Starts_Collapsed_Until_It_Is_Toggled()
    {
        List<TraceTreeSnapshotNode> nodes =
        [
            Node(1, -1, TraceTreeNodeType.Statement, "CXStmtSelect"),
            Node(2, 1, TraceTreeNodeType.LinkedObject, "CEsExec", "Output Executor") with { PanelRoot = 2, IsContainerCollapsed = true },
            Node(3, 1, TraceTreeNodeType.LinkedObject, "CQueryScan", "Query Scan") with { Container = 3 }
        ];

        string GetCollapsed(HashSet<long> toggled)
            => string.Join(",", SnapshotTreeViewModel.GetCollapsedContainers(nodes, toggled, []).Order());

        Assert.Equal(("2", "", "2,3"), (GetCollapsed([]), GetCollapsed([2]), GetCollapsed([3])));
    }

    [Theory]
    [InlineData(false, false, false, false, GraphBoxPosition.Bottom)]
    [InlineData(false, false, true, false, GraphBoxPosition.Left)]
    [InlineData(true, true, false, true, GraphBoxPosition.Bottom)]
    [InlineData(true, true, true, false, GraphBoxPosition.Bottom)]
    public void A_Field_Set_To_The_Left_Puts_Its_Box_On_The_Left_And_Stops_An_Owned_Input_Hanging_Right(bool isOwned,
                                                                                                    bool isInput,
                                                                                                    bool isLeft,
                                                                                                    bool isHungRight,
                                                                                                    GraphBoxPosition position)
    {
        var node = Node(2, 1, TraceTreeNodeType.LinkedObject, "CQScanTopNew", "Child") with
        {
            IsOwned = isOwned,
            IsInput = isInput,
            IsLeft = isLeft
        };

        Assert.Equal((isHungRight, position), (SnapshotTreeViewModel.IsHungRight(node), SnapshotTreeViewModel.GetBoxPosition(node)));
    }

    [Fact]
    public void A_Split_Object_Joins_The_Container_Of_The_Box_Whose_Row_Leads_To_It()
    {
        List<TraceTreeSnapshotNode> nodes =
        [
            Node(1, -1, TraceTreeNodeType.LinkedObject, "CQScanProfileNew") with { Container = 1 },
            Node(2, 1, TraceTreeNodeType.LinkedObject, "CQScanSortNew", "Child") with { Container = 1, IsOwned = true },
            Node(3, 2, TraceTreeNodeType.LinkedObject, "RowsetSorted", "Rowset") with
            {
                Container = 3,
                NodePosition = TraceTreeNodePosition.Split
            },
            Node(4, 2, TraceTreeNodeType.LinkedObject, "RowsetSorted", "Rowset") with
            {
                Container = 4,
                NodePosition = TraceTreeNodePosition.Bottom
            },
            Node(5, 2, TraceTreeNodeType.LinkedObject, "RowsetSorted", "Rowset") with
            {
                Container = 5,
                NodePosition = TraceTreeNodePosition.Split,
                IsOwned = true
            },
            Node(6, 2, TraceTreeNodeType.LinkedObject, "RowsetSorted", "Rowset") with { NodePosition = TraceTreeNodePosition.Split }
        ];

        var owners = nodes.ToDictionary(n => n.Key, n => n.Parent);

        var anchors = new Dictionary<long, int> { [3] = 0, [4] = 0, [5] = 0, [6] = 0 };

        var splits = SnapshotTreeViewModel.GetSplitContainers(nodes, owners, anchors, []);

        var summarised = SnapshotTreeViewModel.GetSplitContainers(nodes, owners, anchors, [2]);

        Assert.Equal(("3:1", 0), (string.Join(",", splits.Select(s => $"{s.Key}:{s.Value}")), summarised.Count));
    }

    [Fact]
    public void Collapsing_An_Operator_Hides_The_Storage_Half_Joined_To_It()
    {
        List<TraceTreeSnapshotNode> nodes =
        [
            Node(1, -1, TraceTreeNodeType.LinkedObject, "CQScanProfileNew") with { Container = 1 },
            Node(2, 1, TraceTreeNodeType.LinkedObject, "CQScanSortNew", "Child") with { Container = 1, IsOwned = true },
            Node(3, 2, TraceTreeNodeType.LinkedObject, "RowsetSorted", "Rowset") with
            {
                Container = 3,
                NodePosition = TraceTreeNodePosition.Split
            },
            Node(4, 3, TraceTreeNodeType.LinkedObject, "SORTDES", "Sort Descriptor") with { Container = 3, IsOwned = true }
        ];

        var owners = nodes.ToDictionary(n => n.Key, n => n.Parent);

        var splits = SnapshotTreeViewModel.GetSplitContainers(nodes, owners, new Dictionary<long, int> { [3] = 0 }, []);

        string GetHidden(HashSet<long> collapsed)
        {
            var containerNodes = SnapshotTreeViewModel.GetContainerNodes(nodes, owners, splits, collapsed);

            return string.Join(",", QueryTreeCollapse.GetContainerCollapse(containerNodes, collapsed).Inside.Order());
        }

        Assert.Equal(("2,3,4", "4"), (GetHidden([1]), GetHidden([3])));
    }

    [Fact]
    public void A_Box_Is_A_Summary_When_Its_Class_Starts_As_One_Unless_The_User_Toggled_It()
    {
        List<TraceTreeSnapshotNode> nodes =
        [
            Node(1, 0, TraceTreeNodeType.LinkedObject, "Query Scan") with { LayoutClass = "CQueryScan" },
            Node(2, 0, TraceTreeNodeType.LinkedObject, "Query Scan") with { LayoutClass = "CQueryScan" },
            Node(3, 0, TraceTreeNodeType.LinkedObject, "Rowset") with { LayoutClass = "RowsetNewSS" },
            Node(4, 0, TraceTreeNodeType.LinkedObject, "Rowset") with { LayoutClass = "RowsetNewSS" }
        ];

        var summaries = SnapshotTreeViewModel.GetSummaries(nodes, c => c == "CQueryScan", [2, 3]);

        Assert.Equal([1L, 3L], summaries.Order());
    }

    [Fact]
    public void A_Summary_Keeps_Only_The_Current_Call_Of_Its_Own_Object()
    {
        List<QueryTreeRow> rows =
        [
            new() { Name = string.Empty, Node = 1, CurrentCall = new QueryTreeCurrentCall("GetRow", null) },
            new() { Name = "Plan", Node = 1 },
            new() { Name = string.Empty, Node = 2, Depth = 1, CurrentCall = new QueryTreeCurrentCall("Open", null) },
            new() { Name = "Rowset", Node = 2, Depth = 1 }
        ];

        Assert.Equal([rows[0]], SnapshotTreeViewModel.GetSummaryRows(1, rows));
    }

    private static TraceTreeSnapshotNode Node(long key,
                                              long parent,
                                              TraceTreeNodeType type,
                                              string title,
                                              string? field = null,
                                              int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };
}
