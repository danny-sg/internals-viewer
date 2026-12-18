using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts;

[Trait("Category", "Unit")]
public class EngineLayoutTests
{
    private const ulong Iterator = 0x1F4_0000_1000;

    private const ulong PlanObject = 0x1F4_0000_2000;

    private const string LayoutPrefix = "layout_";

    private const string Latest = "layout_17_0_0_0";

    [Theory]
    [InlineData(16, 0, 1210, 3, "layout_16_0_0_0")]
    [InlineData(17, 0, 5015, 4, "layout_17_0_0_0")]
    [InlineData(18, 0, 100, 1, "layout_17_0_0_0")]
    public void A_Server_Version_Uses_The_Layout_Whose_Range_Holds_It(int major, int minor, int build, int revision, string expected)
        => Assert.Equal(expected, EngineLayout.Get(new Version(major, minor, build, revision)).Name);

    [Theory]
    [InlineData("CValHash", "Virtual Table,Record Offset,Slot,Partition,Accessor,Reference")]
    [InlineData("CValSSTable", "Virtual Table,Rowset,Slot,Accessor")]
    [InlineData("CValHashCachedSwitch", "Virtual Table,Value,Cached Status,Cached Type,Cached Value,Cached Length,Reference")]
    [InlineData("CEsExec",
                "Evaluator,Program,Evaluation Stack,Current Instruction,Operand Values,Direct Values,Temporary Buffers,Execution Context,"
                + "Query Execution Context,Row Context")]
    [InlineData("CEsComp",
                "Instruction Count,Maximum Stack Depth,Instructions,Operands,Operand Count,Direct Operand Count,Direct Operand Bitmap,"
                + "Evaluation Type")]
    [InlineData("CQScanTopNew", "Inputs,Plan Object,Execution Context,With Ties,Rows Remaining,Top Count,Top Count Expression")]
    [InlineData("CQScanUnknown", "")]
    public void A_Class_Has_Its_Own_Fields_And_Its_Base_Classes_Fields(string className, string expected)
        => Assert.Equal(expected, string.Join(",", EngineLayout.Latest.GetFields(className).Select(f => f.Name)));

    [Theory]
    [InlineData("CXStmtSelect", true)]
    [InlineData("CQScanFilterNew", true)]
    [InlineData("CSQLCollation", false)]
    [InlineData("CQScanUnknown", false)]
    public void A_Class_Has_Fields_When_It_Or_A_Base_Class_Declares_Them(string className, bool expected)
        => Assert.Equal(expected, EngineLayout.Latest.HasFields(className));

