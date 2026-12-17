using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

public class SnapshotTreeRowPlanTests
{
    private const TraceTreeNodeType Linked = TraceTreeNodeType.LinkedObject;

    private const TraceTreeNodeType Embedded = TraceTreeNodeType.EmbeddedObject;

    [Fact]
    public void Properties_Come_Before_The_Fields_And_A_Field_Leads_From_Its_Row()
    {
        var plan = Build(Node(1, -1, Linked, "CXteTop") with { Properties = [new TraceTreeProperty("Node Id", "0")] },
                         Node(2, 1, Linked, "CBndOutputs", "Output Columns"));

        Assert.Equal(("|Node Id|0|0; |Output Columns|CBndOutputs|0", 1), (Describe(plan, 1), plan.Anchors[2]));
    }

    [Fact]
    public void A_Field_With_An_Ordinal_Comes_Before_The_Properties_And_The_Other_Fields_Under_The_Current_Call()
    {
        var plan = BuildOrdered((c, f) => c == "IndexDataSetSession" && f == "HoBt Access" ? 1 : null,
                                Node(1, -1, Linked, "IndexDataSetSession") with
                                {
                                    LayoutClass = "IndexDataSetSession",
                                    Properties = [new TraceTreeProperty("Predicate Result", "NULL")]
                                },
                                Node(2, 1, Linked, "BTreeMgr", "B-Tree Manager"),
                                Node(3, 1, Embedded, "HoBtAccess", "HoBt Access"));

        Assert.Equal(("GetRow|; -|HoBt Access; -|Predicate Result; -|B-Tree Manager", 3),
                     (DescribeOrder(plan, 1), plan.Anchors[2]));
    }

    [Fact]
    public void Fields_With_An_Ordinal_Come_Lowest_Number_First_Whether_Property_Or_Field()
    {
        var plan = BuildOrdered((_, f) => f switch { "Predicate Result" => 2, "B-Tree Manager" => 1, _ => null },
                                Node(1, -1, Linked, "IndexDataSetSession") with
                                {
                                    Properties =
                                    [
                                        new TraceTreeProperty("Scan Flags", "0x0"),
                                        new TraceTreeProperty("Predicate Result", "NULL")
                                    ]
                                },
                                Node(2, 1, Linked, "IndexRowScanner", "Row Scanner"),
                                Node(3, 1, Linked, "BTreeMgr", "B-Tree Manager"));

        Assert.Equal("GetRow|; -|B-Tree Manager; -|Predicate Result; -|Scan Flags; -|Row Scanner", DescribeOrder(plan, 1));
    }

    [Fact]
    public void A_Field_With_Several_Nodes_Lists_Them_As_Indexed_Rows_Each_Leading_To_Its_Node()
    {
        var plan = Build(Node(1, -1, Linked, "CXteTop"),
                         Node(3, 1, Linked, "CXteRange", "Inputs", 1),
                         Node(2, 1, Linked, "CXteTableScan", "Inputs", 0));

        Assert.Equal(("0|CXteTableScan||1; 1|CXteRange||1", "Inputs,", 0, 1),
                     (Describe(plan, 1), string.Join(",", plan.Rows[1].Select(r => r.Label)), plan.Anchors[2], plan.Anchors[3]));
    }

    [Fact]
    public void A_Field_With_No_Row_Hangs_The_Program_From_The_Header()
    {
        var plan = Build(Node(1, -1, Linked, "CEsExec"),
                         Node(2, 1, TraceTreeNodeType.CompiledExpression, "CEsCompFull", "Program") with
                         {
                             IsFromHeader = true,
                             IsOwned = true
                         });

        Assert.Equal((0, -1), (plan.Rows[1].Count, plan.Anchors[2]));
    }

    [Fact]
    public void Several_Links_From_One_Field_Are_Listed_As_Indexed_Rows()
    {
        var plan = Build(Node(1, -1, Linked, "CEsExec") with
                         {
                             Links = [5, 6],
                             LinkFields = new Dictionary<long, string> { [5] = "Inputs", [6] = "Inputs" }
                         },
                         Node(5, -1, Linked, "CValSSTable"),
                         Node(6, -1, Linked, "CValEsConstXVar"));

        Assert.Equal(("0|CValSSTable||1; 1|CValEsConstXVar||1", "Inputs,", 0, 1),
                     (Describe(plan, 1),
                      string.Join(",", plan.Rows[1].Select(r => r.Label)),
                      plan.LinkAnchors[(1, 5)],
                      plan.LinkAnchors[(1, 6)]));
    }

    [Fact]
    public void A_Box_Has_An_Embedded_Expression_When_One_Is_Embedded_At_Any_Depth()
    {
        var plan = Build(Node(1, -1, Linked, "CRangeEnumeratorSingle"),
                         Node(2, 1, Embedded, "CEsExec", "Executor"),
                         Node(3, 2, Embedded, "CEsComp", "Program") with { IsExpression = true },
                         Node(4, -1, Linked, "CEsExec"),
                         Node(5, 4, Linked, "CEsComp", "Program") with { IsExpression = true });

        Assert.Equal((true, false), (plan.HasEmbeddedExpression(1), plan.HasEmbeddedExpression(4)));
    }

