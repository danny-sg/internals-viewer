using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeRowPlanTests
{
    private const TraceCompileNodeType Box = TraceCompileNodeType.LinkedObject;

    private const TraceCompileNodeType Embedded = TraceCompileNodeType.EmbeddedObject;

    [Fact]
    public void Properties_Come_Before_The_Fields_And_A_Field_Leads_From_Its_Row()
    {
        var plan = Build(Node(1, -1, Box, "CXteTop") with { Properties = [new TraceCompileProperty("Node Id", "0")] },
                         Node(2, 1, Box, "CBndOutputs", "Output Columns"));

        Assert.Equal(("|Node Id|0|0; |Output Columns|CBndOutputs|0", 1), (Describe(plan, 1), plan.Anchors[2]));
    }

    [Fact]
    public void A_Field_With_Several_Boxes_Lists_Them_As_Indexed_Rows_Each_Leading_To_Its_Box()
    {
        var plan = Build(Node(1, -1, Box, "CXteTop"),
                         Node(3, 1, Box, "CXteRange", "Inputs", 1),
                         Node(2, 1, Box, "CXteTableScan", "Inputs", 0));

        Assert.Equal(("0|CXteTableScan||1; 1|CXteRange||1", "Inputs,", 0, 1),
                     (Describe(plan, 1), string.Join(",", plan.Rows[1].Select(r => r.Label)), plan.Anchors[2], plan.Anchors[3]));
    }

    [Fact]
    public void A_Name_Only_Field_Shows_Its_Name_Across_The_Box_And_Leads_To_The_Program()
    {
        var plan = Build(Node(1, -1, Box, "CEsExec"),
                         Node(2, 1, TraceCompileNodeType.CompiledExpression, "CEsCompFull", "Program") with
                         {
                             IsNameOnly = true,
                             IsOwned = true
                         });

        var row = plan.Rows[1].Single();

        Assert.Equal((true, true, 0), (row.IsNameOnly, row.IsExpression, plan.Anchors[2]));
    }

    [Fact]
    public void Several_Links_From_One_Field_Are_Listed_As_Indexed_Rows()
    {
        var plan = Build(Node(1, -1, Box, "CEsExec") with
                         {
                             Links = [5, 6],
                             LinkFields = new Dictionary<long, string> { [5] = "Inputs", [6] = "Inputs" }
                         },
                         Node(5, -1, Box, "CValSSTable"),
                         Node(6, -1, Box, "CValEsConstXVar"));

        Assert.Equal(("0|CValSSTable||1; 1|CValEsConstXVar||1", "Inputs,", 0, 1),
                     (Describe(plan, 1),
                      string.Join(",", plan.Rows[1].Select(r => r.Label)),
                      plan.LinkAnchors[(1, 5)],
                      plan.LinkAnchors[(1, 6)]));
    }

    [Fact]
    public void A_Link_Shows_The_Title_Of_What_It_Leads_To()
    {
        var plan = Build(Node(1, -1, Box, "CEsExec") with { Links = [5], LinkFields = new Dictionary<long, string> { [5] = "Program" } },
                         Node(5, -1, Box, "CEsComp"));

        Assert.Equal(("|Program|CEsComp|0", 0), (Describe(plan, 1), plan.LinkAnchors[(1, 5)]));
    }

    [Fact]
    public void A_Link_Into_A_Slot_Shows_The_Value_It_Reads()
    {
        var plan = Build(Node(1, -1, Box, "CValConstXVar") with
                         {
                             Links = [5],
                             LinkFields = new Dictionary<long, string> { [5] = "Value" },
                             LinkValues = new Dictionary<string, string> { ["Value"] = "42" }
                         },
                         Node(5, -1, Box, "Prefetch Buffer"));

        Assert.Equal("|Value|42|0", Describe(plan, 1));
    }

    [Fact]
    public void A_List_Shows_Its_Items_As_Indexed_Rows()
    {
        var plan = Build(Node(1, -1, Box, "CBndOutputs") with { IsList = true },
                         Node(2, 1, Box, "CValRefSS", "Columns", 0),
                         Node(3, 1, Box, "CValRefSS", "Columns", 1));

        Assert.Equal(("0|CValRefSS||0; 1|CValRefSS||0", 0, 1), (Describe(plan, 1), plan.Anchors[2], plan.Anchors[3]));
    }

    [Fact]
    public void A_Wrapped_Iterator_Shows_Its_Own_Fields_Beneath_Its_Row()
    {
        var plan = Build(Node(1, -1, Box, "CQScanProfileNew"),
                         Node(2, 1, Embedded, "CQScanTopNew", "Iterator") with { IsNested = true },
                         Node(3, 2, Box, "CQScanProfileNew", "Inputs", 0),
                         Node(4, 2, Box, "CEsExec", "Top Count Expression"));

        Assert.Equal(("|Iterator|CQScanTopNew|0; |Inputs|CQScanProfileNew|1; |Top Count Expression|CEsExec|1", 1, 2),
                     (Describe(plan, 1), plan.Anchors[3], plan.Anchors[4]));
    }

    [Fact]
    public void A_Wrapped_Iterator_Lists_Its_Properties_Before_Its_Fields()
    {
        var plan = Build(Node(1, -1, Box, "CQScanProfileNew"),
                         Node(2, 1, Embedded, "CQScanTopNew", "Iterator") with
                         {
                             IsNested = true,
                             Properties = [new TraceCompileProperty("Top Count", "100")]
                         },
                         Node(3, 2, Box, "CQScanProfileNew", "Inputs", 0));

        Assert.Equal("|Iterator|CQScanTopNew|0; |Top Count|100|1; |Inputs|CQScanProfileNew|1", Describe(plan, 1));
    }

    [Fact]
    public void A_Nested_List_Carries_Its_Headings_On_The_Row_That_Names_It()
    {
        var plan = Build(Node(1, -1, Box, "CEsComp"),
                         Node(2, 1, Embedded, "GetDataFromXvar", "Instructions", 0) with { Headings = ["Handler", "Operand"] },
                         Node(3, 1, Embedded, "End", "Instructions", 1) with { Headings = ["Handler", "Operand"] });

        Assert.Equal(("|Instructions||0; 0|GetDataFromXvar||1; 1|End||1", "Handler,Operand"),
                     (Describe(plan, 1), string.Join(",", plan.Rows[1][0].Headings)));
    }

    [Fact]
    public void A_Wrapped_Object_Has_No_Row_And_Hangs_From_The_Header()
    {
        var plan = Build(Node(1, -1, Box, "CQScanProfileNew"), Node(2, 1, Box, "CQScanTopNew", "Inputs", 0) with { IsWrapped = true });

        Assert.Equal((0, -1), (plan.Rows[1].Count, plan.Anchors[2]));
    }

    [Fact]
    public void A_Field_That_Leads_Into_The_Container_Comes_Last()
    {
        var plan = Build(Node(1, -1, Box, "CQScanRangeNew") with { Container = 1 },
                         Node(2, 1, Box, "Prefetch Buffer", "Prefetch Buffer") with { Container = 1 },
                         Node(3, 1, Box, "AccBindings", "Row Bindings"));

        Assert.Equal("|Row Bindings|AccBindings|0; |Prefetch Buffer|Prefetch Buffer|0", Describe(plan, 1));
    }

    [Fact]
    public void A_List_Of_Iterators_Names_Each_Operator_And_Marks_Data_Values()
    {
        TraceCompileSnapshotNode[] nodes =
        [
            Node(1, -1, Box, "CQScanHash"),
            Node(2, 1, TraceCompileNodeType.Iterator, "CQScanProfileNew", "Inputs", 0),
            Node(3, 1, TraceCompileNodeType.Iterator, "CQScanProfileNew", "Inputs", 1),
            Node(4, 1, Box, "CValConstXVar", "Build Input Values", 0) with { Detail = "18", Value = "18", IsData = true },
            Node(5, 1, Box, "CValSSTable", "Build Input Values", 1) with { Detail = "Operand 1" }
        ];

        var plan = CompilationTreeRowPlan.Build(nodes,
                                                (n, depth, _, name) => new CompilationTreeRow { Name = name ?? n.Title, Depth = depth },
                                                n => n.Key == 2 ? "Clustered Index Seek" : n.Key == 3 ? "Index Seek" : null);

        Assert.Equal("Inputs|0|Clustered Index Seek|False; |1|Index Seek|False; Build Input Values|0|18|True; |1|Operand 1|False",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Label}|{r.Index}|{r.Detail}|{r.IsData}")));
    }

    [Fact]
    public void Each_Row_Knows_The_Node_It_Shows()
    {
        var plan = Build(Node(1, -1, Box, "CQScanHash") with { Properties = [new TraceCompileProperty("Value", "40", true)] },
                         Node(2, 1, Box, "CValConstXVar", "Build Input Values", 0),
                         Node(3, 1, Box, "CValSSTable", "Build Input Values", 1));

        Assert.Equal("1; 2; 3", string.Join("; ", plan.Rows[1].Select(r => r.Node)));
    }

    [Fact]
    public void A_Data_Property_Is_A_Data_Row()
    {
        var plan = Build(Node(1, -1, Box, "CValHashSwitch") with { Properties = [new TraceCompileProperty("Value", "40", true)] });

        Assert.Equal(("Value", "40", true), (plan.Rows[1][0].Name, plan.Rows[1][0].Detail, plan.Rows[1][0].IsData));
    }

    [Fact]
    public void A_Held_Value_Is_Marked_Apart_From_A_Value_That_Refers_To_It()
    {
        TraceCompileSnapshotNode[] nodes =
        [
            Node(1, -1, Box, "CQScanHash"),
            Node(2, 1, Box, "CValConstXVar", "Build Input Values", 0) with { Detail = "18", Value = "18", IsData = true, IsHeld = true },
            Node(3, 1, Box, "CValSSTable", "Build Input Values", 1) with { Detail = "20", Value = "20", IsData = true },
            Node(4, -1, Box, "CValHashCachedSwitch") with
            {
                Properties = [new TraceCompileProperty("Value", "40", true, true), new TraceCompileProperty("Read", "40", true)]
            }
        ];

        var plan = CompilationTreeRowPlan.Build(nodes,
                                                (n, depth, _, name) => new CompilationTreeRow { Name = name ?? n.Title, Depth = depth });

        Assert.Equal(("18|True|True; 20|True|False", "40|True|True; 40|True|False"),
                     (string.Join("; ", plan.Rows[1].Select(r => $"{r.Detail}|{r.IsData}|{r.IsHeld}")),
                      string.Join("; ", plan.Rows[4].Select(r => $"{r.Detail}|{r.IsData}|{r.IsHeld}"))));
    }

    [Fact]
    public void A_Link_Row_That_Shows_The_Value_It_Leads_To_Is_Data()
    {
        var plan = Build(Node(1, -1, Box, "CValConstXVar") with
                         {
                             Links = [5],
                             LinkFields = new Dictionary<long, string> { [5] = "Value" },
                             LinkValues = new Dictionary<string, string> { ["Value"] = "Clustered table row 50" }
                         },
                         Node(5, -1, Box, "Prefetch Buffer"));

        Assert.Equal(("Clustered table row 50", true), (plan.Rows[1][0].Detail, plan.Rows[1][0].IsData));
    }

    [Fact]
    public void A_List_Without_Headings_Labels_Its_First_Row_In_Place_Of_A_Heading_Row()
    {
        var plan = Build(Node(1, -1, Box, "CHashWorkfilePartitionInstance"),
                         Node(2, 1, Embedded, "0x1000", "Workfile Pages", 0),
                         Node(3, 1, Embedded, "0x3000", "Workfile Pages", 1));

        Assert.Equal("Workfile Pages|0|0x1000|1; |1|0x3000|1",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Label}|{r.Index}|{r.Name}|{r.Depth}")));
    }

    [Fact]
    public void A_Collapsed_List_Keeps_One_Labelled_Row_And_Its_Toggle_Names_The_List()
    {
        (long Owner, string Field)? toggled = null;

        TraceCompileSnapshotNode[] nodes =
        [
            Node(1, -1, Box, "CHashWorkfilePartitionInstance"),
            Node(2, 1, Embedded, "0x1000", "Bitmap Pages", 0) with { IsCollapsed = true },
            Node(3, 1, Embedded, "0x1400", "Bitmap Pages", 1) with { IsCollapsed = true }
        ];

        var plan = CompilationTreeRowPlan.Build(nodes,
                                                (n, depth, index, name) => new CompilationTreeRow { Name = name ?? n.Title, Depth = depth },
                                                toggleList: (owner, field) => toggled = (owner, field));

        plan.Rows[1][0].ToggleList?.Invoke();

        Assert.Equal((1, "Bitmap Pages", true, (1L, "Bitmap Pages"), "2 Pages", true),
                     (plan.Rows[1].Count,
                      plan.Rows[1][0].Label,
                      plan.Rows[1][0].IsListCollapsed,
                      toggled,
                      plan.Rows[1][0].Name,
                      plan.Rows[1][0].IsNameOnly));
    }

    [Theory]
    [InlineData("Workfile Pages", 2, "2 Pages")]
    [InlineData("Bucket Pages", 1, "1 Page")]
    [InlineData("Entries", 1, "1 Entry")]
    [InlineData("Instructions", 0, "0 Instructions")]
    public void A_Collapsed_List_Counts_Its_Items_In_The_Last_Word_Of_Its_Field(string field, int count, string expected)
        => Assert.Equal(expected, CompilationTreeRowPlan.GetCountText(field, count));

    [Fact]
    public void A_Toggled_List_Opens_Against_Its_Default()
    {
        TraceCompileSnapshotNode[] nodes =
        [
            Node(1, -1, Box, "CHashWorkfilePartitionInstance"),
            Node(2, 1, Embedded, "0x1000", "Bitmap Pages", 0) with { IsCollapsed = true },
            Node(3, 1, Embedded, "0x1400", "Bitmap Pages", 1) with { IsCollapsed = true }
        ];

        var plan = CompilationTreeRowPlan.Build(nodes,
                                                (n, depth, index, name) => new CompilationTreeRow { Name = name ?? n.Title, Depth = depth },
                                                toggledLists: new HashSet<(long Owner, string Field)> { (1, "Bitmap Pages") });

        Assert.Equal((2, false), (plan.Rows[1].Count, plan.Rows[1][0].IsListCollapsed));
    }

    [Fact]
    public void An_Address_Row_Opens_The_Memory_It_Points_At()
    {
        ulong opened = 0;

        TraceCompileSnapshotNode[] nodes =
        [
            Node(1, -1, Box, "HeapRowObject") with
            {
                Properties = [new TraceCompileProperty("Page Handle", "0x000001F400026000", Address: 0x1F400026000)]
            }
        ];

        var plan = CompilationTreeRowPlan.Build(nodes,
                                                (n, depth, index, name) => new CompilationTreeRow { Name = name ?? n.Title, Depth = depth },
                                                getOpen: a => () => opened = a);

        var row = plan.Rows[1].Single();

        row.Open?.Invoke();

        Assert.Equal((true, 0x1F400026000UL), (row.IsAddress, opened));
    }

    private static TraceCompileSnapshotNode Node(long key,
                                                 long parent,
                                                 TraceCompileNodeType type,
                                                 string title,
                                                 string? field = null,
                                                 int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };

    private static CompilationTreeRowPlan Build(params TraceCompileSnapshotNode[] nodes)
        => CompilationTreeRowPlan.Build(nodes,
                                        (n, depth, index, name) => new CompilationTreeRow
                                        {
                                            Index = index ?? string.Empty,
                                            Name = name ?? n.Title,
                                            Detail = name is null ? n.Detail : n.Value ?? n.Title,
                                            Depth = depth
                                        });

    private static string Describe(CompilationTreeRowPlan plan, long box)
        => string.Join("; ", plan.Rows[box].Select(r => $"{r.Index}|{r.Name}|{r.Detail}|{r.Depth}"));
}
