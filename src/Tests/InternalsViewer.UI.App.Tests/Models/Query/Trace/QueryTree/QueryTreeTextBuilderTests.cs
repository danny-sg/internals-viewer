using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.Models.Query.Trace.QueryTree;

public class QueryTreeTextBuilderTests
{
    [Fact]
    public void A_Child_Hangs_Under_The_Row_That_Points_To_It()
    {
        var scene = Scene([Node(1, "A", Row("m_pLeft", "0x10"), Row("m_pRight", "0x20")), Node(2, "B", Row("m_x", "1")), Node(3, "C")],
                          [new QueryTreeEdge(1, 0, 2), new QueryTreeEdge(1, 1, 3)]);

        Assert.Equal(Text("A",
                          "|- m_pLeft | 0x10",
                          "|  |- B",
                          "|     |- m_x | 1",
                          "|- m_pRight | 0x20",
                          "   |- C"),
                     new QueryTreeTextBuilder(scene).GetText());
    }

    [Fact]
    public void Rows_Line_Up_Only_Until_A_Row_With_A_Branch()
    {
        var range = Node(1,
                         "CQScanRangeNew",
                         Row("Current Range", "0"),
                         Row("Range Is Set", "Yes"),
                         Row("Rowset", "RowsetNewSS"),
                         Row("Range Enumerator", "Enumerator"));

        var scene = Scene([range, Node(2, "RowsetNewSS"), Node(3, "Enumerator")],
                          [new QueryTreeEdge(1, 2, 2), new QueryTreeEdge(1, 3, 3)]);

        Assert.Equal(Text("CQScanRangeNew",
                          "|- Current Range | 0",
                          "|- Range Is Set  | Yes",
                          "|- Rowset        | RowsetNewSS",
                          "|  |- RowsetNewSS",
                          "|- Range Enumerator | Enumerator",
                          "   |- Enumerator"),
                     new QueryTreeTextBuilder(scene).GetText());
    }

    [Fact]
    public void Nested_Rows_Branch_From_The_Row_They_Belong_To()
    {
        var node = Node(1,
                        "A",
                        Row("m_object", "CFoo"),
                        new QueryTreeRow { Name = "a", Detail = "1", Depth = 1 },
                        new QueryTreeRow { Name = "bb", Detail = "2", Depth = 1 },
                        Row("m_z", "3"));

        Assert.Equal(Text("A",
                          "|- m_object | CFoo",
                          "|  |- a  | 1",
                          "|  |- bb | 2",
                          "|- m_z | 3"),
                     new QueryTreeTextBuilder(Scene([node], [])).GetText());
    }

    [Fact]
    public void A_Node_Attached_To_The_Header_Follows_The_Rows()
    {
        var scene = Scene([Node(1, "A", Row("m_x", "1")), Node(2, "B"), Node(3, "C")],
                          [new QueryTreeEdge(1, -1, 2), new QueryTreeEdge(1, -1, 3)]);

        Assert.Equal(Text("A", "|- m_x | 1", "|- B", "|- C"), new QueryTreeTextBuilder(scene).GetText());
    }

    [Fact]
    public void A_Link_Refers_To_Its_Target_By_A_Number_The_Target_Carries()
    {
        var scene = Scene([Node(1, "A", Row("m_pLeft", "x"), Row("m_pRight", "y")), Node(2, "B", Row("m_pNext", "z")), Node(3, "C")],
                          [new QueryTreeEdge(1, 0, 2), new QueryTreeEdge(1, 1, 3)],
                          [new QueryTreeEdge(2, 0, 3), new QueryTreeEdge(2, -1, 3, "Fills")]);

        Assert.Equal(Text("A",
                          "|- m_pLeft | x",
                          "|  |- B -> [1] (Fills)",
                          "|     |- m_pNext | z -> [1]",
                          "|- m_pRight | y",
                          "   |- [1] C"),
                     new QueryTreeTextBuilder(scene).GetText());
    }

    [Fact]
    public void A_Node_Copies_Its_Own_Branch_And_Names_A_Link_Target_Outside_It()
    {
        var scene = Scene([Node(1, "A", Row("m_pLeft", "x"), Row("m_pRight", "y")), Node(2, "B", Row("m_pNext", "z")), Node(3, "C")],
                          [new QueryTreeEdge(1, 0, 2), new QueryTreeEdge(1, 1, 3)],
                          [new QueryTreeEdge(2, 0, 3)]);

        Assert.Equal(Text("B", "|- m_pNext | z -> C"), new QueryTreeTextBuilder(scene).GetText(scene.Nodes[1]));
    }

    [Fact]
    public void An_Operator_Copies_The_Nodes_In_Its_Panel_And_Only_Names_A_Child_Operator()
    {
        var operatorNode = Node(1, "A", Row("m_pData", "x"), Row("m_pChild", "y"));

        var data = Node(2, "B");

        var child = Node(3, "C", Row("m_x", "1"));

        var output = Node(4, "D");

        operatorNode.Container = data.Container = output.Container = 1;

        child.Container = 3;

        var scene = Scene([operatorNode, data, child, output],
                          [new QueryTreeEdge(1, 0, 2), new QueryTreeEdge(1, 1, 3), new QueryTreeEdge(3, 0, 4)]);

        var container = new QueryTreeContainer(1, 0, 0, 0, 0, null, null, null, null);

        Assert.Equal(Text("A",
                          "|- m_pData | x",
                          "|  |- B",
                          "|- m_pChild | y",
                          "   |- C",
                          string.Empty,
                          "D"),
                     new QueryTreeTextBuilder(scene).GetText(container));
    }