    [Fact]
    public void Checking_A_Class_Chain_Does_Not_Allocate()
    {
        var layout = EngineLayout.Latest;

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            layout.IsClass("TCValSSInRowExprFilter<165,0,0>", "CVal");

            layout.IsClass("CQScanCountStarNew", "CQScanStreamAggregateNew");

            layout.IsClass("RowsetSorted", "DatasetSession");

            layout.HasFields("TCValSSInRowExprFilter<165,0,0>");

            layout.ResolveClass("CQScanStreamAggregateNew", "CQScanCountStarNew");
        });

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void The_Fields_Of_A_Class_Are_Read_Once()
    {
        var layout = EngineLayout.Get(new Version(17, 0, 5015, 4));

        Assert.Same(layout.GetFields("CEsExec"), layout.GetFields("CEsExec"));
    }

    [Fact]
    public void Checking_A_Field_With_No_Condition_Does_Not_Allocate()
    {
        var layout = EngineLayout.Get(new Version(17, 0, 5015, 4));

        var field = layout.GetStructure("CEsExec").Get("Operand Values");

        Assert.Equal(0, AllocationHelper.GetAllocatedBytes(() => layout.IsPresent("CEsExec", field, null!, 0)));
    }

    [Fact]
    public void A_Template_Instance_Uses_The_Lines_For_Its_Template()
        => Assert.Equal((true, "Virtual Table,HoBt Id,Accessor,Rowset"),
                        (EngineLayout.Latest.IsClass("TCValSSInRowExprFilter<165,0,0>", "CVal"),
                         string.Join(",", EngineLayout.Latest.GetFields("TCValSSInRowExprFilter<165,0,0>").Select(f => f.Name))));

    [Fact]
    public void A_Sort_Reads_Its_Rowset_As_Either_Sort_Rowset_And_Other_Rowset_Scans_Do_Not()
        => Assert.Equal(("IRowset", true, true, "RowsetNewSS"),
                        (EngineLayout.Latest.GetFields("CQScanTopSortNew").Single(f => f.Name == "Rowset").Target,
                         EngineLayout.Latest.IsClass("RowsetSorted", "IRowset"),
                         EngineLayout.Latest.IsClass("RowsetTopN", "IRowset"),
                         EngineLayout.Latest.GetFields("CQScanRangeNew").Single(f => f.Name == "Rowset").Target));

    [Theory]
    [InlineData(16)]
    [InlineData(17)]
    public void A_Sort_Reads_Its_Rowset_From_The_Same_Offset_As_Every_Rowset_Scan(int major)
    {
        var layout = EngineLayout.Get(new Version(major, 0, 0, 0));

        Assert.Equal(layout.RowsetIterator.RowsetField.Offset, layout.GetFields("CQScanTopSortNew").Single(f => f.Name == "Rowset").Offset);
    }

    [Fact]
    public void A_Count_Star_Iterator_Is_A_Stream_Aggregate_With_The_Iterator_Inputs()
        => Assert.Equal((true, true),
                        (EngineLayout.Latest.IsClass("CQScanCountStarNew", "CQScanStreamAggregateNew"),
                         EngineLayout.Latest.GetFields("CQScanCountStarNew").Any(f => f.Name == "Inputs")));

    [Theory]
    [InlineData("HeapDataSetSession")]
    [InlineData("IndexDataSetSession")]
    public void A_Base_Class_Named_Only_By_Its_Derived_Classes_Is_A_Class(string className)
        => Assert.Equal((true, "DatasetSession"),
                        (EngineLayout.Latest.IsClass(className, "DatasetSession"),
                         EngineLayout.Latest.GetFields("RowsetNewSS").Single(f => f.Name == "Data Set Session").Target));

    [Theory]
    [InlineData("CValRefComp", "CValRefOrdinal", "CValRefOrdinal")]
    [InlineData("CValRefComp", "CValRefOrdinalEx", "CValRefOrdinal")]
    [InlineData("CValExec", "CValHashCachedSwitch", "CValHashCachedSwitch")]
    [InlineData("CValRefComp", "CValRefComp", "CValRefComp")]
    [InlineData("CValRefComp", "CValRefSS", "CValRefComp")]
    [InlineData("CValRefOrdinal", null, "CValRefOrdinal")]
    public void A_Base_Class_Label_Resolves_To_The_Nearest_Vtable_Class_With_Fields(string label, string? vtableClass, string expected)
        => Assert.Equal(expected, EngineLayout.Latest.ResolveClass(label, vtableClass));

    [Fact]
    public void A_Repeated_Field_Is_Expanded_Into_Its_Elements()
    {
        var runs = EngineLayout.Latest.SortDescriptor.RunFields;

        Assert.Equal((32, "Run 1", runs[0].Offset + 8), (runs.Count, runs[1].Name, runs[1].Offset));
    }

    [Fact]
    public void An_Unknown_Version_Uses_The_Latest_Layout()
        => Assert.Same(EngineLayout.Latest, EngineLayout.Get(null));

    [Fact]
    public void Every_Layout_File_Has_The_Same_Fields()
    {
        var layouts = ReadResources().ToDictionary(r => r.Name, r => GetKeys(r.Text));

        var expected = layouts.Values.First();

        Assert.All(layouts, l => Assert.Equal(expected, l.Value));
    }

    [Fact]
    public void A_Version_Range_With_Wildcards_Covers_Every_Build_In_It()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var lines = text.ReplaceLineEndings("\n").Split('\n');

        lines[0] = "Version|16.0.4100.0-16.0.*";

        var layout = EngineLayoutReader.Read("Test", new StringReader(string.Join('\n', lines)));

        Assert.Equal(new Version(16, 0, 4100, 0), layout.MinimumVersion);
        Assert.Equal(new Version(16, 0, int.MaxValue, int.MaxValue), layout.MaximumVersion);
    }

    [Fact]
    public void A_Field_Whose_Type_Is_A_Structure_Embeds_That_Structure()
    {
        var field = EngineLayout.Latest.GetStructure("HeapDataSetSession").Get("Heap Row");

        Assert.Equal(("HeapRowObject", false), (field.Structure, field.IsPointer));
    }

    [Fact]
    public void A_Field_Path_Names_The_Field_At_An_Offset_Through_Embedded_Objects()
    {
        var layout = EngineLayout.Latest;

        var heapRow = layout.GetStructure("HeapDataSetSession").Get("Heap Row").Offset;

        var slot = heapRow + layout.HeapRow.SlotField.Offset;

        Assert.Equal(("Heap Row", "Heap Row.Primary.Slot", null),
                     (layout.GetFieldPath("HeapDataSetSession", heapRow),
                      layout.GetFieldPath("HeapDataSetSession", slot),
                      layout.GetFieldPath("HeapDataSetSession", heapRow + 1)));
    }

    [Fact]
    public void A_Field_Is_Found_From_Any_Offset_Inside_It_Through_Embedded_Objects()
    {
        var layout = EngineLayout.Latest;

        var heapRow = layout.GetStructure("HeapDataSetSession").Get("Heap Row").Offset;

        var slot = heapRow + layout.HeapRow.SlotField.Offset;

        var found = layout.FindField("HeapDataSetSession", slot + 2);

        Assert.Equal(("Heap Row.Primary.Slot", slot, 4), (found?.Path, found?.Offset, found?.Field.Length));
    }

    [Fact]
    public void An_Offset_Outside_Every_Field_Finds_No_Field()
        => Assert.Null(EngineLayout.Latest.FindField("CQScanUnknown", 0));

    [Theory]
    [InlineData("layout_16_0_0_0", 0x30, 0x40, 0x50)]
    [InlineData("layout_17_0_0_0", 0x38, 0x48, 0x58)]
    public void A_Storage_Column_Reads_Its_Type_And_Column_Id_Through_Its_Column_Info(string name,
                                                                                      int type,
                                                                                      int details,
                                                                                      int columnId)
    {
        var reference = EngineLayout.All.Single(l => l.Name == name).ColumnReference;

        Assert.Equal((type, details, columnId),
                     (reference.StorageTypeField.Offset, reference.StorageTypeDetailsField.Offset, reference.StorageColumnIdField.Offset));
    }

    [Theory]
    [InlineData("layout_16_0_0_0", 0xFFFFFFFFUL, "None")]
    [InlineData("layout_17_0_0_0", 0xFFFFFFFFUL, "None")]
    [InlineData("layout_17_0_0_0", 111UL, "111")]
    public void A_B_Tree_Manager_Slot_Reads_As_None_When_It_Holds_No_Entry(string name, ulong value, string expected)
    {
        var layout = EngineLayout.All.Single(l => l.Name == name);

        Assert.Equal(expected, layout.GetStructure("BTreeMgr").Get("Slot").Format?.GetText(layout, value));
    }

    [Theory]
    [InlineData("layout_16_0_0_0")]
    [InlineData("layout_17_0_0_0")]
    public void A_Merge_Join_Key_Comparison_Reads_As_A_Signed_Number(string name)
    {
        var layout = EngineLayout.All.Single(l => l.Name == name);

        Assert.Equal("-1", layout.GetStructure("CQScanMergeJoinNew").Get("Key Comparison").Format?.GetText(layout, 0xFFFFFFFFUL));
    }

    [Fact]
    public void A_Field_Whose_Type_Is_Not_A_Structure_Is_Refused()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var reader = new StringReader(text + "BUF|Extra|0xB8|8|Missing||\n");

        Assert.Throws<InvalidDataException>(() => EngineLayoutReader.Read("Test", reader));
    }

    [Fact]
    public void A_Field_Whose_Type_Starts_With_A_Star_Is_A_Pointer_To_That_Structure()
    {
        var field = EngineLayout.Latest.GetStructure("CEsComp").Get("Instructions");

        Assert.Equal(("CXCodeInst", null, true), (field.Target, field.Structure, field.IsPointer));
    }

    [Fact]
    public void A_Field_Whose_Type_Is_Function_Is_A_Pointer_To_Code()
    {
        var field = EngineLayout.Latest.GetStructure("CXCodeInst").Get("Handler");

        Assert.Equal((true, true, null), (field.IsFunction, field.IsPointer, field.Structure));
    }

    [Fact]
    public void A_Field_Whose_Type_Is_Text_Is_A_Pointer_To_Text()
    {
        var field = EngineLayout.Latest.GetStructure("CObjName").Get("Name");

        Assert.Equal((true, true, null, "Text"), (field.IsText, field.IsPointer, field.Structure, EngineLayoutReader.GetFieldType(field)));
    }

    [Fact]
    public void A_Field_Whose_Type_Is_A_Pointer_Array_Is_A_Pointer_To_Pointers()
    {
        var field = EngineLayout.Latest.GetStructure("CEsExec").Get("Direct Values");

        Assert.Equal((true, true, null, null, "Pointer[]"),
                     (field.IsPointerArray, field.IsPointer, field.Structure, field.Target, EngineLayoutReader.GetFieldType(field)));
    }

    [Fact]
    public void An_Object_Array_Reads_Its_Target_And_Count_Field()
    {
        var instructions = EngineLayout.Latest.GetStructure("CEsComp").Get("Instructions");

        var bindings = EngineLayout.Latest.GetStructure("AccBindings").Get("Column Bindings");

        Assert.Equal((true, false, "CXCodeInst", null, "*ColumnBinding[Column Count]"),
                     (instructions.IsObjectArray,
                      instructions.IsArray,
                      instructions.Target,
                      instructions.CountField,
                      EngineLayoutReader.GetFieldType(bindings)));
    }

    [Fact]
    public void A_Linked_List_Reads_Its_Target_And_The_Field_That_Leads_Each_Object_To_The_Next()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var layout = EngineLayoutReader.Read("Test", new StringReader(text + "BUF|Extra|0xB8|8|*LockOwner(Next Transaction Lock)||\n"));

        var field = layout.GetStructure("BUF").Get("Extra");

        Assert.Equal(("LockOwner", "Next Transaction Lock", false, false, "*LockOwner(Next Transaction Lock)"),
                     (field.Target, field.NextField, field.IsArray, field.IsObjectArray, EngineLayoutReader.GetFieldType(field)));
    }

    [Fact]
    public void A_Field_Whose_Count_Is_Empty_Brackets_Is_One_Field_Repeated_To_The_End_Of_Its_Block()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var layout = EngineLayoutReader.Read("Test", new StringReader(text + "BUF|Extra|0xB8|8|Pointer|[]|\nBUF|Pair|0xC0|4|Number|2|\n"));

        var structure = layout.GetStructure("BUF");

        Assert.Equal((true, 0xB8, 1, false, 2),
                     (structure.Get("Extra").IsRepeated,
                      structure.Get("Extra").Offset,
                      structure.GetAll("Extra").Count,
                      structure.GetAll("Pair")[0].IsRepeated,
                      structure.GetAll("Pair").Count));
    }

    [Fact]
    public void A_Linked_List_Whose_Next_Field_Its_Class_Does_Not_Declare_Is_Refused()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var reader = new StringReader(text + "BUF|Extra|0xB8|8|*LockOwner(Missing)||\n");

        Assert.Throws<InvalidDataException>(() => EngineLayoutReader.Read("Test", reader));
    }

    [Fact]
    public void An_Object_Array_Of_A_Class_Without_A_Size_Is_Refused()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var reader = new StringReader(text + "BUF|Extra|0xB8|8|*RowsetNewSS[]||\n");

        Assert.Throws<InvalidDataException>(() => EngineLayoutReader.Read("Test", reader));
    }

    [Fact]
    public void A_When_Line_Makes_A_Field_Depend_On_Another_Field_Of_Its_Class()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var layout = EngineLayoutReader.Read("Test", new StringReader(text + "When|CEsExec|Program|Evaluator\n"));

        Assert.Equal(("Evaluator", null), (layout.GetStructure("CEsExec").Get("Program").Condition,
                                          layout.GetStructure("CEsExec").Get("Operand Values").Condition));
    }

    [Fact]
    public void A_When_Line_For_A_Field_Its_Class_Does_Not_Declare_Is_Refused()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var reader = new StringReader(text + "When|CEsExec|Program|Missing\n");

        Assert.Throws<InvalidDataException>(() => EngineLayoutReader.Read("Test", reader));
    }

    [Fact]
    public void A_Bitmap_Field_Points_At_One_Bit_For_Each_Item_Its_Count_Field_Counts()
    {
        var field = EngineLayout.Latest.GetStructure("Expression").Get("Direct Operand Bitmap");

        Assert.Equal((MemoryFieldDecoder.Bitmap, "Operand Count", "Bitmap[Operand Count]", "01011000"),
                     (field.Decoder, field.CountField, EngineLayoutReader.GetFieldType(field), MemoryFieldFormat.GetBitmapText([0x1A])));
    }

    [Fact]
    public void A_Pointer_To_An_Unknown_Structure_Is_Refused()
    {
        var text = ReadResources().Single(r => r.Name.StartsWith(Latest, StringComparison.Ordinal)).Text;

        var reader = new StringReader(text + "BUF|Extra|0xB8|8|*Missing||\n");

        Assert.Throws<InvalidDataException>(() => EngineLayoutReader.Read("Test", reader));
    }

    [Fact]
    public void A_Layout_File_Without_A_Version_Is_Refused()
    {
        var reader = new StringReader("Type|Name|Offset|Length|Field Type|Writers");

        Assert.Throws<InvalidDataException>(() => EngineLayoutReader.Read("Test", reader));
    }

    [Fact]
    public void A_Trace_Without_A_Version_Uses_The_Layout_Where_Its_Iterators_Hold_Their_Plan_Objects()
    {
        var store = Build([Block(Iterator, 0x100)], [(2, Iterator + 0x48, BitConverter.GetBytes(PlanObject))]);

        var layout = EngineLayout.Find(store, [new IteratorPlanNode(Iterator, PlanObject, 0, 0, 0)]);

        Assert.Equal("layout_16_0_0_0", layout.Name);
    }

    [Fact]
    public void A_Trace_With_No_Iterator_Memory_Uses_The_Latest_Layout()
        => Assert.Same(EngineLayout.Latest, EngineLayout.Find(Build([], []), [new IteratorPlanNode(Iterator, PlanObject, 0, 0, 0)]));

    private static IEnumerable<(string Name, string Text)> ReadResources()
    {
        foreach (var name in DefinitionFile.GetFileNames().Where(n => n.StartsWith(LayoutPrefix, StringComparison.Ordinal)))
        {
            yield return (name, DefinitionFile.ReadText(name));
        }
    }

    private static HashSet<(string Type, string Name)> GetKeys(string text)
        => [.. text.ReplaceLineEndings("\n")
                   .Split('\n')
                   .Select(l => l.Split('|'))
                   .Where(c => c.Length > 2 && c[0] != "Type")
                   .Select(c => (c[0], c[1]))];
}