    [Fact]
    public void A_Row_Leading_To_An_Executor_Runs_An_Expression_When_Its_Program_Is_Embedded()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanRangeNew"),
                         Node(2, 1, Linked, "CEsExec", "Predicate"),
                         Node(3, 2, Embedded, "CEsComp", "Program") with { IsOwned = true, IsExpression = true });

        Assert.True(plan.Rows[1].Single(r => r.Name == "Predicate").IsExpression);
    }

    [Fact]
    public void A_Link_Shows_The_Title_Of_What_It_Leads_To()
    {
        var plan = Build(Node(1, -1, Linked, "CEsExec") with { Links = [5], LinkFields = new Dictionary<long, string> { [5] = "Program" } },
                         Node(5, -1, Linked, "CEsComp"));

        Assert.Equal(("|Program|CEsComp|0", 0), (Describe(plan, 1), plan.LinkAnchors[(1, 5)]));
    }

    [Fact]
    public void A_Link_Into_A_Slot_Shows_The_Value_It_Reads()
    {
        var plan = Build(Node(1, -1, Linked, "CValConstXVar") with
                         {
                             Links = [5],
                             LinkFields = new Dictionary<long, string> { [5] = "Value" },
                             LinkValues = new Dictionary<string, string> { ["Value"] = "42" }
                         },
                         Node(5, -1, Linked, "Prefetch Buffer"));

        Assert.Equal("|Value|42|0", Describe(plan, 1));
    }

    [Fact]
    public void A_List_Shows_Its_Items_As_Indexed_Rows()
    {
        var plan = Build(Node(1, -1, Linked, "CBndOutputs") with { IsList = true },
                         Node(2, 1, Linked, "CValRefSS", "Columns", 0),
                         Node(3, 1, Linked, "CValRefSS", "Columns", 1));

        Assert.Equal(("0|CValRefSS||0; 1|CValRefSS||0", 0, 1), (Describe(plan, 1), plan.Anchors[2], plan.Anchors[3]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_List_Highlights_The_Item_In_Use(bool isList)
    {
        var plan = Build(Node(1, -1, Linked, "CValSwitch") with { IsList = isList, CurrentList = "Values", CurrentIndex = 1 },
                         Node(2, 1, Linked, "CValConstXVar", "Values", 0),
                         Node(3, 1, Linked, "CValQPNull", "Values", 1),
                         Node(4, 1, Linked, "CValConstXVar", "Values", 2));

        Assert.Equal("False,True,False", string.Join(",", plan.Rows[1].Select(r => r.IsCurrent)));
    }

    [Fact]
    public void A_List_Shows_A_Repeated_Item_At_Each_Of_Its_Indexes()
    {
        var plan = Build(Node(1, -1, Linked, "CValSwitch") with
                         {
                             CurrentList = "Values",
                             CurrentIndex = 2,
                             Links = [3],
                             LinkFields = new Dictionary<long, string> { [3] = "Values" },
                             LinkIndexes = new Dictionary<long, List<int>> { [3] = [1, 2] }
                         },
                         Node(2, 1, Linked, "CValConstXVar", "Values", 0),
                         Node(3, -1, Linked, "CValQPNull") with { Detail = "NULL" });

        Assert.Equal(("0|Values|CValConstXVar|; 1||CValQPNull|NULL; 2||CValQPNull|NULL", "False,False,True", 1),
                     (string.Join("; ", plan.Rows[1].Select(r => $"{r.Index}|{r.Label}|{r.Name}|{r.Detail}")),
                      string.Join(",", plan.Rows[1].Select(r => r.IsCurrent)),
                      plan.LinkAnchors[(1, 3)]));
    }

    [Fact]
    public void A_List_Of_Links_Whose_Field_Has_Roles_Shows_The_Role_Each_Element_Plays()
    {
        var plan = Build(Node(1, -1, Linked, "RowContext") with
                         {
                             Links = [2, 3],
                             LinkFields = new Dictionary<long, string> { [2] = "Slot", [3] = "Slot" },
                             LinkIndexes = new Dictionary<long, List<int>> { [2] = [0], [3] = [1, 2] },
                             LinkRoles = new Dictionary<(string Field, int Index), string> { [("Slot", 0)] = "Fetched Row",
                                                                                            [("Slot", 2)] = "Group Row" },
                             LinkRoleLengths = new Dictionary<string, int> { ["Slot"] = 11 }
                         },
                         Node(2, -1, Linked, "RowsetNewSS") with { Detail = "dbo.HeapTable" },
                         Node(3, -1, Linked, "VariableRow"));

        Assert.Equal("0|RowsetNewSS|Fetched Row|True|11; 1|VariableRow||True|11; 2|VariableRow|Group Row|True|11",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Index}|{r.Name}|{r.Detail}|{r.IsRole}|{r.MaximumDetailLength}")));
    }

    [Fact]
    public void An_Item_That_Only_Names_Its_Field_Until_It_Holds_A_Value_Keeps_The_Length_Of_Its_Values()
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "VariableRow"),
                                              Node(2, 1, Embedded, "CXVariant", "Variable", 0) with
                                              {
                                                  Detail = "Variable",
                                                  MaximumDetailLength = 4
                                              },
                                              Node(3, 1, Embedded, "CXVariant", "Variable", 1) with
                                              {
                                                  Detail = "Variable",
                                                  MaximumDetailLength = 11
                                              }],
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Detail = n.Detail,
                                                 MaximumDetailLength = n.MaximumDetailLength,
                                                 Depth = depth
                                             });

        Assert.Equal("0|CXVariant||4; 1|CXVariant||11",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Index}|{r.Name}|{r.Detail}|{r.MaximumDetailLength}")));
    }

    [Fact]
    public void A_List_Shows_An_Embedded_Item_In_Place_Among_Its_Other_Items()
    {
        var plan = Build(Node(1, -1, Linked, "CValSwitch") with
                         {
                             CurrentList = "Values",
                             CurrentIndex = 0,
                             Links = [3],
                             LinkFields = new Dictionary<long, string> { [3] = "Values" },
                             LinkIndexes = new Dictionary<long, List<int>> { [3] = [2] }
                         },
                         Node(2, 1, Embedded, "CValConstXVar", "Values", 0) with { Detail = "1" },
                         Node(3, 1, Linked, "CValQPNull", "Values", 1) with { Detail = "NULL" });

        Assert.Equal(("0|Values|CValConstXVar|1; 1||CValQPNull|NULL; 2||CValQPNull|NULL", "True,False,False", 0, 1, 2),
                     (string.Join("; ", plan.Rows[1].Select(r => $"{r.Index}|{r.Label}|{r.Name}|{r.Detail}")),
                      string.Join(",", plan.Rows[1].Select(r => r.IsCurrent)),
                      plan.EmbeddedRows[2],
                      plan.Anchors[3],
                      plan.LinkAnchors[(1, 3)]));
    }

    [Fact]
    public void A_Wrapped_Iterator_Shows_Its_Own_Fields_Beside_The_Name_Of_Its_Field()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanProfileNew"),
                         Node(2, 1, Embedded, "CQScanTopNew", "Iterator") with { IsNested = true },
                         Node(3, 2, Linked, "CQScanProfileNew", "Inputs", 0),
                         Node(4, 2, Linked, "CEsExec", "Top Count Expression"));

        Assert.Equal(("Iterator", "|Inputs|CQScanProfileNew|1; |Top Count Expression|CEsExec|1", 0, 1),
                     (plan.Rows[1][0].Label, Describe(plan, 1), plan.Anchors[3], plan.Anchors[4]));
    }

    [Fact]
    public void A_Nested_Object_Has_No_Title_Row_And_The_Name_Of_Its_Field_Labels_Its_First_Row()
    {
        var plan = Build(Node(1, -1, Linked, "LockOwner"),
                         Node(2, 1, Embedded, "Lock", "Lock") with
                         {
                             IsNested = true,
                             Properties = [new TraceTreeProperty("Resource Type", "RID")]
                         });

        var first = plan.Rows[1][0];

        Assert.Equal(("Lock", false, "|Resource Type|RID|1"), (first.Label, first.IsHeader, Describe(plan, 1)));
    }

    [Fact]
    public void A_Nested_Element_Of_A_List_Has_A_Title_Of_Its_Type_With_Its_Rows_Beside_Its_Index_Under_The_Label_Of_The_List()
    {
        var plan = Build(Node(1, -1, Linked, "CEsExec"),
                         Node(2, 1, Linked, "CValOdsRow", "Operand Values", 0),
                         Node(3, 1, Embedded, "CValSwitch", "Operand Values", 1) with
                         {
                             IsNested = true,
                             Value = "260",
                             Properties = [new TraceTreeProperty("Selector", "1")]
                         },
                         Node(4, 3, Embedded, "CValConstXVar", "Values", 0),
                         Node(5, 3, Embedded, "CValConstXVar", "Values", 1));

        Assert.Equal(("0|CValOdsRow||1; 1|CValSwitch|CValSwitch|1; |Selector|1|2; 0|CValConstXVar||3; 1|CValConstXVar||3",
                      "Operand Values,,,Values,",
                      "False,True,False,False,False",
                      "False,True,False,False,False"),
                     (Describe(plan, 1),
                      string.Join(",", plan.Rows[1].Select(r => r.Label)),
                      string.Join(",", plan.Rows[1].Select(r => r.IsHeader)),
                      string.Join(",", plan.Rows[1].Select(r => r.IsElementTitle))));
    }

    [Fact]
    public void An_Element_Of_Its_Declared_Class_Labels_Its_First_Row_With_Its_Index_Inside_The_Label_Of_The_List()
    {
        var plan = Build(Node(1, -1, Linked, "IndexPageManager"),
                         Declared(2, 1, "PageHandle", "Page Handles") with
                         {
                             Index = 0,
                             Properties = [new TraceTreeProperty("Page Reference", "1:400"), new TraceTreeProperty("Latch", "SH")]
                         },
                         Declared(3, 1, "PageHandle", "Page Handles") with
                         {
                             Index = 1,
                             Properties = [new TraceTreeProperty("Page Reference", "1:401")]
                         });

        Assert.Equal(("Page Handles/0|Page Reference|2|False; |Latch|2|False; 1|Page Reference|2|False", 0, 2, 0),
                     (DescribeLabels(plan, 1),
                      plan.EmbeddedRows[2],
                      plan.EmbeddedRows[3],
                      plan.Rows[1].Count(r => r.Index.Length > 0)));
    }

    [Fact]
    public void An_Element_With_No_Rows_Of_Its_Own_Is_One_Row_With_Its_Index()
    {
        var plan = Build(Node(1, -1, Linked, "IndexPageManager"),
                         Declared(2, 1, "PageHandle", "Page Handles") with { Index = 0 },
                         Declared(3, 1, "PageHandle", "Page Handles") with { Index = 1 });

        Assert.Equal(("0|PageHandle||1; 1|PageHandle||1", "False,False"),
                     (Describe(plan, 1), string.Join(",", plan.Rows[1].Select(r => r.IsElementTitle))));
    }

    [Fact]
    public void A_Table_Row_With_One_Column_Is_Still_A_Table()
    {
        var plan = BuildTable(Node(1, -1, Linked, "CRangeEnumeratorMult"),
                              Node(2, 1, Embedded, "CRangeElem", "Ranges", 0) with { Cells = [new TraceTreeProperty("Range Index", "0")] },
                              Node(3, 1, Embedded, "CRangeElem", "Ranges", 1) with { Cells = [new TraceTreeProperty("Range Index", "1")] });

        Assert.Equal(",,Range Index", string.Join(",", plan.Rows[1][0].Headings));
    }

    [Fact]
    public void A_Nested_Object_Keeps_Its_Title_Row_Only_When_It_Starts_With_A_List_And_With_No_Rows_Is_A_Row_Of_Its_Owner()
    {
        var plan = Build(Node(1, -1, Linked, "LockOwner") with { Properties = [new TraceTreeProperty("Owner Id", "7")] },
                         Node(2, 1, Embedded, "Lock", "Lock") with { IsNested = true },
                         Node(3, 1, Embedded, "CQScanMergeJoinNew", "Iterator") with { IsNested = true },
                         Node(4, 3, Linked, "CQScanTableScanNew", "Inputs", 0),
                         Node(5, 3, Linked, "CQScanIndexScanNew", "Inputs", 1),
                         Node(6, 1, Embedded, "PageContext", "Page Context") with
                         {
                             IsNested = true,
                             Properties = [new TraceTreeProperty("Slot", "3")]
                         },
                         Node(7, 6, Linked, "BUF", "Buffer"));

        Assert.Equal(("|Owner Id|7|0; |Lock|Lock|0; |CQScanMergeJoinNew|CQScanMergeJoinNew|1; 0|CQScanTableScanNew||2; "
                      + "1|CQScanIndexScanNew||2; |Slot|3|1; |Buffer|BUF|1",
                      ",,Iterator,Inputs,,Page Context,",
                      "False,False,True,False,False,False,False",
                      (1, 2, 3, 4, 5, 6)),
                     (Describe(plan, 1),
                      string.Join(",", plan.Rows[1].Select(r => r.Label)),
                      string.Join(",", plan.Rows[1].Select(r => r.IsHeader)),
                      (plan.EmbeddedRows[2],
                       plan.EmbeddedRows[3],
                       plan.Anchors[4],
                       plan.Anchors[5],
                       plan.EmbeddedRows[6],
                       plan.Anchors[7])));
    }

    [Fact]
    public void A_Nested_Object_Of_Its_Declared_Class_Has_No_Title_Row_And_Its_Field_Labels_Its_First_Row_Beside_The_Row_Label()
    {
        var plan = Build(Node(1, -1, Linked, "HeapDataSetSession"),
                         Declared(2, 1, "HeapRowScanner", "Row Scanner"),
                         Node(3, 2, Embedded, "AllocationOrderPageScanner", "Page Scanner") with { IsNested = true },
                         Declared(4, 3, "PageHandle", "Page Handle"),
                         Declared(5, 4, "BUF", "Buffer") with
                         {
                             Properties = [new TraceTreeProperty("Page", "1:18976"), new TraceTreeProperty("Latch State", "Shared")]
                         },
                         Declared(6, 1, "HeapRowObject", "Heap Row") with { Value = "Row 3" },
                         Declared(7, 6, "HeapFragment", "Primary") with { Properties = [new TraceTreeProperty("Slot", "3")] });

        Assert.Equal(("Row Scanner/Page Scanner|AllocationOrderPageScanner|2|True; Page Handle/Buffer|Page|4|False; "
                      + "|Latch State|4|False; Heap Row|HeapRowObject|1|True; Primary|Slot|2|False",
                      "2,4"),
                     (DescribeLabels(plan, 1), string.Join(",", plan.OuterLabels.Keys.Order())));
    }

    [Fact]
    public void The_Rows_Of_A_Nested_Object_Open_Its_Own_Field_Menu()
    {
        var lockMenu = new QueryTreeFieldMenu(() => [], _ => { }, () => { }, () => { });

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "LockOwner") with
                                              {
                                                  Properties = [new TraceTreeProperty("Owner Id", "7")]
                                              },
                                              Node(2, 1, Embedded, "Lock", "Lock") with
                                              {
                                                  IsNested = true,
                                                  Properties = [new TraceTreeProperty("Resource Type", "RID"),
                                                                new TraceTreeProperty("Mode", "X")]
                                              }],
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth,
                                                 FieldMenu = n.Key == 2 ? lockMenu : null
                                             });

        Assert.Equal("False,True,True", string.Join(",", plan.Rows[1].Select(r => ReferenceEquals(r.FieldMenu, lockMenu))));
    }

    [Fact]
    public void The_Outer_Label_Of_A_Nested_Object_Of_Its_Declared_Class_Opens_Its_Own_Field_Menu()
    {
        var managerMenu = new QueryTreeFieldMenu(() => [], _ => { }, () => { }, () => { });

        var bufferMenu = new QueryTreeFieldMenu(() => [], _ => { }, () => { }, () => { });

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "IndexDataSetSession"),
                                              Declared(2, 1, "BTreeMgr", "B-Tree Manager"),
                                              Declared(3, 2, "BUF", "Buffer") with
                                              {
                                                  Properties = [new TraceTreeProperty("Page", "1:400")]
                                              }],
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth,
                                                 FieldMenu = n.Key switch { 2 => managerMenu, 3 => bufferMenu, _ => null }
                                             });

        var row = plan.Rows[1].Single(r => r.Label == "Buffer");

        Assert.Equal(("B-Tree Manager", true, true),
                     (row.OuterLabels.Single().Text,
                      ReferenceEquals(new QueryTreeLabelCell(row, row.Depth - 2).FieldMenu, managerMenu),
                      ReferenceEquals(new QueryTreeLabelCell(row, row.Depth - 1).FieldMenu, bufferMenu)));
    }

    [Fact]
    public void The_Label_Of_A_Nested_Object_On_The_Row_Of_Its_Embedded_Object_Opens_The_Nested_Object_Field_Menu()
    {
        var contextMenu = new QueryTreeFieldMenu(() => [], _ => { }, () => { }, () => { });

        var bufferMenu = new QueryTreeFieldMenu(() => [], _ => { }, () => { }, () => { });

        var plan = SnapshotTreeRowPlan.Build(GetPageContextChain(),
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth,
                                                 Node = n.Key,
                                                 FieldMenu = n.Key switch { 3 => contextMenu, 4 => bufferMenu, _ => null }
                                             });

        var row = plan.Rows[1].Single(r => r.Label == "Page Context");

        var label = new QueryTreeLabelCell(row, row.Depth - 1);

        Assert.Equal(("Buffer Descriptor", true, true),
                     (row.Name, ReferenceEquals(label.FieldMenu, contextMenu), ReferenceEquals(row.FieldMenu, bufferMenu)));
    }

    [Fact]
    public void The_Label_Of_A_Nested_Object_On_The_Row_Of_Its_Embedded_Object_Selects_The_Nested_Object_For_Configuration()
    {
        var snapshots = GetPageContextChain();

        var plan = SnapshotTreeRowPlan.Build(snapshots,
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth,
                                                 Node = n.Key
                                             });

        var row = plan.Rows[1].Single(r => r.Label == "Page Context");

        var selection = new QueryTreeLabelCell(row, row.Depth - 1).Selection;

        var target = selection is { } selected ? SnapshotTreeViewModel.GetConfigurationTarget(c => [c], snapshots, selected) : null;

        Assert.Equal(("PageContext", "Page Context"), (target?.Title, target?.Field));
    }

    [Fact]
    public void The_Label_Of_A_Nested_Object_Opens_Its_Memory()
    {
        Action openLock = () => { };

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "LockOwner") with
                                              {
                                                  Properties = [new TraceTreeProperty("Owner Id", "7")]
                                              },
                                              Node(2, 1, Embedded, "Lock", "Lock") with
                                              {
                                                  IsNested = true,
                                                  Properties = [new TraceTreeProperty("Resource Type", "RID")]
                                              }],
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth,
                                                 Open = n.Key == 2 ? openLock : null
                                             });

        Assert.Equal("False|False,True|False",
                     string.Join(",", plan.Rows[1].Select(r => $"{ReferenceEquals(r.LabelOpen, openLock)}|{r.Open is not null}")));
    }

    [Fact]
    public void A_Call_Box_Comes_Straight_After_The_Current_Call_In_The_Colour_Of_Its_Call()
    {
        var plan = BuildCalls(Node(1, -1, Linked, "CQScanTopNew") with
                              {
                                  Properties = [new TraceTreeProperty("Top Count", "5")]
                              },
                              Node(2, 1, Embedded, "Lock", "Lock") with
                              {
                                  IsNested = true,
                                  Properties = [new TraceTreeProperty("Resource Type", "RID")]
                              },
                              Node(3, 1, Embedded, "CQScanTopNew::GetRow", "Get Row") with
                              {
                                  IsNested = true,
                                  IsCall = true,
                                  Properties = [new TraceTreeProperty("Return Value", "Row")]
                              });

        var rows = plan.Rows[1].Select(r => $"{r.Label}|{r.Name}|{r.CurrentCall is not null}|{r.CallColour is not null}|{r.CallDepth}");

        Assert.Equal("||True|False|0; Get Row|Return Value|False|True|0; |Top Count|False|False|0; Lock|Resource Type|False|False|0",
                     string.Join("; ", rows));
    }

    [Theory]
    [InlineData(false, "|IAM Page|1:2850|False|0")]
    [InlineData(true, "IAM Page|Page|1:2850|False|1; |Latch State|Keep Count 1|False|1")]
    public void A_Nested_Object_Showing_Only_Its_Display_Property_Is_A_Row_Of_Its_Owner_Named_After_Its_Field(bool hasLatchState,
                                                                                                           string expected)
    {
        List<TraceTreeProperty> properties = [new TraceTreeProperty("Page", "1:2850") { IsDisplay = true }];

        if (hasLatchState)
        {
            properties.Add(new TraceTreeProperty("Latch State", "Keep Count 1"));
        }

        var plan = Build(Node(1, -1, Linked, "AllocationOrderPageScanner"),
                         Node(2, 1, Embedded, "BUF", "IAM Page") with { IsNested = true, Properties = properties });

        Assert.Equal(expected, string.Join("; ", plan.Rows[1].Select(r => $"{r.Label}|{r.Name}|{r.Detail}|{r.IsValue}|{r.Depth}")));
    }

    [Fact]
    public void A_Nested_Object_Showing_Only_A_Property_That_Is_Not_Its_Display_One_Keeps_Its_Name()
    {
        var plan = Build(Node(1, -1, Linked, "AllocationOrderPageScanner"),
                         Node(2, 1, Embedded, "BUF", "IAM Page") with
                         {
                             IsNested = true,
                             Properties = [new TraceTreeProperty("Latch State", "Keep Count 1")]
                         });

        Assert.Equal("IAM Page|Latch State|Keep Count 1|False",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Label}|{r.Name}|{r.Detail}|{r.IsValue}")));
    }

    [Fact]
    public void A_Call_Box_Comes_First_Inside_An_Embedded_Object()
    {
        var plan = BuildCalls(Node(1, -1, Linked, "CQScanProfileNew"),
                              Node(2, 1, Embedded, "Lock", "Lock"),
                              Node(3, 2, Embedded, "LockRes", "Resource") with
                              {
                                  IsNested = true,
                                  Properties = [new TraceTreeProperty("Type", "RID")]
                              },
                              Node(4, 2, Embedded, "Lock::Release", "Release") with
                              {
                                  IsNested = true,
                                  IsCall = true,
                                  Properties = [new TraceTreeProperty("Result", "0")]
                              });

        Assert.Equal("|Lock|False|0; Release|Result|True|1; Resource|Type|False|0",
                     string.Join("; ", plan.Rows[1].Skip(1).Select(r => $"{r.Label}|{r.Name}|{r.CallColour is not null}|{r.CallDepth}")));
    }

    [Fact]
    public void A_Wrapped_Iterator_Lists_Its_Properties_Before_Its_Fields()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanProfileNew"),
                         Node(2, 1, Embedded, "CQScanTopNew", "Iterator") with
                         {
                             IsNested = true,
                             Properties = [new TraceTreeProperty("Top Count", "100")]
                         },
                         Node(3, 2, Linked, "CQScanProfileNew", "Inputs", 0));

        Assert.Equal("|Top Count|100|1; |Inputs|CQScanProfileNew|1", Describe(plan, 1));
    }

    [Fact]
    public void A_Nested_List_Carries_Its_Headings_On_The_Row_That_Names_It()
    {
        var plan = Build(Node(1, -1, Linked, "CEsComp"),
                         Node(2, 1, Embedded, "GetDataFromXvar", "Instructions", 0) with { Headings = ["Handler", "Operand"] },
                         Node(3, 1, Embedded, "End", "Instructions", 1) with { Headings = ["Handler", "Operand"] });

        Assert.Equal(("|Instructions||0; 0|GetDataFromXvar||1; 1|End||1", "Handler,Operand"),
                     (Describe(plan, 1), string.Join(",", plan.Rows[1][0].Headings)));
    }

    [Fact]
    public void A_Table_Row_Offers_To_Embed_The_Box_It_Leads_To_And_Leaves_The_Columns_To_Its_Heading()
    {
        var instructionMenu = new QueryTreeFieldMenu(() => [], _ => { }, () => { }, () => { });

        var embedded = new List<string>();

        string[] headings = ["Handler", "Operand"];

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "CEsComp"),
                                              Node(2, 1, Embedded, "EsGetData8", "Instructions", 0) with
                                              {
                                                  Headings = headings,
                                                  LayoutClass = "CXCodeInst"
                                              },
                                              Node(3, 1, Embedded, "ManipData", "Instructions", 1) with
                                              {
                                                  Headings = headings,
                                                  LayoutClass = "CXCodeInst"
                                              },
                                              Node(4, 3, Linked, "CValSetRange", "Operand Object")],
                                             (n, depth, index, name) => new QueryTreeRow
                                             {
                                                 Index = index ?? string.Empty,
                                                 Name = name ?? n.Title,
                                                 Depth = depth,
                                                 FieldMenu = n.Key is 2 or 3 ? instructionMenu : null
                                             },
                                             getEmbed: (c, f) => () => embedded.Add($"{c}|{f}"));

        var rows = plan.Rows[1];

        rows.ForEach(r => r.Embed?.Invoke());

        Assert.Equal((true, "False,False", "CXCodeInst|Operand Object"),
                     (ReferenceEquals(rows[0].FieldMenu, instructionMenu),
                      string.Join(",", rows.Skip(1).Select(r => r.FieldMenu is not null)),
                      string.Join(";", embedded)));
    }

    [Fact]
    public void An_Object_Embedded_In_A_Table_Row_Is_Boxed_In_Its_Value_Cell_With_Its_Fields_Below()
    {
        string[] headings = ["Handler", "Operand"];

        var plan = Build(Node(1, -1, Linked, "CEsComp"),
                         Node(2, 1, Embedded, "EsGetData8", "Instructions", 0) with { Headings = headings },
                         Node(3, 1, Embedded, "ManipData", "Instructions", 1) with { Headings = headings, Detail = "Operand 0" },
                         Node(4, 3, Embedded, "CValSetRange", "Operands", 0) with
                         {
                             Links = [5],
                             LinkFields = new Dictionary<long, string> { [5] = "Rowset" }
                         },
                         Node(5, -1, Linked, "RowsetNewSS"),
                         Node(6, 1, Embedded, "End", "Instructions", 2) with { Headings = headings });

        var rows = plan.Rows[1];

        Assert.Equal(("|Instructions||0; 0|EsGetData8||1; 1|ManipData|CValSetRange|1; |Rowset|RowsetNewSS|2; 2|End||1",
                      "False,False,True,False,False",
                      2,
                      3),
                     (Describe(plan, 1),
                      string.Join(",", rows.Select(r => r.IsBoxTitle)),
                      plan.EmbeddedRows[4],
                      plan.LinkAnchors[(4, 5)]));
    }

    [Fact]
    public void A_Field_That_Hands_Its_Value_On_Marks_Its_Row_As_A_Copy()
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "CValSetRange") with
                                              {
                                                  LayoutClass = "CValSetRange",
                                                  Links = [2],
                                                  LinkFields = new Dictionary<long, string> { [2] = "Rowset" }
                                              },
                                              Node(2, -1, Linked, "RowsetNewSS"),
                                              Node(3, 1, Linked, "CEsComp", "Expression")],
                                             CreateTableRow,
                                             isCopy: (c, f) => c == "CValSetRange" && f == "Rowset");

        Assert.Equal("Expression False, Rowset True", string.Join(", ", plan.Rows[1].Select(r => $"{r.Name} {r.IsCopy}")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Row_That_Only_Carries_A_Line_Is_On_The_Right_When_Its_Field_Is(bool isRight)
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "CValXVarTableRow") with
                                              {
                                                  LayoutClass = "CValXVarTableRow",
                                                  Links = [2],
                                                  LinkFields = new Dictionary<long, string> { [2] = "Variable" }
                                              },
                                              Node(2, -1, Linked, "VariableRow")],
                                             CreateTableRow,
                                             isRight: (c, f) => isRight && c == "CValXVarTableRow" && f == "Variable");

        Assert.Equal($"Variable {isRight}", string.Join(", ", plan.Rows[1].Select(r => $"{r.Name} {r.IsRight}")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Row_That_Only_Carries_A_Line_Is_On_The_Left_When_Its_Field_Is(bool isLeft)
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "CValXVarTableRow") with
                                              {
                                                  LayoutClass = "CValXVarTableRow",
                                                  Links = [2],
                                                  LinkFields = new Dictionary<long, string> { [2] = "Variable" }
                                              },
                                              Node(2, -1, Linked, "VariableRow")],
                                             CreateTableRow,
                                             isLeft: (c, f) => isLeft && c == "CValXVarTableRow" && f == "Variable");

        Assert.Equal($"Variable {isLeft}", string.Join(", ", plan.Rows[1].Select(r => $"{r.Name} {r.IsLeft}")));
    }

    [Fact]
    public void A_Row_Leading_To_An_Object_Set_To_The_Left_Is_On_The_Left()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanProfileNew"), Node(2, 1, Linked, "CQScanTopNew", "Child") with { IsLeft = true });

        Assert.Equal(("Child", true), (plan.Rows[1][0].Name, plan.Rows[1][0].IsLeft));
    }

    [Fact]
    public void A_Profiling_Iterator_Leads_To_Its_Iterator_From_An_Inputs_Row()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanProfileNew"), Node(2, 1, Linked, "CQScanTopNew", "Inputs", 0));

        Assert.Equal(("Inputs", 0), (plan.Rows[1][0].Name, plan.Anchors[2]));
    }

    [Fact]
    public void A_Field_That_Leads_Into_The_Container_Comes_Last()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanRangeNew") with { Container = 1 },
                         Node(2, 1, Linked, "Prefetch Buffer", "Prefetch Buffer") with { Container = 1 },
                         Node(3, 1, Linked, "AccBindings", "Row Bindings"));

        Assert.Equal("|Row Bindings|AccBindings|0; |Prefetch Buffer|Prefetch Buffer|0", Describe(plan, 1));
    }

    [Fact]
    public void A_Field_Whose_Object_Sits_In_The_Bottom_Right_Comes_After_Every_Other_Field()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanRangeNew") with { Container = 1, EmptyFields = ["Client Row"] },
                         Node(2, 1, Linked, "Prefetch Buffer", "Prefetch Buffer") with { Container = 1, IsBottomRight = true },
                         Node(3, 1, Linked, "CRangeEnumeratorSingle", "Range Enumerator") with { Container = 1 },
                         Node(4, 1, Linked, "AccBindings", "Row Bindings"));

        Assert.Equal("Row Bindings,Client Row,Range Enumerator,Prefetch Buffer", string.Join(",", plan.Rows[1].Select(r => r.Name)));
    }

    [Fact]
    public void A_List_Of_Iterators_Names_Each_Operator_And_Marks_Data_Values()
    {
        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "CQScanHash"),
            Node(2, 1, TraceTreeNodeType.Iterator, "CQScanProfileNew", "Inputs", 0),
            Node(3, 1, TraceTreeNodeType.Iterator, "CQScanProfileNew", "Inputs", 1),
            Node(4, 1, Linked, "CValConstXVar", "Build Input Values", 0) with { Detail = "18", Value = "18", IsData = true },
            Node(5, 1, Linked, "CValSSTable", "Build Input Values", 1) with { Detail = "Operand 1" }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth },
                                             n => n.Key == 2 ? "Clustered Index Seek" : n.Key == 3 ? "Index Seek" : null);

        Assert.Equal("Inputs|0|Clustered Index Seek|False; |1|Index Seek|False; Build Input Values|0|18|True; |1|Operand 1|False",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Label}|{r.Index}|{r.Detail}|{r.IsData}")));
    }

    [Fact]
    public void Several_Inputs_Are_Each_Named_By_Their_Operator_Rather_Than_By_The_Field()
    {
        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, TraceTreeNodeType.Iterator, "CQScanNLJoinNew"),
            Node(2, 1, TraceTreeNodeType.Iterator, "CQScanProfileNew", "Inputs", 0) with { Detail = "Inputs" },
            Node(3, 1, TraceTreeNodeType.Iterator, "CQScanProfileNew", "Inputs", 1) with { Detail = "Inputs" }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth },
                                             n => n.Key == 2 ? "Clustered Index Scan (Node 2)" : n.Key == 3 ? "Index Seek (Node 3)" : null);

        Assert.Equal("0|Clustered Index Scan (Node 2); 1|Index Seek (Node 3)",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Index}|{r.Detail}")));
    }

    [Fact]
    public void Each_Row_Knows_The_Node_It_Shows()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanHash") with { Properties = [new TraceTreeProperty("Value", "40", true)] },
                         Node(2, 1, Linked, "CValConstXVar", "Build Input Values", 0),
                         Node(3, 1, Linked, "CValSSTable", "Build Input Values", 1));

        Assert.Equal("1; 2; 3", string.Join("; ", plan.Rows[1].Select(r => r.Node)));
    }

    [Fact]
    public void A_Row_For_A_Field_Connected_On_The_Right_Is_A_Right_Row()
    {
        var plan = Build(Node(1, -1, Linked, "CQScanHash"),
                         Node(2, 1, Linked, "CValHashCachedSwitch", "Build Key"),
                         Node(3, 1, Linked, "CHashWorktablePartitionGroup", "Probe Worktable Group") with { IsRight = true });

        Assert.Equal("Build Key|False; Probe Worktable Group|True", string.Join("; ", plan.Rows[1].Select(r => $"{r.Name}|{r.IsRight}")));
    }

    [Fact]
    public void A_Data_Property_Is_A_Data_Row()
    {
        var plan = Build(Node(1, -1, Linked, "CValHashSwitch") with { Properties = [new TraceTreeProperty("Value", "40", true)] });

        Assert.Equal(("Value", "40", true), (plan.Rows[1][0].Name, plan.Rows[1][0].Detail, plan.Rows[1][0].IsData));
    }

    [Fact]
    public void An_Array_Property_Lists_Each_Element_As_An_Indexed_Row_Under_Its_Name()
    {
        var plan = Build(Node(1, -1, Linked, "CEsExec") with
                         {
                             Properties = [new TraceTreeProperty("Evaluator", "CEsExec::GeneralEval4"),
                                           new TraceTreeProperty("Direct Values", "0x10 Prefetch Buffer", Address: 0x10, Index: 0),
                                           new TraceTreeProperty("Direct Values", "0x20 CValEsConstXVar", Address: 0x20, Index: 2),
                                           new TraceTreeProperty("Current Instruction", "7")]
                         });

        Assert.Equal("||Evaluator|CEsExec::GeneralEval4|0|False; "
                     + "Direct Values|0||0x10 Prefetch Buffer|1|True; |2||0x20 CValEsConstXVar|1|True; "
                     + "||Current Instruction|7|0|False",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Label}|{r.Index}|{r.Name}|{r.Detail}|{r.Depth}|{r.IsAddress}")));
    }

    [Fact]
    public void A_Held_Value_Is_Marked_Apart_From_A_Value_That_Refers_To_It()
    {
        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "CQScanHash"),
            Node(2, 1, Linked, "CValConstXVar", "Build Input Values", 0) with { Detail = "18", Value = "18", IsData = true, IsHeld = true },
            Node(3, 1, Linked, "CValSSTable", "Build Input Values", 1) with { Detail = "20", Value = "20", IsData = true },
            Node(4, -1, Linked, "CValHashCachedSwitch") with
            {
                Properties = [new TraceTreeProperty("Value", "40", true, true), new TraceTreeProperty("Read", "40", true)]
            }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth });

        Assert.Equal(("18|True|True; 20|True|False", "40|True|True; 40|True|False"),
                     (string.Join("; ", plan.Rows[1].Select(r => $"{r.Detail}|{r.IsData}|{r.IsHeld}")),
                      string.Join("; ", plan.Rows[4].Select(r => $"{r.Detail}|{r.IsData}|{r.IsHeld}"))));
    }

    [Fact]
    public void A_Link_Row_That_Shows_The_Value_It_Leads_To_Is_Data()
    {
        var plan = Build(Node(1, -1, Linked, "CValConstXVar") with
                         {
                             Links = [5],
                             LinkFields = new Dictionary<long, string> { [5] = "Value" },
                             LinkValues = new Dictionary<string, string> { ["Value"] = "Clustered table row 50" }
                         },
                         Node(5, -1, Linked, "Prefetch Buffer"));

        Assert.Equal(("Clustered table row 50", true), (plan.Rows[1][0].Detail, plan.Rows[1][0].IsData));
    }

    [Fact]
    public void A_List_Without_Headings_Labels_Its_First_Row_In_Place_Of_A_Heading_Row()
    {
        var plan = Build(Node(1, -1, Linked, "CHashWorkfilePartitionInstance"),
                         Node(2, 1, Embedded, "0x1000", "Workfile Pages", 0),
                         Node(3, 1, Embedded, "0x3000", "Workfile Pages", 1));

        Assert.Equal("Workfile Pages|0|0x1000|1; |1|0x3000|1",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.Label}|{r.Index}|{r.Name}|{r.Depth}")));
    }

    [Fact]
    public void A_Collapsed_List_Keeps_One_Labelled_Row_And_Its_Toggle_Names_The_List()
    {
        (long Owner, string Field)? toggled = null;

        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "CHashWorkfilePartitionInstance"),
            Node(2, 1, Embedded, "0x1000", "Bitmap Pages", 0) with { IsCollapsed = true },
            Node(3, 1, Embedded, "0x1400", "Bitmap Pages", 1) with { IsCollapsed = true }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, index, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth },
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
        => Assert.Equal(expected, SnapshotTreeRowPlan.GetCountText(field, count));

    [Fact]
    public void A_Toggled_List_Opens_Against_Its_Default()
    {
        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "CHashWorkfilePartitionInstance"),
            Node(2, 1, Embedded, "0x1000", "Bitmap Pages", 0) with { IsCollapsed = true },
            Node(3, 1, Embedded, "0x1400", "Bitmap Pages", 1) with { IsCollapsed = true }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, index, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth },
                                             toggledLists: new HashSet<(long Owner, string Field)> { (1, "Bitmap Pages") });

        Assert.Equal((2, false), (plan.Rows[1].Count, plan.Rows[1][0].IsListCollapsed));
    }

    [Fact]
    public void An_Address_Row_Opens_The_Memory_It_Points_At()
    {
        ulong opened = 0;

        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "HeapRowObject") with
            {
                Properties = [new TraceTreeProperty("Page Handle", "0x000001F400026000", Address: 0x1F400026000)]
            }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, index, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth },
                                             getOpen: a => () => opened = a);

        var row = plan.Rows[1].Single();

        row.Open?.Invoke();

        Assert.Equal((true, 0x1F400026000UL), (row.IsAddress, opened));
    }

    [Fact]
    public void An_Id_Row_Is_Drawn_As_An_Id_And_Opens_Nothing()
    {
        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "RowsetNewSS") with
            {
                Properties = [new TraceTreeProperty("HoBt Id", "72057594047430656 dbo.ClusteredTable", IsId: true)]
            }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, index, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth },
                                             getOpen: _ => () => { });

        var row = plan.Rows[1].Single();

        Assert.Equal((true, false, null), (row.IsId, row.IsAddress, row.Open));
    }

    [Fact]
    public void A_Page_Row_Is_Drawn_As_An_Id_And_Opens_The_Page()
    {
        PageAddress? opened = null;

        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "PageHandle") with
            {
                Properties = [new TraceTreeProperty("Page", "1:18980", Page: new PageAddress(1, 18980))]
            }
        ];

        var plan = SnapshotTreeRowPlan.Build(nodes,
                                             (n, depth, index, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth },
                                             getOpenPage: p => () => opened = p);

        var row = plan.Rows[1].Single();

        row.Open?.Invoke();

        Assert.Equal((true, false, new PageAddress(1, 18980)), (row.IsId, row.IsAddress, opened));
    }

    [Fact]
    public void An_Empty_Pointer_Keeps_The_Place_Its_Object_Takes_Among_The_Fields()
    {
        var offsets = new Dictionary<string, int> { ["Page Handle"] = 0x40, ["Row Lock Owner"] = 0xA8, ["Page Lock Owner"] = 0xD8 };

        var heapRow = Node(1, -1, Linked, "HeapRowObject") with
        {
            FieldOffsets = offsets,
            Properties = [new TraceTreeProperty("HoBt Id", "5")]
        };

        var empty = Build(heapRow with { EmptyFields = ["Page Lock Owner", "Row Lock Owner"] },
                          Node(2, 1, Linked, "PageHandle", "Page Handle"));

        var filled = Build(heapRow,
                           Node(2, 1, Linked, "PageHandle", "Page Handle"),
                           Node(3, 1, Linked, "LockOwner", "Row Lock Owner"),
                           Node(4, 1, Linked, "LockOwner", "Page Lock Owner"));

        const string Names = "HoBt Id,Page Handle,Row Lock Owner,Page Lock Owner";

        Assert.Equal((Names, Names, "5|PageHandle||"),
                     (string.Join(",", empty.Rows[1].Select(r => r.Name)),
                      string.Join(",", filled.Rows[1].Select(r => r.Name)),
                      string.Join("|", empty.Rows[1].Select(r => r.Detail))));
    }

    [Fact]
    public void A_Field_Whose_Object_Holds_Nothing_Yet_Leaves_Its_Value_Blank_And_Still_Leads_To_It()
    {
        var plan = Build(Node(1, -1, Linked, "IndexDataSetSession"),
                         Node(2, 1, Linked, "BTreeMgr", "B-Tree Manager") with { IsEmpty = true },
                         Node(3, 1, Linked, "PageHandle", "Page Handle"));

        Assert.Equal(("|B-Tree Manager||0; |Page Handle|PageHandle|0", 0), (Describe(plan, 1), plan.Anchors[2]));
    }

    [Fact]
    public void An_Embedded_Object_That_Holds_Nothing_Yet_Leaves_Its_Value_Blank()
    {
        var plan = Build(Node(1, -1, Linked, "LockOwner"),
                         Node(2, 1, Embedded, "Lock", "Lock") with { IsEmpty = true },
                         Node(3, 1, Embedded, "PageContext", "Page Context") with { IsNested = true, IsEmpty = true });

        Assert.Equal("|Lock|Lock|0; |Page Context||0", Describe(plan, 1));
    }

    [Fact]
    public void A_List_With_More_Than_One_Column_Names_Them_On_A_Heading_Row_And_A_List_With_One_Does_Not()
    {
        var plan = BuildTable(Node(1, -1, Linked, "CXteRange"),
                              Listed(2, "CValRefSS", "Rowset Columns", 0, "Id", ("Producer", "CXteRange")),
                              Listed(3, "CValRefSS", "Rowset Columns", 1, "TextField", ("Producer", "CXteRange")),
                              Listed(4, "CValRefSS", "Output Columns", 0, "Id"));

        Assert.Equal("||Rowset Columns|||0|,Value,Producer; |0|CValRefSS|Id|CXteRange|1|; |1|CValRefSS|TextField|CXteRange|1|; "
                     + "Output Columns|0|CValRefSS|Id||1|",
                     DescribeTable(plan, 1));
    }

    [Fact]
    public void Each_Row_Of_A_Table_Lines_Its_Cells_Up_Under_The_Headings()
    {
        var plan = BuildTable(Node(1, -1, Linked, "CXteRange"),
                              Listed(2, "CValRefSS", "Rowset Columns", 0, "Id", ("Producer", "CXteRange")),
                              Listed(3, "CValRefSS", "Rowset Columns", 1, "TextField", ("Name", "TextField"), ("Producer", "CXteRange")));

        Assert.Equal("||Rowset Columns|||0|,Value,Producer,Name; |0|CValRefSS|Id|CXteRange/|1|; "
                     + "|1|CValRefSS|TextField|CXteRange/TextField|1|",
                     DescribeTable(plan, 1));
    }

    [Fact]
    public void A_Box_That_Is_A_List_Heads_Its_Columns_With_A_Row_Of_No_Name()
    {
        var plan = BuildTable(Node(1, -1, Linked, "ODS Row") with { IsList = true },
                              Listed(2, "Id", "Columns", 0, "20", ("Type Id", "56")),
                              Listed(3, "TextField", "Columns", 1, "Row 20", ("Type Id", "167")));

        Assert.Equal("|||||0|,Value,Type Id; |0|Id|20|56|1|; |1|TextField|Row 20|167|1|", DescribeTable(plan, 1));
    }

    [Fact]
    public void A_Listed_Row_Leaves_Out_A_Detail_That_Only_Repeats_Its_Field()
    {
        var plan = Build(Node(1, -1, Linked, "CXteTop"),
                         Node(2, 1, Linked, "CXteRange", "Inputs", 0) with { Detail = "Inputs" },
                         Node(3, 1, Linked, "CQteScalar", "Inputs", 1) with { Detail = "Inputs" },
                         Node(4, 1, Embedded, "CValRefSS", "Rowset Columns", 0) with { Detail = "Rowset Columns" },
                         Node(5, 1, Embedded, "CValRefSS", "Rowset Columns", 1) with { Detail = "Rowset Columns" });

        Assert.Equal("0|CXteRange||1; 1|CQteScalar||1; 0|CValRefSS||1; 1|CValRefSS||1", Describe(plan, 1));
    }

    [Fact]
    public void A_Table_With_A_Heading_Row_Collapses_From_Its_Rows_To_A_Labelled_Count()
    {
        (long Owner, string Field)? toggled = null;

        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "CXteRange"),
            Listed(2, "CValRefSS", "Rowset Columns", 0, "Id", ("Producer", "CXteRange")),
            Listed(3, "CValRefSS", "Rowset Columns", 1, "TextField", ("Producer", "CXteRange"))
        ];

        var open = SnapshotTreeRowPlan.Build(nodes, CreateTableRow, toggleList: (owner, field) => toggled = (owner, field));

        open.Rows[1][1].ToggleList?.Invoke();

        var closed = SnapshotTreeRowPlan.Build(nodes,
                                               CreateTableRow,
                                               toggledLists: new HashSet<(long Owner, string Field)> { (1, "Rowset Columns") });

        Assert.Equal(((1L, "Rowset Columns"), "Rowset Columns|2 Columns|True"),
                     (toggled, string.Join("; ", closed.Rows[1].Select(r => $"{r.Label}|{r.Name}|{r.IsListCollapsed}"))));
    }

    [Fact]
    public void Offsets_Show_Where_The_Layout_Places_Each_Field_Only_When_Turned_On()
    {
        TraceTreeSnapshotNode[] nodes =
        [
            Node(1, -1, Linked, "CXteTop") with
            {
                Properties = [new TraceTreeProperty("Node Id", "0"), new TraceTreeProperty("Rows", "3")],
                FieldOffsets = new Dictionary<string, int> { ["Node Id"] = 0x0C, ["Output Columns"] = 0x20 }
            },
            Node(2, 1, Linked, "CBndOutputs", "Output Columns")
        ];

        var shown = SnapshotTreeRowPlan.Build(nodes, CreateTableRow, isOffsetVisible: true);

        var hidden = SnapshotTreeRowPlan.Build(nodes, CreateTableRow);

        Assert.Equal(("+0xC||+0x20", "||"), (DescribeOffsets(shown, 1), DescribeOffsets(hidden, 1)));
    }

    [Fact]
    public void A_List_Shows_The_Offset_Of_Its_Field_On_Its_First_Row()
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "CXteTop") with
                                              {
                                                  FieldOffsets = new Dictionary<string, int> { ["Inputs"] = 0x18 }
                                              },
                                              Node(3, 1, Linked, "CXteRange", "Inputs", 1),
                                              Node(2, 1, Linked, "CXteTableScan", "Inputs", 0)],
                                             CreateTableRow,
                                             isOffsetVisible: true);

        Assert.Equal("+0x18|", DescribeOffsets(plan, 1));
    }

    [Fact]
    public void A_Nested_Object_Shows_Its_Own_Fields_From_Its_Start_And_The_Offset_Of_Its_Field_Only_On_A_Title_Row()
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "CQScanRangeNew") with
                                              {
                                                  FieldOffsets = new Dictionary<string, int>
                                                  {
                                                      ["Range Interval"] = 0x40,
                                                      ["Seek Key"] = 0x48
                                                  }
                                              },
                                              Node(2, 1, Embedded, "CRangeInterval", "Range Interval") with
                                              {
                                                  IsNested = true,
                                                  Properties = [new TraceTreeProperty("Low", "1")],
                                                  FieldOffsets = new Dictionary<string, int> { ["Low"] = 0x08 }
                                              },
                                              Node(3, 1, Embedded, "CSeekKey", "Seek Key") with { IsNested = true }],
                                             CreateTableRow,
                                             isOffsetVisible: true);

        Assert.Equal("+0x8|+0x48", DescribeOffsets(plan, 1));
    }

    [Fact]
    public void A_Row_Leading_To_A_Box_Offers_Embed_And_An_Embedded_Row_Offers_Clear_Embed()
    {
        var requested = new List<string>();

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "KeyRangeObject") with { LayoutClass = "KeyRangeObject" },
                                              Node(2, 1, Linked, "SEBindings", "Start Key"),
                                              Node(3, 1, Embedded, "SEBindings", "End Key")],
                                             CreateTableRow,
                                             getEmbed: (c, f) => () => requested.Add($"Embed {c} {f}"),
                                             getClearEmbed: (c, f) => () => requested.Add($"Clear Embed {c} {f}"));

        foreach (var row in plan.Rows[1])
        {
            row.Embed?.Invoke();

            row.ClearEmbed?.Invoke();
        }

        Assert.Equal(["Embed KeyRangeObject Start Key", "Clear Embed KeyRangeObject End Key"], requested);
    }

    [Fact]
    public void A_Row_For_An_Object_Inside_Its_Owner_Offers_Embed()
    {
        var requested = new List<string>();

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "HeapDataSetSession") with
                                              {
                                                  LayoutClass = "HeapDataSetSession",
                                                  Properties = [new TraceTreeProperty("Row Scanner", string.Empty) { IsMember = true },
                                                                new TraceTreeProperty("Scan Flags", "0x0")]
                                              }],
                                             CreateTableRow,
                                             getEmbed: (c, f) => () => requested.Add($"Embed {c} {f}"));

        foreach (var row in plan.Rows[1])
        {
            row.Embed?.Invoke();
        }

        Assert.Equal(["Embed HeapDataSetSession Row Scanner"], requested);
    }

    [Fact]
    public void An_Embedded_Object_Drawn_As_Rows_Offers_Clear_Embed_On_The_Row_Labelled_With_Its_Field()
    {
        var requested = new List<string>();

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "KeyRangeObject") with { LayoutClass = "KeyRangeObject" },
                                              Node(2, 1, Embedded, "SEBindings", "Start Key") with
                                              {
                                                  IsNested = true,
                                                  Properties = [new TraceTreeProperty("Column Count", "2")]
                                              }],
                                             CreateTableRow,
                                             getClearEmbed: (c, f) => () => requested.Add($"Clear Embed {c} {f}"));

        var row = plan.Rows[1].Single(r => r.ClearEmbed is not null);

        row.ClearEmbed!();

        Assert.Equal(("Clear Embed KeyRangeObject Start Key", "Start Key", "Column Count", "2"),
                     (string.Join("; ", requested), row.Label, row.Name, row.Detail));
    }

    [Fact]
    public void A_Property_Breakpoint_Is_Set_On_Its_Object_And_Field()
    {
        var toggled = new List<string>();

        var plan = BuildWatched(toggled,
                                Node(1, -1, Linked, "CXteTop") with
                                {
                                    Properties =
                                    [
                                        new TraceTreeProperty("Node Id", "0"),
                                        new TraceTreeProperty("Values", "3", Index: 2)
                                    ]
                                });

        foreach (var row in plan.Rows[1])
        {
            row.Watch?.ToggleBreakpoint();
        }

        Assert.Equal(["1.Node Id[-1]", "1.Values[2]"], toggled);
    }

    [Fact]
    public void An_Embedded_Object_Breakpoint_Is_Set_On_The_Field_That_Holds_It()
    {
        var toggled = new List<string>();

        var plan = BuildWatched(toggled,
                                Node(1, -1, Linked, "LockOwner"),
                                Node(2, 1, Embedded, "Lock", "Lock"),
                                Node(3, 1, Embedded, "PageContext", "Page Context") with { IsNested = true });

        foreach (var row in plan.Rows[1])
        {
            row.Watch?.ToggleBreakpoint();
        }

        Assert.Equal(["1.Lock[-1]", "1.Page Context[-1]"], toggled);
    }

    [Fact]
    public void The_Current_Call_Sits_Under_The_Header_Of_A_Box_And_Keeps_The_Title_Row_Of_A_Nested_Object()
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "LockOwner") with
                                              {
                                                  Properties = [new TraceTreeProperty("Owner Id", "7")]
                                              },
                                              Node(2, 1, Embedded, "Lock", "Lock") with
                                              {
                                                  IsNested = true,
                                                  Properties = [new TraceTreeProperty("Resource Type", "RID")]
                                              },
                                              Node(3, 1, Embedded, "PageContext", "Page Context") with
                                              {
                                                  IsNested = true,
                                                  Properties = [new TraceTreeProperty("Slot", "3")]
                                              }],
                                             CreateTableRow,
                                             getCurrentCall: n => n.Key switch
                                             {
                                                 1 => new QueryTreeCurrentCall("GetRow", null),
                                                 2 => new QueryTreeCurrentCall(string.Empty, null),
                                                 _ => null
                                             });

        Assert.Equal("GetRow||False|0; -||False|0; -|Lock|True|1; ||False|1; -||False|1; -|Page Context|False|1",
                     string.Join("; ", plan.Rows[1].Select(r => $"{r.CurrentCall?.Name ?? "-"}|{r.Label}|{r.IsHeader}|{r.Depth}")));
    }

    [Fact]
    public void A_Nested_Object_Of_Its_Declared_Class_Puts_Its_Label_On_Its_Current_Call_With_No_Header()
    {
        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "BTreeMgr") with
                                              {
                                                  Properties = [new TraceTreeProperty("Slot", "None")]
                                              },
                                              Declared(2, 1, "PageRef", "Page Reference") with
                                              {
                                                  Properties = [new TraceTreeProperty("Search", "1:3512:103")]
                                              }],
                                             CreateTableRow,
                                             getCurrentCall: n => n.Key == 2 ? new QueryTreeCurrentCall("SearchPage", null) : null);

        var call = plan.Rows[1].Single(r => r.CurrentCall is not null);

        Assert.Equal(("Page Reference", false), (call.Label, plan.Rows[1].Exists(r => r.Name == "PageRef")));
    }

    [Theory]
    [InlineData("84", true)]
    [InlineData("", true)]
    [InlineData(null, false)]
    public void A_Current_Call_Showing_Its_Return_Takes_A_Watch_On_The_Return(string? returned, bool isWatched)
    {
        var watched = new List<string>();

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "PageRef")],
                                             CreateTableRow,
                                             getCurrentCall: _ => new QueryTreeCurrentCall("SearchPage", null) { Return = returned },
                                             getWatch: (o, f, i) =>
                                             {
                                                 watched.Add($"{o.Key}.{f}[{i}]");

                                                 return new QueryTreeWatch(false, false, () => { });
                                             });

        var call = plan.Rows[1].Single(r => r.CurrentCall is not null);

        Assert.Equal((isWatched, isWatched ? "1.Current Call + Return[-1]" : string.Empty),
                     (call.Watch is not null, string.Join(",", watched)));
    }

    [Fact]
    public void A_Nested_Object_Whose_Value_Is_Its_Record_Puts_Its_Label_On_Its_Current_Call_With_No_Header()
    {
        var record = new TraceTreeProperty("Non-Leaf Record", "1:3512:98", true, IsId: true) { ValueType = TraceTreeValueType.Record };

        var plan = SnapshotTreeRowPlan.Build([Node(1, -1, Linked, "IndexPageManager"),
                                              Declared(2, 1, "BTreeMgr", "B-Tree Manager") with
                                              {
                                                  Value = "1:3512:98",
                                                  Properties = [record]
                                              }],
                                             CreateTableRow,
                                             getCurrentCall: n => n.Key == 2 ? new QueryTreeCurrentCall("Seek", null) : null);

        var call = plan.Rows[1].Single(r => r.CurrentCall is not null);

        Assert.Equal(("B-Tree Manager", false), (call.Label, plan.Rows[1].Exists(r => r.Name == "BTreeMgr")));
    }

    private static TraceTreeSnapshotNode Node(long key,
                                              long parent,
                                              TraceTreeNodeType type,
                                              string title,
                                              string? field = null,
                                              int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };

    private static TraceTreeSnapshotNode Declared(long key, long parent, string title, string field)
        => Node(key, parent, Embedded, title, field) with { IsNested = true, IsDeclaredClass = true, ObjectClass = title };

    private static List<TraceTreeSnapshotNode> GetPageContextChain()
        =>
        [
            Node(1, -1, Linked, "IndexRowScanner"),
            Node(2, 1, Embedded, "BTreeRow", "Row"),
            Node(3, 2, Embedded, "PageContext", "Page Context") with { IsNested = true },
            Node(4, 3, Embedded, "BUF", "Buffer Descriptor")
        ];

    private static SnapshotTreeRowPlan Build(params TraceTreeSnapshotNode[] nodes)
        => SnapshotTreeRowPlan.Build(nodes,
                                     (n, depth, index, name) => new QueryTreeRow
                                     {
                                               Index = index ?? string.Empty,
                                               Name = name ?? n.Title,
                                               Detail = name is null ? n.Detail : n.Value ?? n.Title,
                                               Depth = depth
                                           });

    private static SnapshotTreeRowPlan BuildCalls(params TraceTreeSnapshotNode[] nodes)
        => SnapshotTreeRowPlan.Build(nodes,
                                     (n, depth, index, name) => new QueryTreeRow
                                     {
                                         Index = index ?? string.Empty,
                                         Name = name ?? n.Title,
                                         Depth = depth
                                     },
                                     getCurrentCall: n => n.Key == 1 ? new QueryTreeCurrentCall("GetRow", null) : null,
                                     getCallColour: n => n.IsCall ? Windows.UI.Color.FromArgb(255, 200, 220, 240) : null);

    private static SnapshotTreeRowPlan BuildOrdered(Func<string, string, int?> getOrdinal, params TraceTreeSnapshotNode[] nodes)
        => SnapshotTreeRowPlan.Build(nodes,
                                     (n, depth, index, name) => new QueryTreeRow
                                     {
                                         Index = index ?? string.Empty,
                                         Name = name ?? n.Title,
                                         Depth = depth
                                     },
                                     getCurrentCall: n => n.Key == 1 ? new QueryTreeCurrentCall("GetRow", null) : null,
                                     getOrdinal: getOrdinal);

    private static SnapshotTreeRowPlan BuildWatched(List<string> toggled, params TraceTreeSnapshotNode[] nodes)
        => SnapshotTreeRowPlan.Build(nodes,
                                     CreateTableRow,
                                     getWatch: (o, f, i) => new QueryTreeWatch(false, false, () => toggled.Add($"{o.Key}.{f}[{i}]")));

    private static TraceTreeSnapshotNode Listed(long key,
                                                string title,
                                                string field,
                                                int index,
                                                string value,
                                                params (string Name, string Value)[] cells)
        => Node(key, 1, Embedded, title, field, index) with
        {
            Value = value,
            Detail = value,
            Cells = [.. cells.Select(c => new TraceTreeProperty(c.Name, c.Value))]
        };

    private static SnapshotTreeRowPlan BuildTable(params TraceTreeSnapshotNode[] nodes)
        => SnapshotTreeRowPlan.Build(nodes, CreateTableRow);

    private static QueryTreeRow CreateTableRow(TraceTreeSnapshotNode node, int depth, string? index, string? name)
        => new()
        {
            Index = index ?? string.Empty,
            Name = name ?? node.Title,
            Detail = name is null ? node.Detail : node.Value ?? node.Title,
            Cells = [.. node.Cells.Select(c => new QueryTreeCell(c.Value))],
            Depth = depth,
            Node = node.Key
        };

    private static string DescribeTable(SnapshotTreeRowPlan plan, long node)
        => string.Join("; ",
                       plan.Rows[node].Select(r => $"{r.Label}|{r.Index}|{r.Name}|{r.Detail}|{string.Join("/", r.Cells.Select(c => c.Text))}"
                                                   + $"|{r.Depth}|{string.Join(",", r.Headings)}"));

    private static string DescribeOffsets(SnapshotTreeRowPlan plan, long node)
        => string.Join("|", plan.Rows[node].Select(r => r.OffsetText));

    private static string Describe(SnapshotTreeRowPlan plan, long node)
        => string.Join("; ", plan.Rows[node].Select(r => $"{r.Index}|{r.Name}|{r.Detail}|{r.Depth}"));

    private static string DescribeOrder(SnapshotTreeRowPlan plan, long node)
        => string.Join("; ", plan.Rows[node].Select(r => $"{r.CurrentCall?.Name ?? "-"}|{r.Name}"));

    private static string DescribeLabels(SnapshotTreeRowPlan plan, long node)
        => string.Join("; ", plan.Rows[node].Select(r => $"{GetLabels(r)}|{r.Name}|{r.Depth}|{r.IsHeader}"));

    private static string GetLabels(QueryTreeRow row)
        => string.Join("/", [.. row.OuterLabels.AsEnumerable().Reverse().Select(l => l.Text), row.Label]);
}