    [Fact]
    public void Separate_Trees_Are_Copied_One_After_Another()
    {
        var scene = Scene([Node(1, "A"), Node(2, "B")], []);

        Assert.Equal(Text("A", string.Empty, "B"), new QueryTreeTextBuilder(scene).GetText());
    }

    [Fact]
    public void Hidden_Values_Are_Left_Out_Of_The_Copy()
    {
        var data = new QueryTreeRow { Name = "m_value", Detail = "5", IsData = true };

        var node = Node(1, "A", data, Row("m_count", "6"));

        var scene = new QueryTreeScene([node], [], [], [], 0, 0, -1) { ValuesHidden = new HashSet<long> { 1 } };

        var text = new QueryTreeTextBuilder(scene);

        Assert.Equal((Text("A", "|- m_value", "|- m_count | 6"), null, "m_value"),
                     (text.GetText(), text.GetValue(node, data), text.GetRowText(node, data)));
    }

    [Fact]
    public void A_Row_Copies_As_Label_And_Value()
    {
        var field = Row("m_pLeft", "0x10");

        var value = new QueryTreeRow { Name = string.Empty, Detail = "42", IsValue = true };

        var named = new QueryTreeRow { Name = "3 Items", Detail = "3 Items" };

        var node = Node(1, "A", field, value, named);

        var text = new QueryTreeTextBuilder(Scene([node], []));

        Assert.Equal(("m_pLeft | 0x10", "42", "3 Items", "0x10"),
                     (text.GetRowText(node, field),
                      text.GetRowText(node, value),
                      text.GetRowText(node, named),
                      text.GetValue(node, field)));
    }

    [Fact]
    public void A_Table_Lines_Up_Its_Headings_And_Cells()
    {
        var node = Node(1,
                        "A",
                        new QueryTreeRow { Name = "Columns", Headings = ["Name", "Type", "Size"] },
                        new QueryTreeRow { Index = "0", Name = "a", Detail = "int", Depth = 1, Cells = [new QueryTreeCell("4")] },
                        new QueryTreeRow { Index = "1", Name = "bb", Detail = "varchar", Depth = 1, Cells = [new QueryTreeCell("10")] });

        Assert.Equal(Text("Columns",
                          "|-   Name | Type    | Size",
                          "|- 0 a    | int     | 4",
                          "|- 1 bb   | varchar | 10"),
                     new QueryTreeTextBuilder(Scene([node], [])).GetRowsText(node, 0, 3));
    }

    [Fact]
    public void A_List_Label_Takes_Its_Own_Line_With_The_Field_Offset()
    {
        var node = Node(1,
                        "A",
                        new QueryTreeRow { Index = "0", Label = "Children", Name = "X", Detail = "CQScanA", Depth = 1, Offset = 0x18 },
                        new QueryTreeRow { Index = "1", Name = "Y", Detail = "CQScanB", Depth = 1 });

        Assert.Equal(Text("+0x18 Children",
                          "|- 0 X | CQScanA",
                          "|- 1 Y | CQScanB"),
                     new QueryTreeTextBuilder(Scene([node], [])).GetRowsText(node, 0, 2));
    }

    [Fact]
    public void The_Label_Of_An_Object_With_No_Title_Row_Takes_Its_Own_Line_Above_The_Label_Of_Its_First_Row()
    {
        var node = Node(1,
                        "A",
                        new QueryTreeRow
                        {
                            Label = "Buffer",
                            Name = "Page",
                            Detail = "1:18976",
                            Depth = 2,
                            OuterLabels = [new QueryTreeOuterLabel("Page Handle")]
                        },
                        new QueryTreeRow { Name = "Latch State", Detail = "Shared", Depth = 2 });

        Assert.Equal(Text("Page Handle",
                          "|- Buffer",
                          "   |- Page        | 1:18976",
                          "   |- Latch State | Shared"),
                     new QueryTreeTextBuilder(Scene([node], [])).GetRowsText(node, 0, 2));
    }

    [Fact]
    public void A_Laid_Out_Scene_Keeps_The_Tree_And_Links_For_The_Copy()
    {
        List<QueryTreeLayoutItem> items =
        [
            new(Node(1, "A", Row("m_pChild", "x")), -1),
            new(Node(2, "B", Row("m_pBack", "y")), 1, 0)
        ];

        var scene = QueryTreeLayout.Build(items, -1, [new QueryTreeLink(2, 0, 1)]);

        Assert.Equal(Text("[1] A",
                          "|- m_pChild | x",
                          "   |- B",
                          "      |- m_pBack | y -> [1]"),
                     new QueryTreeTextBuilder(scene).GetText());
    }

    private static string Text(params string[] lines) => string.Join(Environment.NewLine, lines);

    private static QueryTreeRow Row(string name, string detail) => new() { Name = name, Detail = detail };

    private static QueryTreeNode Node(long id, string name, params QueryTreeRow[] rows)
        => new() { Id = id, Name = name, Detail = string.Empty, Rows = rows };

    private static QueryTreeScene Scene(List<QueryTreeNode> nodes, List<QueryTreeEdge> branches, List<QueryTreeEdge>? links = null)
        => new(nodes, [], [], [], 0, 0, -1) { Branches = branches, Links = links ?? [] };
}
