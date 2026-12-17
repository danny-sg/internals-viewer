using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using SkiaSharp;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeNodeSizer;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;
using static InternalsViewer.UI.Graph.Layout.GraphLayout;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeLayoutTests
{
    [Fact]
    public void Children_Sit_Side_By_Side_Under_A_Parent_Centred_Over_Them()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0)]);

        var (parent, first, second) = (scene.Nodes[0], scene.Nodes[1], scene.Nodes[2]);

        Assert.Equal((first.Y, true, (first.X + second.X + second.Width) / 2),
                     (second.Y, second.X > first.X + first.Width, parent.X + parent.Width / 2));
    }

    [Fact]
    public void Placing_New_Values_Keeps_The_Laid_Out_Positions()
    {
        static QueryTreeNode Valued(int node, params string[] values) => new()
        {
            Id = node,
            Name = $"Node {node}",
            Detail = string.Empty,
            Rows = [.. values.Select(v => new QueryTreeRow { Name = "Value", Detail = v })]
        };

        var laidOut = Build([Item(0, -1), new QueryTreeLayoutItem(Valued(1, "1"), 0), Item(2, 0)]);

        var placed = Place(laidOut, [Node(0), Valued(1, "2"), Node(2)]);

        var (before, after) = (laidOut.Nodes[1], placed.Nodes[1]);

        Assert.Equal(("2", before.X, before.Y, before.Width, laidOut.Lines),
                     (after.Rows[0].Detail, after.X, after.Y, after.Width, placed.Lines));
    }

    [Fact]
    public void Only_A_Node_With_A_Value_Has_A_Value_Row()
    {
        var valued = new QueryTreeNode { Id = 1, Name = "Node 1", Detail = "Value" };

        var scene = Build([Item(0, -1), new QueryTreeLayoutItem(valued, 0)]);

        Assert.Equal((HeaderHeight, NodeHeight), (scene.Nodes[0].Height, scene.Nodes[1].Height));
    }

    [Fact]
    public void The_Activity_Bar_Sits_Above_The_Title_And_Makes_The_Node_Taller()
    {
        static QueryTreeNode Valued(QueryTreeActivity? activity) => new()
        {
            Id = 0,
            Name = "Node 0",
            Detail = string.Empty,
            Activity = activity,
            Rows = [new QueryTreeRow { Name = "Value", Detail = "1" }]
        };

        var plain = Build([new QueryTreeLayoutItem(Valued(null), -1)]).Nodes[0];

        var barred = Build([new QueryTreeLayoutItem(Valued(QueryTreeActivity.Empty), -1)]).Nodes[0];

        Assert.Equal((plain.Height + QueryTreeNode.ActivityHeight,
                      plain.RowsTop + QueryTreeNode.ActivityHeight,
                      GetTitleMiddle(plain) + QueryTreeNode.ActivityHeight),
                     (barred.Height, barred.RowsTop, GetTitleMiddle(barred)));
    }

    [Fact]
    public void Offsets_Widen_A_Node_By_Their_Column()
    {
        static QueryTreeNode Fielded(int? offset) => new()
        {
            Id = 0,
            Name = "Node 0",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Node Id Xy", Detail = "0", Offset = offset }]
        };

        var plain = Build([new QueryTreeLayoutItem(Fielded(null), -1)]).Nodes[0];

        var offset = Build([new QueryTreeLayoutItem(Fielded(0x1A8), -1)]).Nodes[0];

        Assert.True(offset.Width > plain.Width);
    }

    [Fact]
    public void A_Node_With_Embedded_Rows_Is_Tall_Enough_For_Them_And_Wider_For_Long_Values()
    {
        var node = new QueryTreeNode
        {
            Id = 1,
            Name = "CValRefOptTable",
            Detail = "Id",
            Rows =
            [
                new QueryTreeRow { Name = "CQNameImp", Detail = "Id" },
                new QueryTreeRow { Name = "CTableMetadata", Detail = "ClusteredTable" },
                new QueryTreeRow { Name = "CIndex", Detail = "pk_ClusteredTable_With_A_Long_Name", Depth = 1 }
            ]
        };

        var scene = Build([new QueryTreeLayoutItem(node, -1)]);

        Assert.Equal((HeaderHeight + 3 * QueryTreeNode.RowHeight, true),
                     (scene.Nodes[0].Height, scene.Nodes[0].Width > NodeWidth));
    }

    [Fact]
    public void A_Child_Of_A_Nested_Row_Sits_To_The_Right_And_Connects_From_That_Row()
    {
        var parent = new QueryTreeNode
        {
            Id = 0,
            Name = "CBndOutputs",
            Detail = string.Empty,
            Rows =
            [
                new QueryTreeRow { Name = "CValRefPrefetch", Detail = "Id" },
                new QueryTreeRow { Name = "CValRefCalculated", Detail = "Expr1002" }
            ]
        };

        var scene = Build([new QueryTreeLayoutItem(parent, -1), new QueryTreeLayoutItem(Node(1), 0, 1)]);

        var middle = parent.Y + HeaderHeight + 1.5 * QueryTreeNode.RowHeight;

        Assert.Equal((true, true, false),
                     (scene.Lines.Any(l => l.X1 == parent.X + parent.Width && l.Y1 == middle),
                      scene.Nodes[1].X > parent.X + parent.Width,
                      scene.Lines.Any(l => l.Y1 == parent.Y + parent.Height)));
    }

    [Fact]
    public void Connections_Into_One_Node_From_Different_Rows_Never_Run_Along_Each_Other()
    {
        var expression = new QueryTreeNode
        {
            Id = 3,
            Name = "CEsCompFull",
            Detail = string.Empty,
            Rows = [.. Enumerable.Range(0, 5).Select(i => new QueryTreeRow { Name = $"{i}", Detail = "GetData" })]
        };

        var operand = new QueryTreeNode
        {
            Id = 5,
            Name = "CValComp",
            Detail = "Operand 1",
            Rows = [new QueryTreeRow { Name = "CValRefPrefetch", Detail = "TextField" }]
        };

        List<QueryTreeLayoutItem> items =
        [
        Item(0, -1), Item(1, 0), Item(2, 1),
        new(expression, -1),
        new(Node(4), 3, 0),
        new(operand, 3, 3),
        new(Node(6), 3, 4),
        new(Node(7), 3),
        new(Node(8), 3)
        ];

        List<GraphLink> links = [new(5, 0, 2), new(3, 1, 2), new(2, -1, 1)];

        var scene = Build(items, links: links);

        var overlaps = scene.Lines.SelectMany((l, i) => scene.Lines.Skip(i + 1).Where(o => RunAlong(l, o)).Select(o => (l, o))).ToList();


        Assert.Empty(overlaps);
    }

    [Fact]
    public void Each_Child_And_Link_Has_A_Connection_From_Its_Node_To_The_Node_It_Reaches()
    {
        var parent = new QueryTreeNode
        {
            Id = 0,
            Name = "CBndOutputs",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "CValRefPrefetch", Detail = "Id" }]
        };

        List<QueryTreeLayoutItem> items = [new(parent, -1), new(Node(1), 0, 0), Item(2, -1), Item(3, 2)];

        List<GraphLink> links = [new(0, 0, 3)];

        var scene = Build(items, links: links);

        var below = scene.Connections.Single(c => c.Source == 2);

        var (owner, leaf) = (scene.Nodes[2], scene.Nodes[3]);

        Assert.Equal(("0:0>1; 0:0>3; 2:-1>3", owner.Y + owner.Height, leaf.Y),
                     (string.Join("; ", scene.Connections.Select(c => $"{c.Source}:{c.Row}>{c.Target}").Order()),
                      below.Lines[0].Y1,
                      below.Lines[^1].Y2));
    }

    [Fact]
    public void A_Link_Goes_Around_The_Nodes_In_Its_Way()
    {
        List<QueryTreeLayoutItem> items = [Item(0, -1), Item(1, -1), Item(2, -1), Item(3, 1)];

        List<GraphLink> links = [new(0, -1, 2), new(3, -1, 0)];

        var scene = Build(items, links: links);

        var routed = scene.Connections.Where(c => c.Source != 1).SelectMany(c => c.Lines).ToList();

        var through = routed.Where(l => scene.Nodes.Any(b => IsThrough(l, b))).ToList();

        var overlaps = scene.Lines.SelectMany((l, i) => scene.Lines.Skip(i + 1).Where(o => RunAlong(l, o))).ToList();

        Assert.Equal((2, 0, 0), (scene.Connections.Count(c => c.Source != 1), through.Count, overlaps.Count));
    }

    [Fact]
    public void Crowded_Gaps_Grow_So_Links_Keep_Clear_Of_Nodes_And_Each_Other()
    {
        List<QueryTreeLayoutItem> GetItems() => [.. Enumerable.Range(0, 60).Select(i => Item(i, i % 6 == 0 ? -1 : i - 1 - i % 3))];

        var (plain, items) = (GetItems(), GetItems());

        List<GraphLink> links =
        [.. Enumerable.Range(0, 20).Select(i => new GraphLink(i * 37 % 60, -1, (i * 53 + 11) % 60))];

        Build(plain);

        var scene = Build(items, links: links);

        var isSpaced = plain.Zip(items).Any(p => p.First.Node.X != p.Second.Node.X || p.First.Node.Y != p.Second.Node.Y);

        var through = scene.Connections.SelectMany(c => c.Lines).Count(l => scene.Nodes.Any(b => IsThrough(l, b)));

        var overlaps = scene.Lines.SelectMany((l, i) => scene.Lines.Skip(i + 1).Where(o => RunAlong(l, o))).Count();

        Assert.Equal((true, 0, 0), (isSpaced, through, overlaps));
    }

    [Fact]
    public void Links_Through_The_Gap_Beside_A_Raised_Panel_Get_A_Lane_Each()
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
            Rows = [Row("Context"), Row("Query"), Row("Execution"), Row("Root Iterator")]
        };

        var profile = new QueryTreeNode { Id = 2, Name = "CQScanProfileNew", Detail = string.Empty, Container = 2, Rows = [Row("Inputs")] };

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
            Rows =
            [
                Row("Instructions"),
                Row("GetDataFromXvar8 With A Long Name", 1),
                Row("GetDataFromXvar", 1),
                Row("GetDataFromXvar", 1),
                Row("SetMultData", 1),
                Row("End", 1)
            ]
        };

        var scene = Build([new(statement, -1),
                           new(scan, 0, 1, IsOwned: true),
                           new(profile, 1, 3),
                           new(top, 2, 0, IsOwned: true, IsRight: true),
                           new(buffer, 3, 3, IsOwned: true),
                           new(output, 0, 2, IsOwned: true),
                           new(program, 5, -1, IsOwned: true)],
                          links: [new(6, 1, 4, TargetRow: 1), new(6, 2, 4, TargetRow: 2), new(6, 3, 4, TargetRow: 3)],
                          direction: GraphDirection.LeftRight,
                          lineage: Flowing(4, 6));

        var routes = scene.Connections.Where(c => c.Source == 6 && c.Target == 4).ToList();

        var lanes = routes.Select(c => c.Lines[1].X1).Order().ToList();

        Assert.Equal(("3 3 3", true),
                     (string.Join(" ", routes.Select(c => c.Lines.Count)),
                      lanes.Zip(lanes.Skip(1)).All(p => p.Second - p.First >= LinkGap - 0.5)));
    }

    [Fact]
    public void Links_Leaving_The_Right_Of_A_Row_Enter_The_Right_Of_A_Box_In_The_Same_Container()
    {
        static QueryTreeRow Row(string name, bool isRight = false, int depth = 0) => new() { Name = name, IsRight = isRight, Depth = depth };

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
            Rows = [Row("Execution Context"), Row("Query"), Row("Query Execution Context"), Row("Root Iterator")]
        };

        var profile = new QueryTreeNode { Id = 2, Name = "CQScanProfileNew", Detail = string.Empty, Container = 2, Rows = [Row("Inputs")] };

        var top = new QueryTreeNode
        {
            Id = 3,
            Name = "CQScanTopSortNew",
            Detail = string.Empty,
            Container = 2,
            Rows =
            [
                Row("Top Count"),
                Row("Inputs"),
                Row("Rowset", true),
                Row("Push Row Executor", true),
                Row("First Row Executor", true),
                Row("Prefetch Buffer")
            ]
        };

        var buffer = new QueryTreeNode
        {
            Id = 4,
            Name = "Prefetch Buffer",
            Detail = string.Empty,
            Container = 2,
            Rows = [.. Enumerable.Range(1, 4).Select(i => Row($"Column {i} Of The Rows Sorted By The Top N Sort"))]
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
            Rows =
            [
                Row("Instructions"),
                Row("GetDataFromXvar8", depth: 1),
                Row("GetDataFromXvar", depth: 1),
                Row("GetDataFromXvar", depth: 1),
                Row("SetMultData", depth: 1),
                Row("End", depth: 1)
            ]
        };

        List<GraphLink> links =
        [
            .. Enumerable.Range(1, 3).Select(i => new GraphLink(6, i, 4, TargetRow: i)),
            .. Enumerable.Range(0, 4).Select(i => new GraphLink(3, 4, 4, TargetRow: i))
        ];

        var scene = Build([new(statement, -1),
                           new(scan, 0, 1, IsOwned: true),
                           new(profile, 1, 3),
                           new(top, 2, 0, IsOwned: true, IsRight: true),
                           new(buffer, 3, 5, IsOwned: true),
                           new(output, 0, 2, IsOwned: true),
                           new(program, 5, -1, IsOwned: true)],
                          links: links,
                          direction: GraphDirection.LeftRight,
                          lineage: Flowing(4, 6));

        var box = scene.Nodes.Single(n => n.Id == 4);

        var routes = scene.Connections.Where(c => c.Source == 3 && c.Row == 4).ToList();

        Assert.Equal((4, 1),
                     (routes.Count(c => Math.Abs(c.Lines[^1].X2 - (box.X + box.Width)) < 0.5),
                      routes.Select(c => c.Lines[^2].X1).Distinct().Count()));
    }

    [Fact]
    public void A_Lane_Over_An_Owned_Box_Drops_Straight_Into_It()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanTopSortNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Top Count" }, new QueryTreeRow { Name = "Rowset", IsRight = true }]
        };

        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetTopN",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Record", Detail = "0x000001F3A0040000", MaximumDetailLength = 48 }]
        };

        var scene = Build([new(owner, -1), new(rowset, 0, 1, IsOwned: true, IsRight: true)], direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Target == 1).Lines;

        Assert.Equal((2, lines[^1].X1, rowset.Y), (lines.Count, lines[^1].X2, lines[^1].Y2));
    }

    [Fact]
    public void A_Lane_From_A_Right_Row_Passing_Rows_Below_Leaves_Room_For_A_Hop_Clear_Of_An_Arrowhead()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanSortNew",
            Detail = string.Empty,
            Rows =
            [
                new QueryTreeRow { Name = "Rowset", Detail = "RowsetSorted", IsRight = true },
                new QueryTreeRow { Name = "Push Row Executor", Detail = "Push Row Executor Of The Sort Iterator", IsRight = true }
            ]
        };

        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetSorted",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Record" }]
        };

        var scene = Build([new(owner, -1), new(rowset, 0, 0, IsOwned: true, IsRight: true)], direction: GraphDirection.LeftRight);

        var stub = scene.Connections.Single(c => c.Target == 1).Lines[0];

        Assert.True(stub.X2 - stub.X1 >= GraphRouter.ArrowLead);
    }

    [Fact]
    public void Links_From_Right_Rows_Into_An_Owned_Box_In_The_Same_Container_Join_The_Line_From_Its_Owner_Row()
    {
        static QueryTreeRow Row(string name, bool isRight = false) => new() { Name = name, IsRight = isRight };

        var profile = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 0,
            Operator = "Sort",
            Rows = [Row("Inputs")]
        };

        var sort = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanSortNew",
            Detail = string.Empty,
            Container = 0,
            Rows = [Row("Inputs"), Row("Rowset", true), Row("Push Row Executor", true), Row("First Row Executor", true)]
        };

        var rowset = new QueryTreeNode
        {
            Id = 2,
            Name = "RowsetSorted",
            Detail = string.Empty,
            Container = 0,
            Rows = [new QueryTreeRow { Name = "Record", Detail = "0x228C3C0212B (Sort Page Slot 9)" }]
        };

        var scene = Build([new(profile, -1), new(sort, 0, 0, IsOwned: true), new(rowset, 1, 1, IsOwned: true, IsRight: true)],
                          links: [new(1, 2, 2), new(1, 3, 2)],
                          direction: GraphDirection.LeftRight,
                          lineage: Flowing(2, 1));

        var ends = scene.Connections.Where(c => c.Target == 2).Select(c => (c.Lines[^1].X2, c.Lines[^1].Y2)).Distinct();

        Assert.Single(ends);
    }

    [Fact]
    public void Links_From_A_Row_Share_No_More_Than_A_Stalk_Of_Its_Line_To_Another_Node_And_Never_Turn_Back_Up()
    {
        static QueryTreeRow Row(string name, bool isRight = false) => new() { Name = name, IsRight = isRight };

        static QueryTreeNode Executor(long id)
            => new() { Id = id, Name = "CEsExec", Detail = string.Empty, Container = 1, Rows = [Row("Program")] };

        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            Operator = "Stream Aggregate",
            Rows = [Row("Inputs")]
        };

        var aggregate = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanStreamAggregateNew",
            Detail = string.Empty,
            Container = 1,
            Rows =
            [
                Row("Inputs"),
                Row("First Row Executor", true),
                Row("Aggregate Executor", true),
                Row("Count"),
                Row("Variable Table", true)
            ]
        };

        var variables = new QueryTreeNode
        {
            Id = 3,
            Name = "VariableRow",
            Detail = string.Empty,
            Container = 1,
            IsBottomRight = true,
            Rows = [new QueryTreeRow { Name = "Variable", Detail = "0 CXVariant Row Id: 100 Value: 0x0000000000000000 Type" }]
        };

        var scene = Build([new(profile, -1),
                           new(aggregate, 1, 0, IsOwned: true),
                           new(variables, 2, 4, IsOwned: true),
                           new(Executor(4), 2, 2, IsOwned: true),
                           new(Executor(5), 2, 1, IsOwned: true)],
                          links: [new(2, 1, 3), new(2, 2, 3), new(2, 2, 3, TargetRow: 0)],
                          direction: GraphDirection.LeftRight);

        var executors = scene.Connections.Where(c => c.Target is 4 or 5).SelectMany(c => c.Lines).ToList();

        var links = scene.Connections.Where(c => c.Target == 3 && c.Row is 1 or 2).ToList();

        var shared = links.Max(c => c.Lines.Sum(l => executors.Where(e => RunAlong(l, e)).Sum(e => GetOverlap(l, e))));

        var rising = links.Sum(c => c.Lines.Count(l => l.Y2 < l.Y1 - 0.5));

        Assert.Equal((true, 0), (shared <= GraphRouter.StalkLength, rising));
    }

    [Fact]
    public void A_Link_Goes_Round_A_Branch_Rather_Than_Cross_Its_Line()
    {
        List<QueryTreeLayoutItem> items = [Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 0), Item(4, 1), Item(5, 2), Item(6, 5)];

        List<GraphLink> links = [new(4, -1, 3)];

        var scene = Build(items, links: links);

        var link = scene.Connections.Single(c => c.Source == 4).Lines;

        var tree = scene.Connections.Where(c => c.Source != 4).SelectMany(c => c.Lines).ToList();

        Assert.Equal(0, link.Sum(l => tree.Count(t => IsCrossing(l, t))));
    }

    [Fact]
    public void Children_Of_One_Row_Share_One_Line_Out_Of_It()
    {
        var parent = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "0", Detail = "GetData" }]
        };

        var scene = Build([new(parent, -1), new(Node(1), 0, 0), new(Node(2), 0, 0)]);

        var right = parent.X + parent.Width;

        Assert.Equal(1, scene.Lines.Count(l => l.X1 == right || l.X2 == right));
    }

    [Fact]
    public void Left_Right_Puts_Children_In_A_Column_To_The_Right_Level_With_Their_Row()
    {
        var parent = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "0", Detail = "GetData" }, new QueryTreeRow { Name = "1", Detail = "End" }]
        };

        var scene = Build([new(parent, -1), Item(1, 0), new(Node(2), 0, 1)], direction: GraphDirection.LeftRight);

        var (first, second) = (scene.Nodes[1], scene.Nodes[2]);

        var rowMiddle = parent.Y + HeaderHeight + 1.5 * QueryTreeNode.RowHeight;

        Assert.Equal((true, first.X, parent.Y, true),
                     (first.X > parent.X + parent.Width, second.X, first.Y, second.Y + HeaderHeight / 2 >= rowMiddle));
    }

    [Fact]
    public void A_Box_Positioned_Right_Sits_Beside_Its_Owner_And_What_Hangs_Below_It_Inside_Their_Container()
    {
        static QueryTreeNode Member(int id, string name, params string[] rows) => new()
        {
            Id = id,
            Name = name,
            Detail = string.Empty,
            Container = 1,
            Rows = [.. rows.Select(r => new QueryTreeRow { Name = r })]
        };

        var session = Member(2, "IndexDataSetSession", "Row Scanner", "Shared HoBt");

        var scanner = Member(3, "IndexRowScanner With A Long Name That Reaches Past Its Owner", "Current Row");

        var hobt = Member(4, "VisibleHoBt", "First Page");

        var scene = Build([new(Member(1, "RowsetNewSS", "Session"), -1),
                           new(session, 1, 0, IsOwned: true),
                           new(scanner, 2, 0, IsOwned: true),
                           new(hobt, 2, 1, BoxPosition: GraphBoxPosition.Right)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single(c => c.Node == 1);

        var level = session.Y + GetRowMiddle(session, 1) - (hobt.Y + GetTitleMiddle(hobt));

        Assert.Equal((true, true, true),
                     (hobt.X > Math.Max(session.X + session.Width, scanner.X + scanner.Width),
                      Math.Abs(level) < 0.001,
                      hobt.X + hobt.Width <= container.X + container.Width));
    }

    [Fact]
    public void A_Box_Positioned_Left_Sits_Left_Of_Its_Owner_Level_With_Its_Row()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Row Scanner" }, new QueryTreeRow { Name = "Shared HoBt" }]
        };

        var hobt = Node(1);

        var scene = Build([new(owner, -1), new(hobt, 0, 1, BoxPosition: GraphBoxPosition.Left)],
                          direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single().Lines;

        var level = owner.Y + GetRowMiddle(owner, 1) - (hobt.Y + GetTitleMiddle(hobt));

        Assert.Equal((true, true, owner.X, hobt.X + hobt.Width),
                     (hobt.X + hobt.Width < owner.X, Math.Abs(level) < 0.001, lines[0].X1, lines[^1].X2));
    }

    [Fact]
    public void Separate_Roots_Are_Stacked_In_Left_Right()
    {
        var scene = Build([Item(0, -1), Item(1, -1)], direction: GraphDirection.LeftRight);

        Assert.Equal((Margin, true), (scene.Nodes[1].X, scene.Nodes[1].Y > scene.Nodes[0].Y + scene.Nodes[0].Height));
    }

    [Fact]
    public void An_Output_Box_Sits_At_The_Top_Left_On_A_Band_Above_The_Tree()
    {
        var scene = Build([Item(0, -1), Item(1, 0), OutputItem(2)], direction: GraphDirection.LeftRight);

        var output = scene.Nodes.Single(n => n.IsPinned);

        var tree = scene.Nodes.Where(n => !n.IsPinned).ToList();

        Assert.Equal((Margin, Margin, output.Y + output.Height + Margin, true),
                     (output.X, output.Y, scene.PinnedBandHeight, tree.TrueForAll(n => n.Y >= scene.PinnedBandHeight + Margin)));
    }

    [Theory]
    [InlineData(GraphDirection.LeftRight)]
    [InlineData(GraphDirection.TopDown)]
    public void A_Line_Into_The_Output_Band_Runs_To_The_Left_Edge_And_Then_Up(GraphDirection direction)
    {
        var scene = Build([Item(0, -1), Item(1, 0), OutputItem(2)], links: [new(1, -1, 2)], direction: direction);

        var output = scene.Nodes.Single(n => n.IsPinned);

        var lines = scene.Connections.Single(c => c.Target == 2).Lines;

        var (across, up) = (lines[^2], lines[^1]);

        Assert.Equal((OutputLane, OutputLane, output.Y + output.Height, true, OutputLane, true),
                     (up.X1, up.X2, up.Y2, up.Y1 > up.Y2, across.X2, across.X1 > across.X2));
    }

    [Fact]
    public void The_Tree_Moves_Right_To_Leave_The_Left_Edge_To_Lines_Into_The_Output_Band()
    {
        var scene = Build([Item(0, -1), Item(1, 0), OutputItem(2)], links: [new(1, -1, 2)], direction: GraphDirection.LeftRight);

        Assert.Equal((Margin + OutputGutter, Margin), (scene.Nodes[0].X, scene.Nodes.Single(n => n.IsPinned).X));
    }

    [Fact]
    public void A_Labelled_Line_Into_The_Output_Band_Takes_Its_Own_Route()
    {
        var scene = Build([Item(0, -1), Item(1, 0), OutputItem(2)],
                          links: [new(1, -1, 2, true, "Direct Select")],
                          direction: GraphDirection.LeftRight);

        var output = scene.Nodes.Single(n => n.IsPinned);

        var last = scene.Connections.Single(c => c.Target == 2).Lines[^1];

        Assert.Equal((Margin, false), (scene.Nodes[0].X, last.X1 == OutputLane && last.Y2 == output.Y + output.Height));
    }

    [Fact]
    public void A_Labelled_Line_Into_The_Output_Band_Has_No_Step_To_The_Right_When_The_Tree_Scrolls_Across()
    {
        var scene = Build([Item(0, -1), Item(1, 0), OutputItem(2)],
                          links: [new(1, -1, 2, true, "Direct Select")],
                          direction: GraphDirection.LeftRight);

        var band = new QueryTreePinnedBand(scene, 40, 0);

        var lines = band.Band.Connections.Single(c => c.Target == 2).Lines;

        Assert.Equal((true, false), (lines.Count > 0, lines.Any(l => l.X2 > l.X1)));
    }

    [Fact]
    public void Placing_New_Values_Keeps_The_Output_Band()
    {
        var laidOut = Build([Item(0, -1), OutputItem(1)], direction: GraphDirection.LeftRight);

        var placed = Place(laidOut, [Node(0), OutputItem(1).Node]);

        Assert.Equal((true, laidOut.PinnedBandHeight), (laidOut.PinnedBandHeight > 0, placed.PinnedBandHeight));
    }

    [Fact]
    public void A_Link_To_The_Node_Below_Leaves_From_The_Bottom_And_Enters_At_The_Top()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0)], links: [new(1, -1, 2)], direction: GraphDirection.LeftRight);

        var (upper, lower) = (scene.Nodes[1], scene.Nodes[2]);

        var link = scene.Connections.Single(c => c.Source == 1).Lines;

        Assert.Equal([(upper.Y + upper.Height, lower.Y)], link.Select(l => (l.Y1, l.Y2)));
    }

    [Fact]
    public void A_Link_To_A_Row_Ends_Beside_That_Row()
    {
        var target = new QueryTreeNode
        {
            Id = 1,
            Name = "Prefetch Buffer",
            Detail = string.Empty,
            Rows = [.. Enumerable.Range(0, 3).Select(i => new QueryTreeRow { Name = $"Column {i}", Detail = $"{i}" })]
        };

        var scene = Build([Item(0, -1), new(target, -1)], links: [new(0, -1, 1, TargetRow: 2)]);

        var end = scene.Connections.Single(c => c.Source == 0 && c.Target == 1).Lines[^1];

        var node = scene.Nodes.Single(n => n.Id == 1);

        Assert.Equal(node.Y + QueryTreeNode.HeaderHeight + 2.5 * QueryTreeNode.RowHeight, end.Y2);
    }

    [Fact]
    public void Links_From_One_Row_To_Different_Nodes_Leave_By_One_Line()
    {
        var source = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "0", Detail = "GetData" }]
        };

        List<GraphLink> links = [new(0, 0, 1), new(0, 0, 2)];

        var scene = Build([new(source, -1), Item(1, -1), Item(2, -1)], links: links);

        var paths = scene.Connections.Where(c => c.Source == 0).Select(c => c.Lines).ToList();

        var shared = paths[0].Sum(l => paths[1].Count(o => RunAlong(l, o)));

        Assert.Equal((1, true), (scene.Lines.Count(l => IsOnEdge(l.X1, l.Y1, source)), shared > 0));
    }

    [Fact]
    public void Links_Into_One_Node_Join_Before_They_Reach_It()
    {
        List<GraphLink> links = [new(1, -1, 0), new(2, -1, 0)];

        var scene = Build([Item(0, -1), Item(1, -1), Item(2, -1)], links: links);

        var target = scene.Nodes[0];

        Assert.Equal(1, scene.Lines.Count(l => IsOnEdge(l.X2, l.Y2, target) || IsOnEdge(l.X1, l.Y1, target)));
    }

    [Theory]
    [InlineData(GraphDirection.TopDown)]
    [InlineData(GraphDirection.LeftRight)]
    public void A_Link_Into_A_Child_From_Another_Row_Of_Its_Parent_Joins_The_Line_To_The_Child(GraphDirection direction)
    {
        var parent = new QueryTreeNode
        {
            Id = 0,
            Name = "CValSwitch",
            Detail = string.Empty,
            Rows = [.. Enumerable.Range(0, 3).Select(i => new QueryTreeRow { Name = $"{i}", Detail = "NULL" })]
        };

        List<QueryTreeLayoutItem> items = [new(parent, -1), new(Node(1), 0, 0), new(Node(2), 0, 1)];

        var scene = Build(items, links: [new(0, 2, 2)], direction: direction);

        var child = scene.Nodes.Single(n => n.Id == 2);

        Assert.Equal(1, scene.Lines.Count(l => IsOnEdge(l.X2, l.Y2, child) || IsOnEdge(l.X1, l.Y1, child)));
    }

    [Fact]
    public void Each_Link_Keeps_Its_Whole_Path_From_Its_Node_To_The_Node_It_Reaches()
    {
        var source = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "0", Detail = "GetData" }]
        };

        List<GraphLink> links = [new(0, 0, 1), new(0, 0, 2)];

        var scene = Build([new(source, -1), Item(1, -1), Item(2, -1)], links: links);

        var ends = scene.Connections.Select(c => (IsOnEdge(c.Lines[0].X1, c.Lines[0].Y1, source),
                                                  IsOnEdge(c.Lines[^1].X2, c.Lines[^1].Y2, scene.Nodes[(int)c.Target])));

        Assert.Equal([(true, true), (true, true)], ends);
    }

    [Fact]
    public void Children_With_Children_Sit_Side_By_Side()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 1), Item(4, 2)]);

        var (first, second) = (scene.Nodes[1], scene.Nodes[2]);

        Assert.Equal((first.Y, true), (second.Y, second.X >= first.X + NodeWidth + ColumnGap));
    }

    [Fact]
    public void Children_Keep_Their_Order_Left_To_Right_On_One_Row()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 0), Item(4, 1)]);

        var (first, second, third) = (scene.Nodes[1], scene.Nodes[2], scene.Nodes[3]);

        Assert.Equal((true, true, first.Y, first.Y), (first.X < second.X, second.X < third.X, second.Y, third.Y));
    }

    [Fact]
    public void A_Parent_With_One_Child_Sits_Directly_Above_It()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 1), Item(4, 2)]);

        Assert.Equal((scene.Nodes[3].X, scene.Nodes[4].X), (scene.Nodes[1].X, scene.Nodes[2].X));
    }

    [Fact]
    public void Stages_Without_Children_Stay_In_The_Row()
    {
        var scene = Build([Item(0, -1), StageItem(1, 0), StageItem(2, 0)]);

        Assert.Equal((scene.Nodes[1].Y, scene.Nodes[1].X + NodeWidth + ColumnGap), (scene.Nodes[2].Y, scene.Nodes[2].X));
    }

    [Fact]
    public void The_Scene_Carries_The_Stage_In_Focus()
        => Assert.Equal(1, Build([Item(0, -1), StageItem(1, 0)], 1).Focus);

    [Fact]
    public void Separate_Roots_Are_Placed_Side_By_Side()
    {
        var scene = Build([Item(0, -1), Item(1, -1)]);

        Assert.Equal((Margin, Margin + NodeWidth + ColumnGap), (scene.Nodes[0].X, scene.Nodes[1].X));
    }

    [Fact]
    public void Nothing_To_Draw_Gives_An_Empty_Scene()
        => Assert.Same(QueryTreeScene.Empty, Build([]));

    private static bool IsCrossing(GraphLine first, GraphLine second)
    {
        var isHorizontal = Math.Abs(first.Y1 - first.Y2) < 0.5;

        if (isHorizontal == Math.Abs(second.Y1 - second.Y2) < 0.5)
        {
            return false;
        }

        var (across, along) = isHorizontal ? (first, second) : (second, first);

        return along.X1 > Math.Min(across.X1, across.X2) + 0.5
               && along.X1 < Math.Max(across.X1, across.X2) - 0.5
               && across.Y1 > Math.Min(along.Y1, along.Y2) + 0.5
               && across.Y1 < Math.Max(along.Y1, along.Y2) - 0.5;
    }

    private static bool IsThrough(GraphLine line, QueryTreeNode node)
    {
        var (right, bottom) = (node.X + node.Width, node.Y + node.Height);

        return Math.Abs(line.Y1 - line.Y2) < 0.5
            ? line.Y1 > node.Y && line.Y1 < bottom && Shares(line.X1, line.X2, node.X, right)
            : line.X1 > node.X && line.X1 < right && Shares(line.Y1, line.Y2, node.Y, bottom);
    }

    private static bool RunAlong(GraphLine first, GraphLine second)
    {
        var isHorizontal = Math.Abs(first.Y1 - first.Y2) < 0.5;

        if (isHorizontal != Math.Abs(second.Y1 - second.Y2) < 0.5)
        {
            return false;
        }

        return isHorizontal
            ? Math.Abs(first.Y1 - second.Y1) < 1 && Shares(first.X1, first.X2, second.X1, second.X2)
            : Math.Abs(first.X1 - second.X1) < 1 && Shares(first.Y1, first.Y2, second.Y1, second.Y2);
    }

    private static double GetOverlap(GraphLine first, GraphLine second)
    {
        var isHorizontal = Math.Abs(first.Y1 - first.Y2) < 0.5;

        var (start, end) = isHorizontal ? GetSpan(first.X1, first.X2) : GetSpan(first.Y1, first.Y2);

        var (otherStart, otherEnd) = isHorizontal ? GetSpan(second.X1, second.X2) : GetSpan(second.Y1, second.Y2);

        return Math.Max(0, Math.Min(end, otherEnd) - Math.Max(start, otherStart));
    }

    private static (double Low, double High) GetSpan(double first, double second) => (Math.Min(first, second), Math.Max(first, second));

    private static bool IsOnEdge(double x, double y, QueryTreeNode node)
    {
        var (right, bottom) = (node.X + node.Width, node.Y + node.Height);

        var isAcross = y >= node.Y - 0.5 && y <= bottom + 0.5;

        var isAlong = x >= node.X - 0.5 && x <= right + 0.5;

        return (isAcross && (Math.Abs(x - node.X) < 0.5 || Math.Abs(x - right) < 0.5))
               || (isAlong && (Math.Abs(y - node.Y) < 0.5 || Math.Abs(y - bottom) < 0.5));
    }

    private static bool Shares(double a1, double a2, double b1, double b2)
        => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)) > 1;

    private static bool Overlaps(double x, double y, double width, double height, QueryTreeContainer container)
        => x < container.X + container.Width && container.X < x + width && y < container.Y + container.Height && container.Y < y + height;

    private static (QueryTreeNode Profile, QueryTreeNode Scan, QueryTreeNode Rowset, QueryTreeNode Session) GetSplitRowset(
        params string[] rows)
    {
        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var scan = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [.. (rows.Length > 0 ? rows : ["Rowset", "Range Enumerator"]).Select(r => new QueryTreeRow { Name = r })]
        };

        var rowset = new QueryTreeNode
        {
            Id = 3,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Container = 3,
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode
        {
            Id = 4,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Container = 3,
            Rows = [new QueryTreeRow { Name = "Row Scanner" }, new QueryTreeRow { Name = "Key Range" }]
        };

        return (profile, scan, rowset, session);
    }

    private static (QueryTreeNode Profile, QueryTreeNode Scan, QueryTreeNode Rowset, QueryTreeNode Session) GetSplitOperator(
        bool isFolded = false)
    {
        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1, Operator = "Index Seek" };

        var scan = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Rowset" }, new QueryTreeRow { Name = "Range Enumerator" }]
        };

        var rowset = new QueryTreeNode
        {
            Id = 3,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Container = 3,
            Operator = "Heap Table",
            IsContainerCollapsed = isFolded,
            Rows = isFolded ? [] : [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode
        {
            Id = 4,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Container = 3,
            Rows = [new QueryTreeRow { Name = "Row Scanner" }]
        };

        return (profile, scan, rowset, session);
    }

    private static (QueryTreeNode Profile, QueryTreeNode Scan, QueryTreeNode Enumerator, QueryTreeNode Buffer) GetPrefetchContainer(
        string slotName)
    {
        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Inputs" }]
        };

        var scan = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [.. new[] { "Rowset", "Prefetch Buffer", "Range Enumerator" }.Select(r => new QueryTreeRow { Name = r })]
        };

        var enumerator = new QueryTreeNode
        {
            Id = 3,
            Name = "CRangeEnumeratorSingle",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Executor", Detail = "Range Enumerator Executor" }]
        };

        var buffer = new QueryTreeNode
        {
            Id = 4,
            Name = "Prefetch Buffer",
            Detail = string.Empty,
            Container = 1,
            IsBottomRight = true,
            Rows = [new QueryTreeRow { Name = slotName, Detail = "0" }]
        };

        return (profile, scan, enumerator, buffer);
    }

    [Fact]
    public void An_Owned_Object_Sits_Below_Its_Owner_And_A_Reference_Beside_It()
    {
        var owner = Node(0);

        var scene = Build([new(owner, -1), new(Node(1), 0, IsOwned: true), Item(2, 0)],
                          direction: GraphDirection.LeftRight);

        var (parent, owned, reference) = (scene.Nodes[0], scene.Nodes[1], scene.Nodes[2]);

        Assert.Equal((true, true, true, true),
                     (owned.Y > parent.Y + parent.Height,
                      owned.X > parent.X && owned.X < parent.X + parent.Width,
                      reference.X > parent.X + parent.Width,
                      reference.Y < owned.Y));
    }

    [Fact]
    public void A_Wrapper_Hangs_Its_Own_Links_Beside_It_When_What_It_Wraps_Leaves_Room()
    {
        var wrapper = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Plan Object", Detail = "CXteTableScan" }]
        };

        var wrapped = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanTableScanNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "A" }, new QueryTreeRow { Name = "B" }, new QueryTreeRow { Name = "Rowset" }]
        };

        var far = new QueryTreeNode { Id = 3, Name = "RowsetNewSS With A Long Name To Push It Right", Detail = string.Empty };

        var scene = Build([new(wrapper, -1),
                           new(wrapped, 0, IsOwned: true),
                           new(far, 1, 2),
                           new(Node(4), 3),
                           new(Node(2), 0, 0)],
                          direction: GraphDirection.LeftRight);

        var (plan, farthest) = (scene.Nodes.Single(n => n.Id == 2), scene.Nodes.Single(n => n.Id == 4));

        Assert.Equal((true, true), (plan.X < farthest.X, plan.X >= wrapper.X + wrapper.Width));
    }

    [Fact]
    public void A_Container_Keeps_The_Inputs_Of_What_It_Wraps_Out_Of_Its_Space_When_Its_Plan_Object_Is_Shown()
    {
        static QueryTreeNode Profile(int id) => new()
        {
            Id = id,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = id,
            Rows = [new QueryTreeRow { Name = "Plan Object", Detail = "CXte" }]
        };

        static QueryTreeNode Iterator(int id, int container, params string[] rows) => new()
        {
            Id = id,
            Name = "CQScanNew",
            Detail = string.Empty,
            Container = container,
            Rows = [.. rows.Select(r => new QueryTreeRow { Name = r })]
        };

        var plan = new QueryTreeNode
        {
            Id = 3,
            Name = "CXteNLJoin",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Node Id", Detail = "0" }]
        };

        var join = Iterator(2, 1, "Outer Status", "Inner Status", "Inputs", "Inputs");

        var profile = Profile(1);

        var scene = Build([new(profile, -1),
                           new(join, 1, IsOwned: true),
                           new(plan, 1, 0),
                           new(Profile(4), 2, 2),
                           new(Iterator(5, 4, "Current Range", "Rowset"), 4, IsOwned: true),
                           new(Profile(6), 2, 3),
                           new(Iterator(7, 6, "Current Range", "Rowset"), 6, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single(c => Overlaps(plan.X, plan.Y, plan.Width, plan.Height, c));

        Assert.Equal((false, false, true),
                     (scene.Nodes.Exists(n => n.Container != 1 && Overlaps(n.X, n.Y, n.Width, n.Height, container)),
                      scene.Containers.Exists(c => c != container && Overlaps(c.X, c.Y, c.Width, c.Height, container)),
                      plan.Y > profile.Y + profile.Height));
    }

    [Fact]
    public void A_Container_Raised_Beside_Its_Parent_Container_Sits_Right_Of_The_Nodes_Hanging_Out_Of_It()
    {
        static QueryTreeNode Member(int id, int container, string name, params string[] rows) => new()
        {
            Id = id,
            Name = name,
            Detail = string.Empty,
            Container = container,
            Rows = [.. rows.Select(r => new QueryTreeRow { Name = r })]
        };

        var plan = Member(3, 1, "CXteScalar", "Input 0", "Compiled Plan");

        var (scan, scalar) = (Node(4), Node(5));

        var scene = Build([new(Member(1, 1, "CQScanProfileNew", "Plan Object"), -1),
                           new(Member(2, 1, "CQScanComputeScalarNew", "Inputs"), 1, IsOwned: true),
                           new(plan, 1, 0),
                           new(scan, 3, 0),
                           new(scalar, 3, 1),
                           new(Member(6, 6, "CQScanProfileNew", "Plan Object", "Inputs"), 2, 0),
                           new(Member(7, 6, "CQScanTableScanNew", "Rowset", "Client Row", "Prefetch Buffer", "Current Row"),
                               6,
                               IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var raised = scene.Containers.Single(c => c.Node == 6);

        Assert.Equal((false, true),
                     (scene.Nodes.Exists(n => n.Container != 6 && Overlaps(n.X, n.Y, n.Width, n.Height, raised)),
                      raised.Y < scan.Y));
    }

    [Fact]
    public void An_Operator_Below_One_Whose_Storage_Container_Is_Raised_Keeps_The_Usual_Gap_From_It()
    {
        static QueryTreeNode Member(int id, long? container, params string[] rows) => new()
        {
            Id = id,
            Name = $"Node {id}",
            Detail = string.Empty,
            Container = container,
            Rows = [.. rows.Select(r => new QueryTreeRow { Name = r })]
        };

        static double GetGap(bool hasStorage)
        {
            List<QueryTreeLayoutItem> items =
            [
                new(Member(1, null, "Input 0", "Input 1"), -1),
                new(Member(10, 10), 1, 0),
                new(Member(11, 10, "Current Range", "Range Is Set", "Rowset"), 10, IsOwned: true),
                new(Member(20, 20), 1, 1),
                new(Member(21, 20, "Rowset"), 20, IsOwned: true)
            ];

            if (hasStorage)
            {
                items.AddRange([new(Member(12, 12, "Data Set Session"), 11, 2),
                                new(Member(13, 12, "Row Scanner"), 12, 0, IsOwned: true),
                                new(Member(14, 12, "Row"), 12, 0, IsOwned: true),
                                new(Member(15, 12, "Page"), 12, 0, IsOwned: true)]);
            }

            var scene = Build(items, direction: GraphDirection.LeftRight);

            var above = scene.Nodes.Where(n => n.Container is 10 or 12).Max(n => n.Y + n.Height);

            return scene.Nodes.Single(n => n.Id == 20).Y - above;
        }

        Assert.Equal(GetGap(false), GetGap(true), 3);
    }

    [Fact]
    public void A_Plan_Object_Hangs_Below_Its_Iterator_And_Keeps_Its_Container_Clear_Of_The_Inputs()
    {
        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var top = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanTopNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [.. new[] { "Top Count", "Rows Remaining", "Inputs", "Plan Object" }.Select(r => new QueryTreeRow { Name = r })]
        };

        var plan = new QueryTreeNode
        {
            Id = 3,
            Name = "CXteTop",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Node Id", Detail = "0" }]
        };

        var seek = new QueryTreeNode { Id = 4, Name = "CQScanProfileNew", Detail = string.Empty, Container = 4 };

        var range = new QueryTreeNode
        {
            Id = 5,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 4,
            Rows = [.. new[] { "Current Range", "Range Is Set", "Rowset", "Client Row" }.Select(r => new QueryTreeRow { Name = r })]
        };

        var scene = Build([new(profile, -1),
                           new(top, 1, IsOwned: true),
                           new(seek, 2, 2),
                           new(range, 4, IsOwned: true),
                           new(plan, 2, 3)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single(c => Overlaps(plan.X, plan.Y, plan.Width, plan.Height, c));

        Assert.Equal((false, false, true),
                     (scene.Nodes.Exists(n => n.Container != 1 && Overlaps(n.X, n.Y, n.Width, n.Height, container)),
                      scene.Containers.Exists(c => c != container && Overlaps(c.X, c.Y, c.Width, c.Height, container)),
                      plan.Y > top.Y + top.Height));
    }

    [Fact]
    public void Loops_Out_Of_A_Box_Keep_Its_Container_Clear_Of_The_Container_Beside_It()
    {
        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Inputs" }]
        };

        var hash = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanHash",
            Detail = string.Empty,
            Container = 1,
            Rows = [.. Enumerable.Range(0, 40).Select(i => new QueryTreeRow { Name = $"Entry {i}" })]
        };

        var input = new QueryTreeNode
        {
            Id = 3,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 3,
            Rows = [new QueryTreeRow { Name = "Inputs" }]
        };

        var scene = Build([new(profile, -1), new(hash, 1, IsOwned: true), new(input, 1, 0)],
                          links: [.. Enumerable.Range(0, 20).Select(i => new GraphLink(2, i, 2, TargetRow: 39 - i))],
                          direction: GraphDirection.LeftRight);

        var (own, beside) = (scene.Containers.Single(c => c.Node == 1), scene.Containers.Single(c => c.Node == 3));

        Assert.False(Overlaps(own.X, own.Y, own.Width, own.Height, beside));
    }

    [Fact]
    public void A_Child_Outside_The_Container_Stays_Beside_Its_Row_When_A_Lane_To_A_Lower_Box_Passes_Outside_It()
    {
        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Inputs" }, new QueryTreeRow { Name = "Plan Object" }]
        };

        var top = new QueryTreeNode { Id = 2, Name = "CQScanTopNew", Detail = string.Empty, Container = 1 };

        var plan = new QueryTreeNode
        {
            Id = 3,
            Name = "CXteTop",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Node Id", Detail = "0" }, new QueryTreeRow { Name = "Estimate" }]
        };

        var estimate = new QueryTreeNode { Id = 4, Name = "OperatorEstimate", Detail = string.Empty };

        var scene = Build([new(profile, -1), new(top, 1, 0), new(plan, 1, 1), new(estimate, 3, 1)],
                          direction: GraphDirection.LeftRight);

        var lane = scene.Connections.Single(c => c.Target == 2).Lines.Max(l => l.X1);

        Assert.Equal((plan.X + plan.Width + ColumnGap + LinkGap, true, true),
                     (estimate.X, lane > estimate.X + estimate.Width, top.Y > estimate.Y + estimate.Height));
    }

    [Fact]
    public void A_Bottom_Right_Box_Sits_Below_Every_Other_Box_In_Its_Container_And_Lines_Up_With_The_Rightmost()
    {
        var (profile, scan, enumerator, buffer) = GetPrefetchContainer("Slot");

        var scene = Build([new(profile, -1),
                           new(scan, 1, 0),
                           new(buffer, 2, 1, IsOwned: true),
                           new(enumerator, 2, 2, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        QueryTreeNode[] others = [profile, scan, enumerator];

        var line = scene.Connections.Single(c => c.Target == buffer.Id);

        Assert.Equal((0, true, (scan.Id, 1)),
                     (Math.Round(buffer.X + buffer.Width - others.Max(n => n.X + n.Width)),
                      buffer.Y > others.Max(n => n.Y + n.Height),
                      (line.Source, line.Row)));
    }

    [Fact]
    public void A_Bottom_Right_Box_Wider_Than_Its_Container_Starts_At_Its_Left_And_Keeps_The_Boxes_Beside_It_Outside()
    {
        var (profile, scan, enumerator, buffer) = GetPrefetchContainer(new string('S', 120));

        var rowset = new QueryTreeNode { Id = 5, Name = "RowsetNewSS", Detail = string.Empty };

        var scene = Build([new(profile, -1),
                           new(scan, 1, 0),
                           new(buffer, 2, 1, IsOwned: true),
                           new(enumerator, 2, 2, IsOwned: true),
                           new(rowset, 2, 0)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal((profile.X, false, true),
                     (buffer.X,
                      Overlaps(rowset.X, rowset.Y, rowset.Width, rowset.Height, container),
                      Overlaps(buffer.X, buffer.Y, buffer.Width, buffer.Height, container)));
    }

    [Fact]
    public void A_Bottom_Right_Box_Sits_Below_Its_Container_Not_Below_A_Column_Beside_It()
    {
        var (profile, scan, _, buffer) = GetPrefetchContainer("Slot");

        var rowset = new QueryTreeNode
        {
            Id = 5,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Row" }]
        };

        var row = new QueryTreeNode { Id = 6, Name = "HeapRowObject", Detail = string.Empty };

        var scene = Build([new(profile, -1),
                           new(scan, 1, 0),
                           new(buffer, 2, 1, IsOwned: true),
                           new(rowset, 2, 0),
                           new(row, 5, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var right = buffer.X + buffer.Width;

        Assert.Equal((true, true, true),
                     (buffer.Y > scan.Y + scan.Height,
                      buffer.Y < row.Y + row.Height,
                      rowset.X > right && row.X > right));
    }

    [Fact]
    public void An_Aligned_Column_Stays_Close_To_A_Container_Holding_A_Plan_Object()
    {
        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Plan Object", Detail = "CXteTableScan" }]
        };

        var scan = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanTableScanNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Rowset" }, new QueryTreeRow { Name = "Client Row" }]
        };

        var plan = new QueryTreeNode
        {
            Id = 3,
            Name = "CXteTableScan",
            Detail = string.Empty,
            Container = 1,
            Rows = [.. new[] { "Node Id", "Table Alias", "Query", "Direct Select" }
                       .Select(r => new QueryTreeRow { Name = r, Detail = "0" })]
        };

        var rowset = new QueryTreeNode { Id = 4, Name = "RowsetNewSS", Detail = string.Empty, Align = "Storage Engine" };

        var scene = Build([new(profile, -1),
                           new(scan, 1, IsOwned: true),
                           new(plan, 1, 0),
                           new(rowset, 2, 0)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        var gap = rowset.X - (container.X + container.Width);

        Assert.Equal((true, true), (plan.Y > profile.Y + profile.Height, gap >= 0 && gap < NodeWidth));
    }

    [Fact]
    public void An_Owned_Object_Is_Reached_From_The_Row_That_Names_It()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanTableScanNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rowset" }, new QueryTreeRow { Name = "Prefetch Buffer" }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 1, IsOwned: true)], direction: GraphDirection.LeftRight);

        var (path, owned) = (scene.Connections.Single().Lines, scene.Nodes[1]);

        Assert.Equal((owner.X, owner.Y + HeaderHeight + 1.5 * QueryTreeNode.RowHeight, owned.X + owned.Width / 2, owned.Y),
                     (path[0].X1, path[0].Y1, path[^1].X2, path[^1].Y2));
    }

    [Fact]
    public void An_Owned_Input_Leaves_The_Right_End_Of_Its_Row_And_Hangs_On_The_Right()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Build Output Values" }, new QueryTreeRow { Name = "Build Input Values" }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 1, IsOwned: true, IsRight: true)],
                          direction: GraphDirection.LeftRight);

        var (path, owned) = (scene.Connections.Single().Lines, scene.Nodes[1]);

        Assert.Equal((owner.X + owner.Width, owned.X + owned.Width / 2, owned.Y, true),
                     (path[0].X1, path[^1].X2, path[^1].Y2, owned.X + owned.Width / 2 > owner.X + owner.Width / 2));
    }

    [Fact]
    public void An_Owned_Object_On_A_Right_Row_Leaves_The_Right_End_Of_Its_Row_And_Stays_Below_Its_Owner()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Build Key" }, new QueryTreeRow { Name = "Probe Worktable Group", IsRight = true }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 1, IsOwned: true)], direction: GraphDirection.LeftRight);

        var (path, owned) = (scene.Connections.Single().Lines, scene.Nodes[1]);

        Assert.Equal((owner.X + owner.Width, owned.X + owned.Width / 2, true),
                     (path[0].X1, path[^1].X2, owned.Y > owner.Y + owner.Height));
    }

    [Fact]
    public void A_Lane_To_A_Lower_Owned_Object_Passes_Outside_A_Wider_One_Above_It()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Container = 0,
            Rows =
            [
                new QueryTreeRow { Name = "Key Range" },
                new QueryTreeRow { Name = "B-Tree Manager" },
                new QueryTreeRow { Name = "Row Scanner" }
            ]
        };

        var scanner = new QueryTreeNode
        {
            Id = 1,
            Name = "IndexRowScanner With A Long Name To Be Wider Than Its Owner",
            Detail = string.Empty,
            Container = 0
        };

        var manager = new QueryTreeNode { Id = 2, Name = "BTreeMgr", Detail = string.Empty, Container = 0 };

        var scene = Build([new(owner, -1),
                           new(scanner, 0, 2, IsOwned: true, IsRight: true),
                           new(manager, 0, 1, IsOwned: true, IsRight: true)],
                          direction: GraphDirection.LeftRight);

        var through = scene.Connections.SelectMany(c => c.Lines).Count(l => scene.Nodes.Any(n => IsThrough(l, n)));

        Assert.Equal((true, true, 0),
                     (scanner.X + scanner.Width > owner.X + owner.Width, manager.Y > scanner.Y + scanner.Height, through));
    }

    [Fact]
    public void A_Link_Into_A_Right_Row_Enters_The_Right_End_Of_That_Row()
    {
        var parent = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Inputs" }]
        };

        var target = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Build Key" }, new QueryTreeRow { Name = "Build Partition Group", IsRight = true }]
        };

        var scene = Build([new(parent, -1), new(target, 0, 0)],
                          links: [new(0, -1, 1, TargetRow: 1)],
                          direction: GraphDirection.LeftRight);

        var end = scene.Connections.Single(c => c.TargetRow == 1).Lines[^1];

        Assert.Equal(target.X + target.Width, end.X2);
    }

    [Fact]
    public void A_Child_Starts_Beside_Its_Parent_And_What_The_Parent_Owns_Goes_Below_The_Child()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Inputs" }, new QueryTreeRow { Name = "Build Partition Group" }]
        };

        var wide = new QueryTreeNode
        {
            Id = 2,
            Name = "CHashWorkfilePartitionGroup With A Long Name To Be Wide",
            Detail = string.Empty
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 0), new(wide, 0, 1, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var (child, owned) = (scene.Nodes[1], scene.Nodes[2]);

        Assert.Equal((true, true, true),
                     (child.X >= owner.X + owner.Width + 10, child.X < owned.X + owned.Width, owned.Y > child.Y + child.Height));
    }

    [Fact]
    public void A_Panel_Covers_Its_Nodes_With_Six_Pixels_Around_And_Leaves_The_Rest_Out()
    {
        var program = new QueryTreeNode { Id = 1, Name = "CEsComp", Detail = string.Empty, Panel = 1 };

        var operand = new QueryTreeNode { Id = 2, Name = "CValHashSwitch", Detail = string.Empty, Panel = 1 };

        var scene = Build([Item(0, -1), new(program, 0), new(operand, 1), Item(3, 2)],
                          direction: GraphDirection.LeftRight);

        var panel = scene.Containers.Single(c => c.IsPanel);

        var outside = scene.Nodes[3];

        Assert.Equal((program.X - 6, program.Y - 6, operand.X + operand.Width + 6, true),
                     (panel.X, panel.Y, panel.X + panel.Width, outside.X > panel.X + panel.Width));
    }

    [Fact]
    public void A_Panel_Is_A_Container_Headed_By_Its_Name_That_Can_Be_Collapsed()
    {
        var output = new QueryTreeNode
        {
            Id = 6,
            Name = "Output Executor",
            Detail = string.Empty,
            Operator = "Query Output",
            Panel = 6,
            ToggleContainer = () => { }
        };

        var program = new QueryTreeNode { Id = 7, Name = "CEsComp", Detail = string.Empty, Panel = 6 };

        var scene = Build([new(output, -1), new(program, 6, IsOwned: true)]);

        var panel = scene.Containers.Single();

        Assert.Equal(("Query Output", true, true), (panel.Operator, panel.IsPanel, panel.Toggle is not null));
    }

    [Fact]
    public void A_Container_Takes_The_Badge_Of_The_Object_That_Starts_It()
    {
        var badge = new QueryTreeBadge("Storage Engine", Windows.UI.Color.FromArgb(0xFF, 0x06, 0x00, 0xA0));

        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Operator = "Rowset",
            Container = 1,
            ContainerBadge = badge,
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode
        {
            Id = 2,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Container = 1,
            ContainerBadge = new QueryTreeBadge("Other Badge", Windows.UI.Color.FromArgb(0xFF, 0, 0, 0))
        };

        var scene = Build([new(rowset, -1), new(session, 1, 0, IsOwned: true)], direction: GraphDirection.LeftRight);

        Assert.Equal(badge, scene.Containers.Single().Badge);
    }

    [Fact]
    public void A_Container_Takes_The_Breakpoint_Of_The_Object_That_Starts_It()
    {
        var watch = new QueryTreeWatch(true, false, () => { });

        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Operator = "Rowset",
            Container = 1,
            ContainerWatch = watch,
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode
        {
            Id = 2,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Container = 1,
            ContainerWatch = new QueryTreeWatch(false, false, () => { })
        };

        var scene = Build([new(rowset, -1), new(session, 1, 0, IsOwned: true)], direction: GraphDirection.LeftRight);

        Assert.Same(watch, scene.Containers.Single().Watch);
    }

    [Fact]
    public void A_Placed_Scene_Takes_The_Container_Breakpoint_Of_The_New_Nodes()
    {
        QueryTreeNode Rowset(bool isBreakpoint) => new()
        {
            Id = 1,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Operator = "Rowset",
            Container = 1,
            ContainerWatch = new QueryTreeWatch(isBreakpoint, false, () => { }),
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        QueryTreeNode Session() => new() { Id = 2, Name = "IndexDataSetSession", Detail = string.Empty, Container = 1 };

        var laidOut = Build([new(Rowset(true), -1), new(Session(), 1, 0, IsOwned: true)], direction: GraphDirection.LeftRight);

        var placed = Place(laidOut, [Rowset(false), Session()]);

        Assert.Equal((true, false),
                     (laidOut.Containers.Single().Watch?.IsBreakpoint == true, placed.Containers.Single().Watch?.IsBreakpoint == true));
    }

    [Fact]
    public void A_Container_Takes_The_Title_Icon_And_Colour_Of_The_Object_That_Starts_It()
    {
        var colour = Windows.UI.Color.FromArgb(0xFF, 0xFC, 0xF0, 0xF0);

        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Operator = "Rowset",
            OperatorIcon = "Database",
            Container = 1,
            ContainerColour = colour,
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode { Id = 2, Name = "IndexDataSetSession", Detail = string.Empty, Container = 1 };

        var scene = Build([new(rowset, -1), new(session, 1, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal(("Rowset", "Database", (Windows.UI.Color?)colour), (container.Operator, container.OperatorIcon, container.Colour));
    }

    [Fact]
    public void A_Line_Into_An_Owned_Node_With_A_Header_Enters_From_The_Side_At_Its_Title()
    {
        var output = new QueryTreeNode { Id = 6, Name = "Output Executor", Detail = string.Empty, Operator = "Query Output", Panel = 6 };

        var scene = Build([Item(0, -1), new(output, 0, IsOwned: true)], direction: GraphDirection.LeftRight);

        var last = scene.Connections.Single(c => c.Target == 6).Lines[^1];

        var title = output.Y + QueryTreeNode.OperatorHeight + HeaderHeight / 2;

        Assert.Equal((title, title, output.X), (last.Y1, last.Y2, last.X2));
    }

    [Fact]
    public void Links_Between_A_Risen_Panel_And_The_Container_Beside_It_Keep_A_Lane_Apart()
    {
        var output = new QueryTreeNode
        {
            Id = 6,
            Name = "Output Executor",
            Detail = string.Empty,
            Panel = 6,
            Rows = [.. Enumerable.Range(0, 5).Select(i => new QueryTreeRow { Name = $"Operand {i}" })]
        };

        static QueryTreeNode Member(int node) => new() { Id = node, Name = $"Node {node}", Detail = string.Empty, Container = 1 };

        var scene = Build([Item(0, -1),
                           new(Member(1), 0),
                           new(Member(2), 1, IsOwned: true),
                           new(Member(3), 1, IsOwned: true),
                           new(Member(4), 1, IsOwned: true),
                           new(Member(5), 1, IsOwned: true),
                           new(output, 0, IsOwned: true)],
                          links: [new(6, 0, 2), new(6, 1, 3), new(6, 2, 4), new(6, 3, 5), new(6, 4, 1)],
                          direction: GraphDirection.LeftRight);

        var (panel, container) = (scene.Containers.Single(c => c.IsPanel), scene.Containers.Single(c => !c.IsPanel));

        var crossing = scene.Connections.Count(c => c.Source == 6
                                                    && c.Lines.Any(l => Math.Abs(l.X1 - l.X2) < 0.5
                                                                        && l.X1 > panel.X + panel.Width
                                                                        && l.X1 < container.X));

        Assert.True(container.X - (panel.X + panel.Width) >= (crossing + 1) * LinkGap);
    }

    [Fact]
    public void A_Panel_Its_Owner_Owns_Rises_Into_The_Space_Below_The_Owner_Left_Of_A_Tall_Child()
    {
        var output = new QueryTreeNode { Id = 6, Name = "Output Executor", Detail = string.Empty, Panel = 6 };

        var scene = Build([Item(0, -1),
                           Item(1, 0),
                           new(Node(2), 1, IsOwned: true),
                           new(Node(3), 1, IsOwned: true),
                           new(Node(4), 1, IsOwned: true),
                           new(Node(5), 1, IsOwned: true),
                           new(output, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var panel = scene.Containers.Single(c => c.IsPanel);

        var child = scene.Nodes.Where(n => n.Id is >= 1 and <= 5).ToList();

        var isClear = child.TrueForAll(n => n.X > panel.X + panel.Width || n.Y > panel.Y + panel.Height || n.Y + n.Height < panel.Y);

        Assert.Equal((true, true, true),
                     (panel.Y > scene.Nodes[0].Y + scene.Nodes[0].Height, panel.Y + panel.Height < child.Max(n => n.Y + n.Height), isClear));
    }

    [Fact]
    public void A_Panel_Rises_Under_The_Owned_Box_Above_It_Clear_Of_That_Box_Side_Column()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "Statement",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Query Scan" }, new QueryTreeRow { Name = "Output Executor" }]
        };

        var output = new QueryTreeNode { Id = 6, Name = "Output Executor", Detail = string.Empty, Operator = "Query Output", Panel = 6 };

        var scene = Build([new(owner, -1),
                           new(Node(1), 0, 0, IsOwned: true),
                           Item(2, 1),
                           new(Node(3), 2, IsOwned: true),
                           new(Node(4), 2, IsOwned: true),
                           new(Node(5), 2, IsOwned: true),
                           new(output, 0, 1, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var panel = scene.Containers.Single(c => c.IsPanel);

        var scan = scene.Nodes.Single(n => n.Id == 1);

        var side = scene.Nodes.Where(n => n.Id is >= 2 and <= 5).ToList();

        var isClear = side.TrueForAll(n => n.X > panel.X + panel.Width || n.Y > panel.Y + panel.Height || n.Y + n.Height < panel.Y);

        Assert.Equal((true, true, true),
                     (panel.Y > scan.Y + scan.Height, panel.Y < side.Max(n => n.Y + n.Height), isClear));
    }

    [Fact]
    public void A_Link_From_Outside_A_Panel_Keeps_Clear_Of_It()
    {
        var program = new QueryTreeNode { Id = 1, Name = "CEsComp", Detail = string.Empty, Panel = 1 };

        var operand = new QueryTreeNode { Id = 2, Name = "CValConstXVar", Detail = string.Empty, Panel = 1 };

        var scene = Build([Item(0, -1), new(program, 0), new(operand, 1), Item(3, 2), Item(4, 0)],
                          links: [new(3, -1, 4)],
                          direction: GraphDirection.LeftRight);

        var panel = scene.Containers.Single(c => c.IsPanel);

        var (left, top, right, bottom) = (panel.X - 5, panel.Y - 5, panel.X + panel.Width + 5, panel.Y + panel.Height + 5);

        var lines = scene.Connections.Single(c => c.Source == 3 && c.Target == 4).Lines;

        Assert.DoesNotContain(lines, l => Math.Max(l.X1, l.X2) > left
                                          && Math.Min(l.X1, l.X2) < right
                                          && Math.Max(l.Y1, l.Y2) > top
                                          && Math.Min(l.Y1, l.Y2) < bottom);
    }

    [Fact]
    public void Nodes_Aligned_By_One_Name_Start_In_One_Column()
    {
        var shallow = new QueryTreeNode { Id = 3, Name = "RowsetNewSS", Detail = string.Empty, Align = "Storage Engine" };

        var deep = new QueryTreeNode { Id = 4, Name = "RowsetNewSS", Detail = string.Empty, Align = "Storage Engine" };

        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 1), new(shallow, 0), new(deep, 2)],
                          direction: GraphDirection.LeftRight);

        static bool IsOverlapping(QueryTreeNode b, QueryTreeNode o)
            => b.X < o.X + o.Width && o.X < b.X + b.Width && b.Y < o.Y + o.Height && o.Y < b.Y + b.Height;

        var overlaps = scene.Nodes.SelectMany((b, i) => scene.Nodes.Skip(i + 1).Where(o => IsOverlapping(b, o))).Count();

        Assert.Equal((deep.X, true, 0), (shallow.X, shallow.X > scene.Nodes[2].X, overlaps));
    }

    [Fact]
    public void An_Aligned_Column_Starts_Right_Of_Every_Other_Node()
    {
        var rowset = new QueryTreeNode { Id = 4, Name = "RowsetNewSS", Detail = string.Empty, Align = "Storage Engine" };

        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 1), Item(3, 2), new(rowset, 1)],
                          direction: GraphDirection.LeftRight);

        var others = scene.Nodes.Where(n => n != rowset).ToList();

        Assert.True(others.All(n => rowset.X >= n.X + n.Width + GraphLayout.ColumnGap));
    }

    [Fact]
    public void A_Split_Container_Meets_The_Container_Of_Its_Owner_With_One_Top_And_Bottom()
    {
        var (profile, scan, rowset, session) = GetSplitRowset();

        var scene = Build([new(profile, -1),
                           new(scan, 1, IsOwned: true),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split),
                           new(session, 3, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var left = scene.Containers.Single(c => c.Node == 1);

        var right = scene.Containers.Single(c => c.Node == 3);

        Assert.Equal((left.X + left.Width, left.Y, left.Height), (right.X, right.Y, right.Height));
    }

    [Fact]
    public void A_Split_Box_Starts_At_The_Top_Of_Its_Half_Below_The_Headers()
    {
        var (profile, scan, rowset, session) = GetSplitOperator();

        var scene = Build([new(profile, -1),
                           new(scan, 1, IsOwned: true),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split),
                           new(session, 3, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Source == 2 && c.Target == 3).Lines;

        var right = scene.Containers.Single(c => c.Node == 3);

        var boxTop = rowset.Y + QueryTreeNode.OperatorHeight;

        Assert.Equal((profile.Y + QueryTreeNode.OperatorHeight, true, rowset.X, rowset.Y + GetTitleMiddle(rowset)),
                     (rowset.Y, boxTop >= right.HeaderTop + QueryTreeNode.OperatorHeight, lines[^1].X2, lines[^1].Y2));
    }

    [Fact]
    public void A_Folded_Split_Stays_Level_With_The_Row_That_Leads_To_It()
    {
        var (profile, scan, rowset, _) = GetSplitOperator(true);

        var scene = Build([new(profile, -1),
                           new(scan, 1, IsOwned: true),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split)],
                          direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Source == 2 && c.Target == 3).Lines;

        Assert.Equal((1, lines[0].Y1), (lines.Count, lines[0].Y2));
    }

    [Fact]
    public void Boxes_Beside_The_Owner_Of_A_Split_Start_Past_The_Split_Container()
    {
        var (profile, sort, rowset, session) = GetSplitRowset("Rowset", "Inputs");

        var input = new QueryTreeNode { Id = 5, Name = "CQScanProfileNew", Detail = string.Empty, Container = 5 };

        var scene = Build([new(profile, -1),
                           new(sort, 1, IsOwned: true),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split),
                           new(session, 3, 0, IsOwned: true),
                           new(input, 2, 1)],
                          direction: GraphDirection.LeftRight);

        var split = scene.Containers.Single(c => c.Node == 3);

        Assert.True(scene.Containers.Single(c => c.Node == 5).X > split.X + split.Width);
    }

    [Fact]
    public void A_Split_Box_Rises_No_Higher_Than_A_Row_Line_That_Crosses_Its_Column()
    {
        var (profile, sort, rowset, session) = GetSplitRowset("Inputs", "Rowset");

        var input = new QueryTreeNode { Id = 5, Name = "CQScanProfileNew", Detail = string.Empty, Container = 5 };

        var scene = Build([new(profile, -1),
                           new(sort, 1, IsOwned: true),
                           new(rowset, 2, 1, BoxPosition: GraphBoxPosition.Split),
                           new(session, 3, 0, IsOwned: true),
                           new(input, 2, 0)],
                          direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Source == 2 && c.Target == 5).Lines;

        var inputs = sort.Y + GetRowMiddle(sort, 0);

        Assert.Equal((true, false), (rowset.Y > inputs, lines.Any(l => IsThrough(l, rowset))));
    }

    [Fact]
    public void A_Link_From_Below_The_Split_Row_Goes_Around_The_Split_Boxes()
    {
        var (profile, sort, rowset, session) = GetSplitRowset("Rowset", "Push Row Executor", "Inputs");

        var input = new QueryTreeNode { Id = 5, Name = "CQScanProfileNew", Detail = string.Empty, Container = 5 };

        var buffer = new QueryTreeNode
        {
            Id = 6,
            Name = "Prefetch Buffer",
            Detail = string.Empty,
            Container = 5,
            Rows = [new QueryTreeRow { Name = "Column 1" }, new QueryTreeRow { Name = "Column 2" }]
        };

        var scene = Build([new(profile, -1),
                           new(sort, 1, IsOwned: true),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split),
                           new(session, 3, 0, IsOwned: true),
                           new(input, 2, 2),
                           new(buffer, 5, IsOwned: true)],
                          links: [new(2, 1, 6, TargetRow: 0)],
                          direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Source == 2 && c.Target == 6).Lines;

        Assert.DoesNotContain(lines, l => IsThrough(l, rowset) || IsThrough(l, session));
    }

    [Fact]
    public void The_Operator_Header_Spans_A_Split_And_The_Storage_Header_Sits_Below_It()
    {
        var (profile, scan, rowset, session) = GetSplitOperator();

        var scene = Build([new(profile, -1),
                           new(scan, 1, IsOwned: true),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split),
                           new(session, 3, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var left = scene.Containers.Single(c => c.Node == 1);

        var right = scene.Containers.Single(c => c.Node == 3);

        Assert.Equal((right.X + right.Width, true, left.Y + QueryTreeNode.OperatorHeight),
                     (left.HeaderRight, right.IsSubHeader, right.HeaderTop));
    }

    [Fact]
    public void A_Folded_Split_Is_A_Strip_As_Wide_As_A_Header_And_As_Tall_As_Its_Operator()
    {
        var (profile, scan, rowset, _) = GetSplitOperator(true);

        var scene = Build([new(profile, -1),
                           new(scan, 1, IsOwned: true),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split)],
                          direction: GraphDirection.LeftRight);

        var left = scene.Containers.Single(c => c.Node == 1);

        var right = scene.Containers.Single(c => c.Node == 3);

        Assert.Equal((left.X + left.Width, QueryTreeNode.OperatorHeight, left.Height, true, true),
                     (right.X,
                      right.Width,
                      right.Height,
                      right.IsHeaderVertical,
                      rowset.X >= right.X && rowset.X + rowset.Width <= right.X + right.Width));
    }

    [Fact]
    public void A_Split_Box_Outside_A_Container_Is_Placed_Beside_Its_Owner()
    {
        var (_, scan, rowset, session) = GetSplitRowset();

        scan.Container = null;

        var scene = Build([new(scan, -1),
                           new(rowset, 2, 0, BoxPosition: GraphBoxPosition.Split),
                           new(session, 3, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var right = scene.Containers.Single(c => c.Node == 3);

        Assert.True(right.X >= scan.X + scan.Width + GraphLayout.ColumnGap);
    }

    [Fact]
    public void A_Panel_Around_An_Executor_And_Its_Program_Is_Drawn()
    {
        const long PanelId = -8156294248785996896;

        var executor = new QueryTreeNode { Id = 1, Name = "CEsExec", Detail = string.Empty, Panel = PanelId };

        var program = new QueryTreeNode { Id = 2, Name = "CEsComp", Detail = string.Empty, Panel = PanelId };

        var scene = Build([Item(0, -1), new(executor, 0), new(program, 1, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var panel = scene.Containers.Single(c => c.IsPanel);

        Assert.Equal((executor.Y - 6, program.Y + program.Height + 6), (panel.Y, panel.Y + panel.Height));
    }

    [Fact]
    public void Owned_Objects_Named_By_One_Row_Share_One_Lane_Beside_The_Owner()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Build Input Values" }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 0, IsOwned: true), new(Node(2), 0, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var lanes = scene.Connections.Select(c => c.Lines[1].X1).Distinct().ToList();

        Assert.Equal((1, true), (lanes.Count, lanes[0] < owner.X));
    }

    [Fact]
    public void A_Table_With_A_Third_Heading_Makes_Room_For_Its_Column()
    {
        QueryTreeNode Program(params string[] headings) => new()
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "I", Headings = headings },
                    new QueryTreeRow { Index = "0", Name = "G", Detail = "1", Depth = 1, Cells = [new("Push 1")] }]
        };

        var (two, three) = (Program("Handler", "Operand"), Program("Handler", "Operand", "Stack"));

        Build([new(two, -1)]);

        Build([new(three, -1)]);

        Assert.Equal(QueryTreeNode.CellWidth, three.Width - two.Width, 6);
    }

    [Fact]
    public void An_Operator_Node_Keeps_Its_Operator_Header_Above_Its_Rows()
    {
        var root = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Table Scan",
            Container = 0,
            Rows = [new QueryTreeRow { Name = "Plan Object", Detail = "CXteTableScan" }]
        };

        Build([new(root, -1)]);

        Assert.Equal(QueryTreeNode.OperatorHeight + HeaderHeight + QueryTreeNode.RowHeight, root.Height);
    }

    [Fact]
    public void A_Collapsed_Container_Is_Only_Its_Operator_Header()
    {
        var root = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Hash Match",
            Container = 0,
            IsContainerCollapsed = true
        };

        var scene = Build([new(root, -1)]);

        Assert.Equal(QueryTreeNode.OperatorHeight, scene.Containers.Single().Height);
    }

    [Fact]
    public void A_Collapsed_Container_Leaves_Its_Title_Room_Beside_Its_Badge_And_Chevron()
    {
        const string Title = "Clustered Index Seek (Node 2)";

        var root = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = Title,
            Container = 0,
            IsContainerCollapsed = true,
            ContainerBadge = new QueryTreeBadge("Operator", default)
        };

        var container = Build([new(root, -1)]).Containers.Single();

        using var measurer = new QueryTreeTextMeasurer();

        measurer.OperatorFont.Size = QueryTreeTextMeasurer.NameSize;

        measurer.BadgeFont.Size = QueryTreeTextMeasurer.BadgeSize;

        var badge = QueryTreeTextMeasurer.BadgeGap + measurer.BadgeFont.MeasureText("Operator") + 2 * QueryTreeTextMeasurer.BadgePadding;

        var room = container.Width
                   - 2 * QueryTreeTextMeasurer.TextPadding
                   - QueryTreeNode.IconSize
                   - QueryTreeNode.IconGap
                   - badge
                   - QueryTreeNode.ChevronSpace
                   - QueryTreeControl.ContainerChevronMargin;

        Assert.True(room >= measurer.OperatorFont.MeasureText(Title));
    }

    [Fact]
    public void A_Container_Takes_Its_Tab_From_The_Object_That_Starts_It()
    {
        var opened = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Hash Match",
            Container = 0,
            IsContainerCollapsed = true,
            IsContainerInTab = true
        };

        var closed = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Index Seek",
            Container = 1,
            OpenContainerTab = () => { }
        };

        var containers = Build([new(opened, -1), new(closed, -1)]).Containers.ToDictionary(c => c.Node);

        Assert.Equal((true, false, false, true),
                     (containers[0].IsInTab, containers[0].OpenTab is not null, containers[1].IsInTab, containers[1].OpenTab is not null));
    }

    [Fact]
    public void Lines_From_The_Rows_Of_A_Collapsed_Container_Meet_Its_Header()
    {
        var root = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Hash Match",
            Container = 0,
            IsContainerCollapsed = true,
            Rows = [new QueryTreeRow { Name = "Inputs", Detail = "CQScanHash" }, new QueryTreeRow { Name = "Output", Detail = "CValRow" }]
        };

        var scene = Build([new(root, -1), new(Node(1), 0, 1), Item(2, -1)],
                          links: [new(0, 1, 2)],
                          direction: GraphDirection.LeftRight);

        var header = scene.Containers.Single().Y + QueryTreeNode.OperatorHeight / 2;

        var (tree, link) = (scene.Connections.Single(c => c.Target == 1), scene.Connections.Single(c => c.Target == 2));

        Assert.Equal((header, true), (tree.Lines[0].Y1, Math.Abs(link.Lines[0].Y1 - header) <= 5));
    }

    [Fact]
    public void A_Dragged_Width_Sets_The_Width_Of_Its_Box_And_The_Box_Beside_It_Keeps_Its_Gap()
    {
        var before = Build([Item(0, -1), Item(1, 0), Item(2, 0)]);

        var dragged = Node(1);

        dragged.DraggedWidth = 500;

        var after = Build([Item(0, -1), new QueryTreeLayoutItem(dragged, 0), Item(2, 0)]);

        static double GetGap(QueryTreeScene scene) => scene.Nodes[2].X - scene.Nodes[1].X - scene.Nodes[1].Width;

        Assert.Equal((500, GetGap(before)), (after.Nodes[1].Width, GetGap(after)));
    }

    [Fact]
    public void A_Box_Dragged_Narrower_Than_Its_Text_Stops_At_The_Smallest_Box_Width()
    {
        var node = new QueryTreeNode { Id = 0, Name = "A Box Title Long Enough To Need More Room", Detail = string.Empty };

        var natural = Build([new QueryTreeLayoutItem(node, -1)]).Nodes[0].Width;

        node.DraggedWidth = 50;

        var dragged = Build([new QueryTreeLayoutItem(node, -1)]).Nodes[0].Width;

        Assert.Equal((true, QueryTreeNode.MinimumWidth), (natural > QueryTreeNode.MinimumWidth, dragged));
    }

    [Fact]
    public void A_Node_With_A_Data_Value_Grows_Past_The_Usual_Width_To_Fit_It()
    {
        QueryTreeNode Hash(bool isData) => new()
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows =
            [
                new QueryTreeRow
                {
                    Label = "Build Input Values",
                    Index = "0",
                    Name = "CValConstXVar",
                    Detail = "50",
                    Depth = 1,
                    IsData = isData
                }
            ]
        };

        var (plain, data) = (Hash(false), Hash(true));

        Build([new(plain, -1)]);

        Build([new(data, -1)]);

        Assert.Equal((MaximumNodeWidth, true), (plain.Width, data.Width > MaximumNodeWidth));
    }

    [Fact]
    public void Each_Added_Column_Makes_Room_For_Its_Heading_And_Cells()
    {
        QueryTreeNode Program(string[] headings, string[] cells) => new()
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "I", Headings = headings },
                    new QueryTreeRow
                    {
                        Index = "0",
                        Name = "G",
                        Detail = "1",
                        Depth = 1,
                        Cells = [.. cells.Select(c => new QueryTreeCell(c))]
                    }]
        };

        var stack = Program(["Handler", "Operand", "Stack"], ["Push 1"]);

        var added = Program(["Handler", "Operand", "Stack", "Parameter 3"], ["Push 1", "0x1F4000260A8"]);

        Build([new(stack, -1)]);

        Build([new(added, -1)]);

        Assert.True(added.Width - stack.Width >= "0x1F4000260A8".Length * 7);
    }

    [Fact]
    public void A_Table_With_Its_Detail_Column_Turned_Off_Is_Narrower()
    {
        QueryTreeNode Program(string detailHeading, string detail) => new()
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "I", Headings = ["Handler", detailHeading] },
                    new QueryTreeRow { Index = "0", Name = "CTEsCompare<Int,Int>::BlCompareXcArgArg", Detail = detail, Depth = 1 }]
        };

        var (shown, hidden) = (Program("Operand", "1"), Program(string.Empty, string.Empty));

        Build([new(shown, -1)]);

        Build([new(hidden, -1)]);

        Assert.True(hidden.Width < shown.Width);
    }

    [Fact]
    public void A_Node_Is_Wide_Enough_For_The_Longest_Value_A_Row_Takes()
    {
        QueryTreeNode Counter(int length) => new()
        {
            Id = 0,
            Name = "CQScanTopNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rows Remaining", Detail = "9", MaximumDetailLength = length }]
        };

        var (current, longest) = (Counter(1), Counter(30));

        Build([new(current, -1)]);

        Build([new(longest, -1)]);

        Assert.True(longest.Width > current.Width);
    }

    [Fact]
    public void A_Short_Value_Takes_Only_The_Room_Its_Longest_Value_Needs()
    {
        QueryTreeNode Counter(int length) => new()
        {
            Id = 0,
            Name = "CQScanTopNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rows Remaining", Detail = "9", MaximumDetailLength = length }]
        };

        var (current, longest) = (Counter(1), Counter("9223372036854775807".Length));

        Build([new(current, -1)]);

        Build([new(longest, -1)]);

        Assert.True(longest.Width > current.Width);
    }

    [Fact]
    public void A_Column_Is_Wide_Enough_For_The_Longest_Value_Its_Cells_Take()
    {
        QueryTreeNode Program(int length) => new()
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "I", Headings = ["Handler", "Operand", "Stack"] },
                    new QueryTreeRow
                    {
                        Index = "0", Name = "G", Detail = "1", Depth = 1, Cells = [new("Push 1") { MaximumLength = length }]
                    }]
        };

        var (current, longest) = (Program(0), Program("Pop 2, Push 1, Push 2".Length));

        Build([new(current, -1)]);

        Build([new(longest, -1)]);

        Assert.True(longest.Width > current.Width);
    }

    [Fact]
    public void A_Blank_Page_Takes_The_Room_Of_A_Page()
    {
        QueryTreeNode Buffer(string page) => new()
        {
            Id = 0,
            Name = "BUF",
            Detail = string.Empty,
            Rows = [new QueryTreeRow
                    {
                        Name = "Page",
                        Detail = page,
                        MaximumDetailLength = page.Length,
                        MinimumValueWidth = QueryTreeNode.PageValueWidth
                    }]
        };

        var (blank, read) = (Buffer(string.Empty), Buffer("1:1048"));

        Build([new(blank, -1)]);

        Build([new(read, -1)]);

        Assert.Equal(read.Width, blank.Width);
    }

    [Fact]
    public void A_Blank_Record_Cell_Takes_The_Room_Of_A_Record()
    {
        QueryTreeNode Rows(string record) => new()
        {
            Id = 0,
            Name = "CValRow",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "I", Headings = ["Value", "Operand", "Record"] },
                    new QueryTreeRow
                    {
                        Index = "0",
                        Name = "G",
                        Detail = "1",
                        Depth = 1,
                        Cells = [new(record, IsId: true) { MaximumLength = record.Length, MinimumWidth = QueryTreeNode.RecordValueWidth }]
                    }]
        };

        var (blank, read) = (Rows(string.Empty), Rows("(1:100:3)"));

        Build([new(blank, -1)]);

        Build([new(read, -1)]);

        Assert.Equal(read.Width, blank.Width);
    }

    [Fact]
    public void A_Third_Column_Widens_For_Its_Longest_Text()
    {
        QueryTreeNode Program(string extra) => new()
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "I", Headings = ["Handler", "Operand", "Stack"] },
                    new QueryTreeRow { Index = "0", Name = "G", Detail = "1", Depth = 1, Cells = [new(extra)] }]
        };

        var (push, both) = (Program("Push 1"), Program("Pop 2, Push 1"));

        Build([new(push, -1)]);

        Build([new(both, -1)]);

        Assert.True(both.Width > push.Width);
    }

    [Fact]
    public void A_Table_Is_Wider_Than_A_Plain_Node_And_Keeps_Its_Width_When_Its_Operands_Change()
    {
        QueryTreeNode Program(string operand) => new()
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Instructions", Headings = ["Handler", "Operand", "Stack"] },
                    new QueryTreeRow { Index = "0", Name = "CTEsCompare<Int,Int>::BlCompareXcArgArg", Detail = operand, Depth = 1 }]
        };

        var (before, after) = (Program("9"), Program("Clustered table row 1000"));

        Build([new(before, -1)]);

        Build([new(after, -1)]);

        Assert.Equal((true, before.Width), (before.Width > MaximumNodeWidth, after.Width));
    }

    [Fact]
    public void A_Value_Shown_With_Its_Name_Makes_Room_For_The_Name()
    {
        QueryTreeNode Program(string? valueName) => new()
        {
            Id = 0,
            Name = "CEsCompFull",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Instructions", Headings = ["Handler", "Operand", "Stack"] },
                    new QueryTreeRow
                    {
                        Index = "1",
                        Name = "CValEsConstXVar::EsGetData8",
                        Detail = "2",
                        ValueName = valueName,
                        Depth = 1,
                        IsData = true,
                        Cells = [new("Push 1")]
                    }]
        };

        var (plain, named) = (Program(null), Program("CValEsConstXVar"));

        Build([new(plain, -1)]);

        Build([new(named, -1)]);

        Assert.True(named.Width - plain.Width >= "CValEsConstXVar".Length * 6);
    }

    [Fact]
    public void A_Data_Value_Takes_The_Room_Of_The_Longest_Value_It_Takes_In_The_Run()
    {
        QueryTreeNode Program(int length) => new()
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Instructions", Headings = ["Handler", "Operand", "Stack"] },
                    new QueryTreeRow
                    {
                        Index = "0",
                        Name = "CValEsConstXVar::EsGetData8",
                        Detail = "1000",
                        MaximumDetailLength = length,
                        ValueName = "CValEsConstXVar",
                        Depth = 1,
                        IsData = true,
                        Cells = [new("Push 1")]
                    }]
        };

        var (current, longest) = (Program("1000".Length), Program("2026-12-07 17:05:59".Length));

        Build([new(current, -1)]);

        Build([new(longest, -1)]);

        Assert.True(longest.Width > current.Width);
    }

    [Fact]
    public void A_Table_Leaves_Its_Values_The_Same_Room_As_A_Plain_Row()
    {
        var bindings = new QueryTreeNode
        {
            Id = 0,
            Name = "AccBindings",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Column Bindings", Headings = ["Type", "Offset"] },
                    new QueryTreeRow { Index = "0", Name = "Int", Detail = "4", Depth = 1 }]
        };

        Build([new(bindings, -1)]);

        Assert.True(bindings.Width < MaximumNodeWidth);
    }

    [Fact]
    public void A_List_Name_Widens_The_Column_Before_Its_Items_Like_A_Field_Name()
    {
        QueryTreeNode Executor(string label) => new()
        {
            Id = 0,
            Name = "Predicate",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Index = "0", Label = label, Name = "CValEsConstXVar", Detail = "1000", Depth = 1 }]
        };

        var (narrow, wide) = (Executor("In"), Executor("Operand Values With A Long Name"));

        Build([new(narrow, -1)]);

        Build([new(wide, -1)]);

        Assert.True(wide.Width > narrow.Width);
    }

    [Fact]
    public void A_Node_Keeps_Its_Width_When_Its_Values_Change()
    {
        QueryTreeNode Scan(string value) => new()
        {
            Id = 0,
            Name = "CQScanTopNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rows Remaining", Detail = value }]
        };

        var (before, after) = (Scan("9"), Scan("Clustered table row 1000"));

        Build([new(before, -1)]);

        Build([new(after, -1)]);

        Assert.Equal(before.Width, after.Width);
    }

    [Fact]
    public void A_Node_Is_As_Wide_As_Size_To_Fit_Makes_It()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsCompFull",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Handler", Detail = "TCValSSInRowExprFilter<VarBinary,0,0>", MaximumDetailLength = 37 }]
        };

        Build([new(node, -1)]);

        using var measurer = new QueryTreeTextMeasurer();

        Assert.Equal(measurer.GetFitWidth(node), node.Width);
    }

    [Fact]
    public void A_Value_That_Can_Step_To_Its_Next_Change_Makes_Room_For_The_Step_Next_Button_Beside_Its_Breakpoint()
    {
        QueryTreeNode Handler(Func<TracePoint?>? stepNext) => new()
        {
            Id = 0,
            Name = "CEsCompFull",
            Detail = string.Empty,
            Rows =
            [
                new QueryTreeRow
                {
                    Name = "Handler",
                    Detail = "TCValSSInRowExprFilter<VarBinary,0,0>",
                    Watch = new QueryTreeWatch(false, false, () => { }) { StepNext = stepNext }
                }
            ]
        };

        using var measurer = new QueryTreeTextMeasurer();

        Assert.Equal(QueryTreeTextMeasurer.BreakpointSpace,
                     measurer.GetFitWidth(Handler(() => null)) - measurer.GetFitWidth(Handler(null)),
                     3);
    }

    [Fact]
    public void A_Record_Whose_Watch_Only_Shows_Changes_Makes_No_Room_For_A_Breakpoint()
    {
        QueryTreeNode Row(QueryTreeWatch? watch) => new()
        {
            Id = 0,
            Name = "BTreeRow",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Record", Detail = "(1:100:3)", IsData = true, Watch = watch }]
        };

        using var measurer = new QueryTreeTextMeasurer();

        var watch = new QueryTreeWatch(false, false, () => { }) { Record = GetRecordWatch(), IsBreakable = false };

        Assert.Equal(measurer.GetFitWidth(Row(null)), measurer.GetFitWidth(Row(watch)), 3);
    }

    [Fact]
    public void Only_Record_Rows_Among_Data_Rows_Show_Their_Changes()
    {
        QueryTreeRow Row(bool isData, bool isRecord) => new()
        {
            Name = "Record",
            Detail = "(1:100:3)",
            IsData = isData,
            Watch = new QueryTreeWatch(false, false, () => { }) { Record = isRecord ? GetRecordWatch() : null }
        };

        Assert.Equal((true, false, true),
                     (QueryTreeTextMeasurer.IsChangeVisible(Row(true, true)),
                      QueryTreeTextMeasurer.IsChangeVisible(Row(true, false)),
                      QueryTreeTextMeasurer.IsChangeVisible(Row(false, false))));
    }

    [Fact]
    public void A_Call_Row_Makes_Room_For_The_Longest_Chain_Of_Calls_It_Could_Show()
    {
        const string Chain = "Seek › HandleRoot › GetFirstLeafPage";

        QueryTreeNode Box(QueryTreeRow row) => new() { Id = 0, Name = "BTreeMgr", Detail = string.Empty, Rows = [row] };

        var call = new QueryTreeCurrentCall(string.Empty, null) { Chains = ["Seek", Chain] };

        using var measurer = new QueryTreeTextMeasurer();

        Assert.Equal(measurer.GetFitWidth(Box(new QueryTreeRow { Name = Chain, Detail = Chain })),
                     measurer.GetFitWidth(Box(new QueryTreeRow { Name = string.Empty, CurrentCall = call })));
    }

    [Fact]
    public void A_Call_Row_Showing_Its_Return_Takes_The_Room_Of_A_Row_Named_After_The_Call_With_The_Return_As_Its_Value()
    {
        QueryTreeNode Box(QueryTreeRow first)
            => new()
            {
                Id = 0,
                Name = "PageRef",
                Detail = string.Empty,
                Rows = [first, new QueryTreeRow { Name = "Search", Detail = "1:100:3" }]
            };

        var call = new QueryTreeCurrentCall("SearchPage", null) { Chains = ["SearchPage"], Return = "84" };

        var (split, plain) = (Box(new QueryTreeRow { Name = string.Empty, CurrentCall = call }),
                              Box(new QueryTreeRow { Name = "SearchPage", Detail = "84" }));

        var rect = new SKRect(0, 0, 400, 100);

        using var measurer = new QueryTreeTextMeasurer();

        Assert.Equal((measurer.GetRowColumns(plain, rect, 1).Values[0], measurer.GetFitWidth(plain)),
                     (measurer.GetRowColumns(split, rect, 1).Values[0], measurer.GetFitWidth(split)));
    }

    [Fact]
    public void A_Box_With_An_Embedded_Expression_Makes_Room_For_The_Icon_Before_Its_Title()
    {
        QueryTreeNode Box(bool hasExpression)
            => new() { Id = 0, Name = "CRangeEnumeratorSingle", Detail = string.Empty, HasExpression = hasExpression };

        using var measurer = new QueryTreeTextMeasurer();

        Assert.InRange(measurer.GetFitWidth(Box(true)) - measurer.GetFitWidth(Box(false)),
                       QueryTreeNode.ExpressionIconSize + QueryTreeNode.IconGap - 1,
                       QueryTreeNode.ExpressionIconSize + QueryTreeNode.IconGap + 1);
    }

    [Fact]
    public void Trailing_Spaces_In_A_Value_Do_Not_Widen_A_Node()
    {
        QueryTreeNode Column(string value) => new()
        {
            Id = 0,
            Name = "CValRow",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Value", Detail = value, MaximumDetailLength = 3 }]
        };

        var (plain, padded) = (Column("abc"), Column("abc" + new string(' ', 100)));

        Build([new(plain, -1)]);

        Build([new(padded, -1)]);

        Assert.Equal(plain.Width, padded.Width);
    }

    [Fact]
    public void A_Node_Keeps_The_Width_It_Was_First_Laid_Out_With_When_A_Wider_Value_Arrives()
    {
        QueryTreeNode Scan(int length) => new()
        {
            Id = 0,
            Name = "CQScanTopNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rows Remaining", Detail = new string('9', length), MaximumDetailLength = length }]
        };

        List<QueryTreeLayoutItem> first = [new(Scan(1), -1)];

        Build(first);

        List<QueryTreeLayoutItem> later = [new(Scan(60), -1)];

        QueryTreeWidthMap.Empty.With(first).Apply(later);

        Build(later);

        Assert.Equal(first[0].Node.Width, later[0].Node.Width);
    }

    [Fact]
    public void A_Width_The_User_Dragged_Is_Not_Kept_Once_The_Drag_Is_Cleared()
    {
        QueryTreeNode Scan(double? dragged) => new()
        {
            Id = 0,
            Name = "CQScanTopNew",
            Detail = string.Empty,
            DraggedWidth = dragged,
            Rows = [new QueryTreeRow { Name = "Rows Remaining", Detail = "9" }]
        };

        List<QueryTreeLayoutItem> dragged = [new(Scan(600), -1)];

        Build(dragged);

        List<QueryTreeLayoutItem> cleared = [new(Scan(null), -1)];

        QueryTreeWidthMap.Empty.With(dragged).Apply(cleared);

        Build(cleared);

        Assert.Equal((600, true), (dragged[0].Node.Width, cleared[0].Node.Width < 600));
    }

    [Fact]
    public void A_Collapsed_Container_Is_Only_As_Wide_As_Its_Title()
    {
        QueryTreeNode Join(long id, string name) => new()
        {
            Id = id,
            Name = "CQScanHashNew",
            Detail = string.Empty,
            Operator = name,
            Container = id,
            IsContainerCollapsed = true,
            FixedWidth = 400,
            Rows = [new QueryTreeRow { Name = "Build Input Values", Detail = new string('9', 60), MaximumDetailLength = 60 }]
        };

        var containers = Build([new(Join(0, "Hash Match"), -1), new(Join(1, "Clustered Index Seek"), -1)]).Containers
                                                                                                        .ToDictionary(c => c.Node);

        Assert.Equal((true, true), (containers[0].Width < QueryTreeNode.MinimumWidth, containers[1].Width > containers[0].Width));
    }

    [Fact]
    public void A_Container_Opens_At_Its_Own_Width_After_Being_Laid_Out_Collapsed()
    {
        QueryTreeNode Join(bool isCollapsed) => new()
        {
            Id = 0,
            Name = "CQScanHashNew",
            Detail = string.Empty,
            Operator = "Hash Match",
            Container = 0,
            IsContainerCollapsed = isCollapsed,
            Rows = [new QueryTreeRow { Name = "Rows Remaining", Detail = "9" }]
        };

        List<QueryTreeLayoutItem> collapsed = [new(Join(true), -1)];

        Build(collapsed);

        List<QueryTreeLayoutItem> expanded = [new(Join(false), -1)];

        QueryTreeWidthMap.Empty.With(collapsed).Apply(expanded);

        Build(expanded);

        Assert.Equal((true, (double?)null), (collapsed[0].Node.Width < expanded[0].Node.Width, expanded[0].Node.FixedWidth));
    }

    [Fact]
    public void A_Row_That_Repeats_Its_Name_Needs_No_Value_Column()
    {
        QueryTreeNode Owner(string detail) => new()
        {
            Id = 0,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Prefetch Buffer", Detail = detail }]
        };

        var (repeated, other) = (Owner("Prefetch Buffer"), Owner("RowsetNewSS Prefetch Buffer"));

        Build([new(repeated, -1)]);

        Build([new(other, -1)]);

        Assert.Equal((true, false, true), (repeated.Rows[0].IsNameOnly, other.Rows[0].IsNameOnly, repeated.Width < other.Width));
    }

    [Fact]
    public void A_Box_With_A_Summary_Chevron_Makes_Room_For_It_In_Its_Header()
    {
        QueryTreeNode Scan(bool hasDetail) => new()
        {
            Id = 0,
            Name = "Build Hash Expression Executor For The Probe Input",
            Detail = string.Empty,
            ToggleSummary = hasDetail ? () => { } : null
        };

        var (toggled, plain) = (Scan(true), Scan(false));

        Build([new(toggled, -1)]);

        Build([new(plain, -1)]);

        Assert.Equal(QueryTreeNode.ChevronSpace, toggled.Width - plain.Width, 6);
    }

    [Fact]
    public void A_Box_With_Badges_Leaves_A_Gap_Before_Its_Summary_Chevron_When_It_Has_No_Breakpoint()
    {
        QueryTreeNode Scan(bool hasDetail, bool hasWatch) => new()
        {
            Id = 0,
            Name = "Build Hash Expression Executor For The Probe Input",
            Detail = string.Empty,
            Badges = [new QueryTreeBadge("Iterator", default)],
            ToggleSummary = hasDetail ? () => { } : null,
            Watch = hasWatch ? new QueryTreeWatch(false, false, () => { }) : null
        };

        var (toggled, plain) = (Scan(true, false), Scan(false, false));

        var (watchedToggled, watched) = (Scan(true, true), Scan(false, true));

        Build([new(toggled, -1)]);

        Build([new(plain, -1)]);

        Build([new(watchedToggled, -1)]);

        Build([new(watched, -1)]);

        Assert.Equal((QueryTreeNode.ChevronSpace + QueryTreeTextMeasurer.HeaderChevronGap, QueryTreeNode.ChevronSpace),
                     (Math.Round(toggled.Width - plain.Width, 4), Math.Round(watchedToggled.Width - watched.Width, 4)));
    }

    [Fact]
    public void A_Profiled_Operator_Adds_A_Header_Above_The_Title()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Clustered Index Seek",
            OperatorIcon = "ClusteredIndexSeek"
        };

        Build([new(node, -1)]);

        var needed = QueryTreeNode.IconSize + QueryTreeNode.IconGap + "Clustered Index Seek".Length * 7;

        Assert.Equal((QueryTreeNode.OperatorHeight + HeaderHeight, true), (node.Height, node.Width >= needed));
    }

    [Fact]
    public void A_Container_Takes_Its_Header_From_The_Profiled_Operator_And_Surrounds_Its_Nodes()
    {
        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Clustered Index Seek",
            OperatorIcon = "ClusteredIndexSeek",
            Container = 1
        };

        var iterator = new QueryTreeNode { Id = 2, Name = "CQScanRangeNew", Detail = string.Empty, Container = 1 };

        var scene = Build([Item(0, -1), new(profile, 0), new(iterator, 1, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal(("Clustered Index Seek", "ClusteredIndexSeek", profile.Y - 6, iterator.Y + iterator.Height + 6),
                     (container.Operator, container.OperatorIcon, container.Y, container.Y + container.Height));
    }

    [Fact]
    public void The_First_Child_Operator_Sits_Just_Below_The_Top_Of_Its_Parent_Operator_And_The_Next_Keeps_Its_Place()
    {
        static QueryTreeNode Profile(int node) => new()
        {
            Id = node,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = $"Operator {node}",
            Container = node
        };

        static QueryTreeNode Member(int node, int container, int rows) => new()
        {
            Id = node,
            Name = $"Node {node}",
            Detail = string.Empty,
            Container = container,
            Rows = [.. Enumerable.Range(0, rows).Select(i => new QueryTreeRow { Name = $"Row {i}" })]
        };

        var (first, second, hash) = (Profile(3), Profile(5), Member(2, 1, 8));

        var scene = Build([new(Profile(1), -1),
                           new(hash, 1, IsOwned: true),
                           new(first, 2, 5),
                           new(Member(4, 3, 0), 3, IsOwned: true),
                           new(second, 2, 6),
                           new(Member(6, 5, 0), 5, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var containers = scene.Containers.ToDictionary(c => c.Node);

        var into = scene.Connections.Single(c => c.Target == 3).Lines[^1];

        var rowMiddle = hash.Y + hash.RowsTop + 6.5 * QueryTreeNode.RowHeight;

        Assert.Equal((30, first.Y + QueryTreeNode.OperatorHeight + HeaderHeight / 2, true),
                     (containers[3].Y - containers[1].Y, into.Y2, second.Y + QueryTreeNode.OperatorHeight + HeaderHeight / 2 >= rowMiddle));
    }

    [Fact]
    public void Lines_Meet_A_Profiled_Operator_At_Its_Title_And_Bottom_Below_The_Container_Header()
    {
        var scan = new QueryTreeNode
        {
            Id = 0,
            Name = "CQueryScan",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Execution Context" }, new QueryTreeRow { Name = "Root Iterator" }]
        };

        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Clustered Index Seek",
            Container = 1
        };

        var range = new QueryTreeNode { Id = 2, Name = "CQScanRangeNew", Detail = string.Empty, Container = 1 };

        var scene = Build([new(scan, -1), new(profile, 0, 1), new(range, 1, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var title = profile.Y + QueryTreeNode.OperatorHeight + HeaderHeight / 2;

        var into = scene.Connections.Single(c => c.Target == 1).Lines[^1];

        var from = scene.Connections.Single(c => c.Target == 2).Lines[0];

        Assert.Equal((title, profile.Y + profile.Height), (into.Y2, from.Y1));
    }

    [Fact]
    public void A_Wrapped_Iterator_Hangs_From_The_Bottom_Of_Its_Profile_Below_Its_Plan_Object_Without_Crossing_It()
    {
        var scan = new QueryTreeNode
        {
            Id = 0,
            Name = "CQueryScan",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Execution Context" }, new QueryTreeRow { Name = "Root Iterator" }]
        };

        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Plan Object", Detail = "CXteRange" }]
        };

        var range = new QueryTreeNode { Id = 2, Name = "CQScanRangeNew", Detail = string.Empty, Container = 1 };

        var plan = new QueryTreeNode { Id = 3, Name = "CXteRange", Detail = string.Empty, Container = 1 };

        var scene = Build([new(scan, -1), new(profile, 0, 1), new(range, 1, IsOwned: true), new(plan, 1, 0)],
                          direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Target == 2).Lines;

        var planLines = scene.Connections.Single(c => c.Target == 3).Lines;

        Assert.Equal((profile.Y + profile.Height, true, true, profile.X + profile.Width, false),
                     (lines[0].Y1,
                      lines[0].X1 == lines[0].X2,
                      plan.Y < range.Y,
                      planLines[0].X1,
                      lines.Any(l => planLines.Any(p => IsCrossing(l, p)))));
    }

    [Fact]
    public void A_Plan_Object_Sits_Under_Its_Profile_And_Keeps_What_The_Iterator_Leads_To_Out_Of_The_Container()
    {
        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Plan Object", Detail = "CXteRange" }]
        };

        var range = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [.. new[] { "Rowset", "Client Row", "Prefetch Buffer" }.Select(r => new QueryTreeRow { Name = r })]
        };

        var plan = new QueryTreeNode { Id = 3, Name = "CXteRange", Detail = string.Empty, Container = 1 };

        var buffer = new QueryTreeNode { Id = 4, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        var scene = Build([new(profile, -1),
                           new(range, 1, IsOwned: true),
                           new(plan, 1, 0),
                           new(buffer, 2, 2, IsOwned: true),
                           new(Node(5), 2, 1, IsOwned: true),
                           new(Node(6), 2, 0)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal((false, true),
                     (scene.Nodes.Exists(n => n.Container != 1 && Overlaps(n.X, n.Y, n.Width, n.Height, container)), plan.Y < range.Y));
    }

    [Fact]
    public void A_Container_Expands_And_Collapses_Through_The_Node_It_Is_Named_For()
    {
        Action expandAll = () => { };

        Action collapseAll = () => { };

        var profile = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            ExpandAll = expandAll,
            CollapseAll = collapseAll
        };

        var iterator = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            ExpandAll = () => { }
        };

        var scene = Build([Item(0, -1), new(profile, 0), new(iterator, 1, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal((expandAll, collapseAll), (container.ExpandAll, container.CollapseAll));
    }

    [Fact]
    public void A_Line_Inside_A_Container_Stays_Inside_It_And_A_Line_Leaving_It_Runs_Outside()
    {
        var iterator = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Row Bindings" }, new QueryTreeRow { Name = "Prefetch Buffer" }]
        };

        var buffer = new QueryTreeNode { Id = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        var scene = Build([Item(0, -1),
                           new(iterator, 0),
                           new(buffer, 1, 1, IsOwned: true),
                           new(Node(3), 1, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        var inside = scene.Connections.Single(c => c.Target == 2).Lines;

        var outside = scene.Connections.Single(c => c.Target == 3).Lines;

        Assert.Equal((true, true),
                     (inside.All(l => Math.Min(l.X1, l.X2) > container.X
                                      && Math.Max(l.X1, l.X2) < container.X + container.Width
                                      && Math.Min(l.Y1, l.Y2) > container.Y
                                      && Math.Max(l.Y1, l.Y2) < container.Y + container.Height),
                      outside.Min(l => Math.Min(l.X1, l.X2)) < container.X - 6));
    }

    [Fact]
    public void A_Line_Inside_A_Panel_Stays_Inside_It_And_A_Line_Leaving_It_Runs_Outside()
    {
        var executor = new QueryTreeNode
        {
            Id = 1,
            Name = "Output Executor",
            Detail = string.Empty,
            Panel = 1,
            Rows = [new QueryTreeRow { Name = "Evaluator" }, new QueryTreeRow { Name = "Program" }]
        };

        var program = new QueryTreeNode { Id = 2, Name = "CEsComp", Detail = string.Empty, Panel = 1 };

        var scene = Build([Item(0, -1),
                           new(executor, 0),
                           new(program, 1, 1, IsOwned: true),
                           new(Node(3), 1, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var panel = scene.Containers.Single(c => c.IsPanel);

        var inside = scene.Connections.Single(c => c.Target == 2).Lines;

        var outside = scene.Connections.Single(c => c.Target == 3).Lines;

        Assert.Equal((true, true),
                     (inside.All(l => Math.Min(l.X1, l.X2) > panel.X
                                      && Math.Max(l.X1, l.X2) < panel.X + panel.Width
                                      && Math.Min(l.Y1, l.Y2) > panel.Y
                                      && Math.Max(l.Y1, l.Y2) < panel.Y + panel.Height),
                      outside.Min(l => Math.Min(l.X1, l.X2)) < panel.X - 6));
    }

    [Fact]
    public void An_Owned_Input_Linking_Into_A_Child_Beside_Its_Owner_Sits_Right_Of_The_Owner_Level_With_Its_Row()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Input" }, new QueryTreeRow { Name = "Build Input Values" }]
        };

        var input = new QueryTreeNode { Id = 3, Name = "CValConstXVar", Detail = string.Empty };

        var scene = Build([new(owner, -1),
                           new(Node(1), 0, 0),
                           new(Node(2), 1),
                           new(input, 0, 1, IsOwned: true, IsRight: true)],
                          links: [new(3, -1, 2)],
                          direction: GraphDirection.LeftRight);

        Assert.Equal((true, owner.Y + HeaderHeight + 1.5 * QueryTreeNode.RowHeight),
                     (input.X > owner.X + owner.Width, input.Y + HeaderHeight / 2));
    }

    [Fact]
    public void An_Input_Read_From_A_Child_Operator_Sits_In_That_Operators_Output_Column()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Inputs" }, new QueryTreeRow { Name = "Build Input Values" }]
        };

        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var buffer = new QueryTreeNode { Id = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        var input = new QueryTreeNode { Id = 3, Name = "CValConstXVar", Detail = string.Empty };

        var scene = Build([new(owner, -1),
                           new(profile, 0, 0),
                           new(buffer, 1),
                           new(input, 0, 1, IsOwned: true, IsRight: true)],
                          links: [new(3, -1, 2)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        var isInside = input.X > container.X
                       && input.X + input.Width < container.X + container.Width
                       && input.Y > container.Y
                       && input.Y + input.Height < container.Y + container.Height;

        Assert.Equal((true, true, true), (isInside, input.X < profile.X, scene.Connections.Any(c => c.Source == 0 && c.Target == 3)));
    }

    [Fact]
    public void A_Container_Beside_Its_Parent_Leaves_Four_Lanes_Of_Room_For_Lines_Between_Them()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Inputs" }]
        };

        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var scene = Build([new(owner, -1), new(profile, 0, 0)], direction: GraphDirection.LeftRight);

        Assert.True(scene.Containers.Single().X - (owner.X + owner.Width) >= 48);
    }

    [Fact]
    public void A_Line_Dropping_Into_A_Panel_Turns_Eight_Pixels_Above_It()
    {
        var statement = new QueryTreeNode
        {
            Id = 1,
            Name = "CXStmtSelect",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Output Executor" }]
        };

        var executor = new QueryTreeNode
        {
            Id = 2,
            Name = "Output Executor",
            Detail = string.Empty,
            Panel = 2,
            Rows = [new QueryTreeRow { Name = "Program" }]
        };

        var program = new QueryTreeNode { Id = 3, Name = "CEsComp", Detail = string.Empty, Panel = 2 };

        var scene = Build([Item(0, -1),
                           new(statement, 0),
                           new(executor, 1, 0, IsOwned: true),
                           new(program, 2, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var panel = scene.Containers.Single(c => c.IsPanel);

        var turn = scene.Connections.Single(c => c.Target == 2).Lines.Where(l => Math.Abs(l.Y1 - l.Y2) < 0.5).Max(l => l.Y1);

        Assert.InRange(panel.Y - turn, 8 - 0.5, 8 + 0.5);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void A_Table_Heading_With_Room_Is_Written_Upright_In_A_Narrow_Column(int count, bool expected)
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Instructions", Headings = ["Handler", "Operand"] },
                    .. Enumerable.Range(0, count).Select(i => new QueryTreeRow { Index = $"{i}", Name = "GetData", Depth = 1 })]
        };

        Build([new(node, -1)]);

        Assert.Equal(expected, node.Rows[0].IsVertical);
    }

    [Fact]
    public void A_Table_Heading_Spans_Only_Its_Own_Rows_When_An_Embedded_Box_Follows_It()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsExec",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Evaluation Stack", Headings = ["Status", "Type", "Value"] },
                    .. Enumerable.Range(0, 2).Select(i => new QueryTreeRow { Index = $"{i}", Name = "Push", Depth = 1 }),
                    new QueryTreeRow { Name = "Instructions", Label = "Program", Depth = 1, Headings = ["Handler", "Stack", "Operand"] },
                    .. Enumerable.Range(0, 6).Select(i => new QueryTreeRow { Index = $"{i}", Name = "GetData", Depth = 2 })]
        };

        Build([new(node, -1)]);

        Assert.Equal((false, true), (node.Rows[0].IsVertical, node.Rows[3].IsVertical));
    }

    [Fact]
    public void A_Label_Column_Is_Sized_Apart_From_The_Names_Of_Plain_Rows_Beside_It()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "HeapDataSetSession",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Predicate Result", Detail = "0" },
                    new QueryTreeRow { Name = "Heap Parameters", Detail = "0" },
                    new QueryTreeRow { Name = "Shared HoBt", Label = "HoBt", Depth = 1, Detail = "0" }]
        };

        using var measurer = new QueryTreeTextMeasurer();

        var columns = measurer.GetRowColumns(node, new SKRect(0, 0, 1000, 0), 1);

        Assert.Equal((true, true),
                     (columns.Lefts[1] < columns.Values[0],
                      columns.Values[0] - columns.Starts[0] >= measurer.NameFont.MeasureText("Heap Parameters")));
    }

    [Fact]
    public void Columns_Snap_To_A_Five_Pixel_Grid_From_The_Box_Edge_So_Columns_Of_Close_Widths_Line_Up()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "BTreeMgr",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Record", Detail = "0" },
                    new QueryTreeRow { Name = "Seek Option", Label = "Seek", Depth = 1, Detail = "0" }]
        };

        using var measurer = new QueryTreeTextMeasurer();

        var columns = measurer.GetRowColumns(node, new SKRect(3, 0, 1003, 0), 2);

        Assert.All([columns.Values[0], columns.Lefts[1], columns.Values[1]],
                   x => Assert.Equal(Math.Round((x - 3) / 10.0), (x - 3) / 10.0, 3));
    }

    [Theory]
    [InlineData("Seek")]
    [InlineData("Seek Option")]
    [InlineData("Traversal Mode")]
    [InlineData("Record")]
    [InlineData("Probe")]
    [InlineData("Buffer")]
    [InlineData("Result")]
    public void Snapping_A_Column_Never_Moves_It_Into_The_Names_Or_Labels_Before_It(string name)
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "BTreeMgr",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = name, Detail = "0" },
                    new QueryTreeRow { Name = "Slot", Label = name, Depth = 1, Detail = "0" }]
        };

        using var measurer = new QueryTreeTextMeasurer();

        var columns = measurer.GetRowColumns(node, new SKRect(0, 0, 1000, 0), 1);

        var width = measurer.NameFont.MeasureText(name) + QueryTreeTextMeasurer.RowColumnGap;

        Assert.True(columns.Values[0] - columns.Starts[0] >= width, $"Name column {columns.Values[0] - columns.Starts[0]} < {width}");

        Assert.True(columns.Lefts[1] - columns.Starts[0] >= width, $"Label column {columns.Lefts[1] - columns.Starts[0]} < {width}");
    }

    [Fact]
    public void A_Label_Column_Shares_Its_Width_With_The_Names_Beside_It_When_A_Table_Is_In_The_Column()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsExec",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Evaluation Stack", Headings = ["Status", "Type", "Value"] },
                    new QueryTreeRow { Index = "0", Name = "Push", Depth = 1 },
                    new QueryTreeRow { Name = "Instructions", Label = "Program", Depth = 1, Detail = "0" }]
        };

        using var measurer = new QueryTreeTextMeasurer();

        var columns = measurer.GetRowColumns(node, new SKRect(0, 0, 1000, 0), 1);

        Assert.Equal(columns.Values[0], columns.Lefts[1]);
    }

    [Fact]
    public void The_Fields_Of_An_Object_Boxed_In_A_Table_Row_Start_In_Its_Value_Cell_After_The_Other_Cells()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsExec",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Instructions", Headings = ["Handler", "Operand", "Stack"] },
                    new QueryTreeRow
                    {
                        Index = "0",
                        Name = "CValSSTable::EsGetData",
                        Detail = "CValSSTable",
                        Depth = 1,
                        IsBoxTitle = true,
                        Cells = [new QueryTreeCell("Push 1")]
                    },
                    new QueryTreeRow { Name = "Rowset", Detail = "RowsetWorkTableSSOptimized", Depth = 2 },
                    new QueryTreeRow { Index = "1", Name = "End", Depth = 1 }]
        };

        using var measurer = new QueryTreeTextMeasurer();

        var columns = measurer.GetRowColumns(node, new SKRect(0, 0, 1000, 0), 1);

        Assert.Equal((true, columns.Values[1]), (columns.Cells[1][0] < columns.Values[1], columns.Lefts[2]));
    }

    [Fact]
    public void The_Rows_Of_An_Object_Nested_In_A_List_Start_Beside_Its_Index_So_The_Index_Runs_Down_Beside_Them()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsExec",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Index = "0", Label = "Operand Values", Name = "CValOdsRow", Detail = "Row", Depth = 1 },
                    new QueryTreeRow { Index = "1", Name = "CValSwitch", Detail = "CValSwitch", Depth = 1, IsElementTitle = true },
                    new QueryTreeRow { Name = "Selector", Detail = "0", Depth = 2 },
                    new QueryTreeRow { Index = "0", Label = "Values", Name = "CValConstXVar", Detail = "260", Depth = 3 }]
        };

        using var measurer = new QueryTreeTextMeasurer();

        var columns = measurer.GetRowColumns(node, new SKRect(0, 0, 1000, 0), 1);

        Assert.Equal((columns.Starts[1], columns.GetIndexLine(1)), (columns.Lefts[2], columns.GetLeftLine(2)));
    }

    [Fact]
    public void A_Table_Heading_With_No_Name_Is_Never_Written_Upright()
    {
        var node = new QueryTreeNode
        {
            Id = 0,
            Name = "ODS Row",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = string.Empty, Headings = [string.Empty, "Value", "Type Id"] },
                    .. Enumerable.Range(0, 4).Select(i => new QueryTreeRow { Index = $"{i}", Name = "Id", Depth = 1 })]
        };

        Build([new(node, -1)]);

        Assert.False(node.Rows[0].IsVertical);
    }

    [Fact]
    public void A_Link_Leaving_A_Container_Keeps_Eight_Pixels_Clear_Of_It_Once_Outside()
    {
        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var iterator = new QueryTreeNode
        {
            Id = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Rowset" }]
        };

        var scene = Build([Item(0, -1), new(profile, 0), new(iterator, 1, IsOwned: true), Item(3, 0)],
                          links: [new(2, 0, 3)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        var (left, top) = (container.X - 7.5, container.Y - 7.5);

        var (right, bottom) = (container.X + container.Width + 7.5, container.Y + container.Height + 7.5);

        var lines = scene.Connections.Single(c => c.Source == 2 && c.Target == 3).Lines;

        Assert.DoesNotContain(lines.Skip(1), l => Math.Max(l.X1, l.X2) > left
                                                  && Math.Min(l.X1, l.X2) < right
                                                  && Math.Max(l.Y1, l.Y2) > top
                                                  && Math.Min(l.Y1, l.Y2) < bottom);
    }

    [Fact]
    public void A_Link_Into_A_Container_Keeps_Eight_Pixels_From_The_Boxes_It_Passes_On_Its_Way_In()
    {
        var iterator = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rowset" }, new QueryTreeRow { Name = "Range Enumerator" }]
        };

        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode { Id = 2, Name = "IndexDataSetSession", Detail = string.Empty, Container = 1 };

        var enumerator = new QueryTreeNode
        {
            Id = 3,
            Name = "CRangeEnumeratorSingle",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Executor" }, new QueryTreeRow { Name = "Range Interval" }]
        };

        var range = new QueryTreeNode
        {
            Id = 4,
            Name = "CValSetRange",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rowset" }]
        };

        var scene = Build([new(iterator, -1),
                           new(rowset, 0, 0),
                           new(session, 1, 0, IsOwned: true, IsRight: true),
                           new(enumerator, 0, 1, IsOwned: true),
                           new(range, 3, 0, IsOwned: true)],
                          links: [new(4, 0, 1)],
                          direction: GraphDirection.LeftRight);

        var (left, top) = (session.X - 7.5, session.Y - 7.5);

        var (right, bottom) = (session.X + session.Width + 7.5, session.Y + session.Height + 7.5);

        var lines = scene.Connections.Single(c => c.Source == 4 && c.Target == 1).Lines;

        Assert.DoesNotContain(lines, l => Math.Max(l.X1, l.X2) > left
                                          && Math.Min(l.X1, l.X2) < right
                                          && Math.Max(l.Y1, l.Y2) > top
                                          && Math.Min(l.Y1, l.Y2) < bottom);
    }

    [Fact]
    public void A_Node_In_A_Container_Sits_Under_Its_Iterator_Even_With_A_Tall_Branch_Beside_It()
    {
        var iterator = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanTableScanNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Rowset" }, new QueryTreeRow { Name = "Prefetch Buffer" }]
        };

        var buffer = new QueryTreeNode { Id = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        Build([Item(0, -1),
               new(iterator, 0),
               new(buffer, 1, 1, IsOwned: true),
               new(Node(3), 1, 0),
               Item(4, 3),
               Item(5, 3),
               Item(6, 3)],
              direction: GraphDirection.LeftRight);

        Assert.Equal(iterator.Y + iterator.Height + RowGap, buffer.Y);
    }

    [Fact]
    public void A_Node_Below_A_Container_Keeps_Eight_Pixels_From_It()
    {
        var iterator = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Range Enumerator" }, new QueryTreeRow { Name = "Prefetch Buffer" }]
        };

        var buffer = new QueryTreeNode { Id = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        var enumerator = Node(3);

        var scene = Build([Item(0, -1),
                           new(iterator, 0),
                           new(buffer, 1, 1, IsOwned: true),
                           new(enumerator, 1, 0, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.True(enumerator.Y - (container.Y + container.Height) >= 8);
    }

    [Fact]
    public void A_Box_On_The_Right_Outside_Its_Owners_Container_Sits_Beyond_A_Lane_That_Passes_Its_Owner()
    {
        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode
        {
            Id = 2,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "B-Tree Manager" }, new QueryTreeRow { Name = "Row Scanner" }]
        };

        var scanner = new QueryTreeNode
        {
            Id = 3,
            Name = "IndexRowScanner",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Root Page" }, new QueryTreeRow { Name = "Buffer" }]
        };

        var manager = new QueryTreeNode
        {
            Id = 4,
            Name = "BTreeMgr",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Record" }]
        };

        var buffer = new QueryTreeNode { Id = 5, Name = "BUF", Detail = string.Empty };

        var scene = Build([new(rowset, -1),
                           new(session, 1, 0, IsOwned: true, IsRight: true),
                           new(manager, 2, 0, IsOwned: true, IsRight: true),
                           new(scanner, 2, 1, IsOwned: true, IsRight: true),
                           new(buffer, 3, 1, BoxPosition: GraphBoxPosition.Right)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        var lane = scene.Connections.Single(c => c.Target == manager.Id).Lines.Max(l => Math.Max(l.X1, l.X2));

        Assert.Equal((true, true, true),
                     (manager.Y > scanner.Y,
                      lane > scanner.X + scanner.Width && lane < buffer.X,
                      buffer.X >= container.X + container.Width));
    }

    [Fact]
    public void A_Box_On_The_Right_Outside_Its_Owners_Container_Sits_Right_Of_The_Container_And_Is_Linked_From_Its_Owner_Row()
    {
        var rowset = new QueryTreeNode
        {
            Id = 1,
            Name = "RowsetNewSS",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Data Set Session" }]
        };

        var session = new QueryTreeNode
        {
            Id = 2,
            Name = "IndexDataSetSession",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Row Scanner" }]
        };

        var scanner = new QueryTreeNode
        {
            Id = 3,
            Name = "IndexRowScanner",
            Detail = string.Empty,
            Container = 1,
            Rows = [new QueryTreeRow { Name = "Root Page" }, new QueryTreeRow { Name = "Buffer" }]
        };

        var buffer = new QueryTreeNode { Id = 5, Name = "BUF", Detail = string.Empty };

        var scene = Build([new(rowset, -1),
                           new(session, 1, 0, IsOwned: true, IsRight: true),
                           new(scanner, 2, 0, IsOwned: true, IsRight: true),
                           new(buffer, 3, 1, BoxPosition: GraphBoxPosition.Right)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal((true, true),
                     (buffer.X >= container.X + container.Width,
                      scene.Connections.Exists(c => c is { Source: 3, Row: 1, Target: 5 })));
    }

    [Fact]
    public void A_Container_Beside_Its_Parent_Keeps_Eight_Pixels_From_The_Line_Into_It()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQueryScan",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Root Iterator" }]
        };

        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var iterator = new QueryTreeNode { Id = 2, Name = "CQScanTopNew", Detail = string.Empty, Container = 1 };

        var scene = Build([new(owner, -1), new(profile, 0, 0), new(iterator, 1, IsOwned: true)],
                          direction: GraphDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Target == 1).Lines;

        var container = scene.Containers.Single();

        Assert.DoesNotContain(lines, l => Math.Abs(l.X1 - l.X2) < 0.5 && container.X - l.X1 < 8);
    }

    [Fact]
    public void A_Link_From_Outside_A_Container_Keeps_Clear_Of_It()
    {
        var profile = new QueryTreeNode { Id = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var iterator = new QueryTreeNode { Id = 2, Name = "CQScanRangeNew", Detail = string.Empty, Container = 1 };

        var scene = Build([Item(0, -1), new(profile, 0), new(iterator, 1), Item(3, 2), Item(4, 0)],
                          links: [new(3, -1, 4)],
                          direction: GraphDirection.LeftRight);

        var container = scene.Containers.Single();

        var (left, top) = (container.X - 5, container.Y - 5);

        var (right, bottom) = (container.X + container.Width + 5, container.Y + container.Height + 5);

        var lines = scene.Connections.Single(c => c.Source == 3 && c.Target == 4).Lines;

        Assert.DoesNotContain(lines, l => Math.Max(l.X1, l.X2) > left
                                          && Math.Min(l.X1, l.X2) < right
                                          && Math.Max(l.Y1, l.Y2) > top
                                          && Math.Min(l.Y1, l.Y2) < bottom);
    }

    [Fact]
    public void Owned_Inputs_Sit_In_The_Order_Of_What_They_Link_To()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Inputs" },
                    new QueryTreeRow { Name = "Build Input Values" },
                    new QueryTreeRow { Name = "Probe Input Values" }]
        };

        var (build, probe) = (Node(3), Node(4));

        var scene = Build([new(owner, -1),
                           new(Node(1), 0, 0),
                           new(Node(2), 0, 0),
                           new(build, 0, 1, IsOwned: true),
                           new(probe, 0, 2, IsOwned: true)],
                          links: [new(3, -1, 1), new(4, -1, 2)],
                          direction: GraphDirection.LeftRight);

        Assert.Equal((true, true), (scene.Nodes[1].Y < scene.Nodes[2].Y, build.Y < probe.Y));
    }

    [Fact]
    public void A_Link_From_An_Owned_Node_Leaves_Its_Right_Side()
    {
        var parent = new QueryTreeNode
        {
            Id = 1,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Prefetch Buffer" }]
        };

        var owned = Node(2);

        var scene = Build([Item(0, -1), new(parent, 0), new(owned, 1, 0, IsOwned: true)],
                          links: [new(2, -1, 0)],
                          direction: GraphDirection.LeftRight);

        var path = scene.Connections.Single(c => c.Source == 2 && c.Target == 0).Lines;

        Assert.Equal(owned.X + owned.Width, path[0].X1);
    }

    [Fact]
    public void A_Dotted_Link_Leaves_The_Bottom_Of_Its_Node_And_Is_Dotted_All_The_Way()
    {
        var scene = Build([Item(0, -1), Item(1, -1)], links: [new(1, -1, 0, true)]);

        var (target, source) = (scene.Nodes[0], scene.Nodes[1]);

        var path = scene.Connections.Single(c => c.Source == 1).Lines;

        Assert.Equal((true, source.Y + source.Height, true),
                     (target.X < source.X, path[0].Y1, path.All(l => l.IsDotted)));
    }

    [Fact]
    public void A_Labelled_Link_Puts_Its_Label_Beside_Its_Line_Clear_Of_The_Nodes()
    {
        var scene = Build([Item(0, -1), Item(1, -1)], links: [new(1, -1, 0, true, "Direct Select")]);

        var label = scene.Labels.Single();

        bool IsOverlapping(QueryTreeNode node)
            => label.X < node.X + node.Width
               && label.X + label.Width > node.X
               && label.Y < node.Y + node.Height
               && label.Y + label.Height > node.Y;

        bool IsBeside(GraphLine line)
            => line.X1 == line.X2
                ? Math.Min(Math.Abs(label.X - line.X1), Math.Abs(label.X + label.Width - line.X1)) <= 6
                  && Math.Max(line.Y1, line.Y2) > label.Y
                  && Math.Min(line.Y1, line.Y2) < label.Y + label.Height
                : Math.Min(Math.Abs(label.Y - line.Y1), Math.Abs(label.Y + label.Height - line.Y1)) <= 6
                  && Math.Max(line.X1, line.X2) > label.X
                  && Math.Min(line.X1, line.X2) < label.X + label.Width;

        Assert.Equal(("Direct Select", false, true),
                     (label.Text, scene.Nodes.Any(IsOverlapping), scene.Connections.Single(c => c.Source == 1).Lines.Any(IsBeside)));
    }

    [Fact]
    public void The_Line_From_An_Output_Row_Is_An_Output()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "0", Detail = "GetData" },
                    new QueryTreeRow { Name = "1", Detail = "SetMultData", IsOutput = true }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 0), new(Node(2), 0, 1)]);

        Assert.Equal([false, true], scene.Connections.OrderBy(c => c.Row).Select(c => c.IsOutput));
    }

    [Fact]
    public void The_Line_From_A_Copy_Row_Is_A_Copy_Whether_It_Leads_To_A_Child_Or_Through_A_Link()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CValSetRange",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Expression" },
                    new QueryTreeRow { Name = "Rowset", Detail = "RowsetNewSS", IsCopy = true }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 0), new(Node(2), 0, 1), new(Node(3), -1)], links: [new(0, 1, 3)]);

        Assert.Equal([(1L, false), (2L, true), (3L, true)],
                     scene.Connections.Where(c => c.Source == 0).Select(c => (c.Target, c.IsCopy)).OrderBy(c => c.Target));
    }

    [Fact]
    public void With_Data_An_Owned_Child_Is_Entered_By_A_Drop_Long_Enough_For_An_Arrow_And_A_Lead_In()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Rowset" }, new QueryTreeRow { Name = "Prefetch Buffer" }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 1, IsOwned: true), new(Node(2), 0, 0)],
                          direction: GraphDirection.LeftRight,
                          lineage: Flowing(2, 1));

        var drop = scene.Connections.Single(c => c.Target == 1).Lines[^1];

        Assert.Equal(12, drop.Y2 - drop.Y1);
    }

    [Fact]
    public void With_Data_A_Side_Child_Is_Entered_By_A_Branch_Long_Enough_For_An_Arrow_And_A_Lead_In()
    {
        var owner = new QueryTreeNode
        {
            Id = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Build" }, new QueryTreeRow { Name = "Probe" }]
        };

        var scene = Build([new(owner, -1), new(Node(1), 0, 1), new(Node(2), 0, 1)],
                          direction: GraphDirection.LeftRight,
                          lineage: Flowing(1, 2));

        Assert.All(scene.Connections, c => Assert.True(c.Lines[^1].X2 - c.Lines[^1].X1 >= 12));
    }

    private static QueryTreeLineage Flowing(long from, long to)
        => new(new Dictionary<long, IReadOnlyList<long>> { [to] = [from] }, new Dictionary<long, IReadOnlyList<long>>());

    private static double GetRowMiddle(QueryTreeNode node, int row)
        => GraphGeometry.GetRowMiddle(QueryTreeLayout.CreateGraphNode(node), row);

    private static double GetTitleMiddle(QueryTreeNode node) => GraphGeometry.GetTitleMiddle(QueryTreeLayout.CreateGraphNode(node));

    private static QueryTreeLayoutItem Item(int node, int parent) => new(Node(node), parent);

    private static QueryTreeNode Node(int node) => new() { Id = node, Name = $"Node {node}", Detail = string.Empty };

    private static QueryTreeLayoutItem OutputItem(int node)
        => new(new QueryTreeNode { Id = node, Name = "TDS Buffer", Detail = string.Empty, IsPinned = true }, -1);

    private static QueryTreeLayoutItem StageItem(int node, int parent)
        => new(new QueryTreeNode { Id = node, Name = $"Stage {node}", Detail = string.Empty, IsStage = true }, parent);

    private static TraceTreeRecordWatch GetRecordWatch() => new(0x1000, 0, new MemoryField("Record", 0x10, 8), null, []);
}
