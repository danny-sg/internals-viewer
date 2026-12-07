using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Tabs;

[Trait("Category", "Unit")]
public class LayoutObjectReaderTests
{
    private const ulong Session = 0x1F4_0000_1000;

    private const ulong Bindings = 0x1F4_0000_8000;

    private const ulong Expressions = 0x1F4_0001_0000;

    private const ulong StorageReference = 0x1F4_0002_0000;

    private const int SessionSize = 0xB90;

    private static readonly EngineLayout Layout = EngineLayout.Latest;

    private static readonly MemoryField HeapRowField = Layout.GetStructure("HeapDataSetSession").Get("Heap Row");

    private static readonly MemoryField FragmentField = Layout.GetStructure("HeapRowObject").Get("Fragment");

    private static readonly MemoryStructure Fragment = Layout.GetStructure("HeapFragment");

    [Fact]
    public void An_Object_Reads_Its_Embedded_Objects_With_Their_Own_Fields()
    {
        var memory = new FakeTraceReplay().Write(Session + (ulong)(HeapRowField.Offset + Layout.HeapRow.SlotField.Offset), 7);

        var session = ReadSession(memory);

        var row = session.Children.Single(c => c.Name == "Heap Row");

        var fragment = row.Children.Single(c => c.Name == "Fragment 0");

        Assert.Equal(("HeapRowObject", Session + (ulong)HeapRowField.Offset, "HeapFragment", row.Address + (ulong)FragmentField.Offset),
                     (row.Type, row.Address, fragment.Type, fragment.Address));

        Assert.Equal(7UL, fragment.Rows[0][fragment.Fields.IndexOf(Fragment.Get("Slot"))]);
    }

    [Fact]
    public void An_Embedded_Field_Holds_The_Address_Of_Its_Object()
    {
        var session = ReadSession(new FakeTraceReplay());

        Assert.Equal(Session + (ulong)HeapRowField.Offset, session.Rows[0][session.Fields.IndexOf(HeapRowField)]);
    }

    [Fact]
    public void An_Address_Inside_An_Embedded_Object_Finds_That_Object_And_Field()
    {
        var session = ReadSession(new FakeTraceReplay());

        var found = session.Find(Session + (ulong)(HeapRowField.Offset + Layout.HeapRow.SlotField.Offset));

        Assert.NotNull(found);

        Assert.Equal(("Fragment 0", found.Value.Object.Fields.IndexOf(Fragment.Get("Slot"))), (found.Value.Object.Name, found.Value.Row));
    }

    [Fact]
    public void An_Address_Outside_The_Object_Finds_Nothing()
        => Assert.Null(ReadSession(new FakeTraceReplay()).Find(Session + SessionSize));

    [Fact]
    public void A_Row_Tab_Reads_One_Row_Per_Element_And_Finds_The_Element()
    {
        var binding = Layout.GetStructure("ColumnBinding");

        var stride = binding.Size;

        var ordinal = binding.Get("Ordinal");

        var memory = new FakeTraceReplay().Write(Bindings + (ulong)(2 * stride + ordinal.Offset), (ushort)3);

        var tab = new MemoryTab("Column Bindings", "ColumnBinding", MemoryTabLayout.Row);

        var array = LayoutObjectReader.Read(memory, tab, Bindings, 3 * stride);

        Assert.Equal((3, 3UL), (array.Rows.Count, array.Rows[2][array.Fields.IndexOf(ordinal)]));

        Assert.Equal(2, array.Find(Bindings + (ulong)(2 * stride + ordinal.Offset))?.Row);
    }

    [Fact]
    public void A_Trailing_Array_Shares_The_Element_Count_And_Follows_The_Elements()
    {
        var stride = Layout.GetStructure("ColumnBinding").Size;

        var trailing = Layout.GetStructure("ColumnBindingInfrequent").Size;

        var tab = new MemoryTab("Column Bindings", "ColumnBinding", MemoryTabLayout.Row, "ColumnBindingInfrequent");

        var array = LayoutObjectReader.Read(new FakeTraceReplay(), tab, Bindings, 2 * (stride + trailing));

        var infrequent = Assert.Single(array.Children);

        Assert.Equal((2, "Infrequent Data", 2, Bindings + (ulong)(2 * stride)),
                     (array.Rows.Count, infrequent.Name, infrequent.Rows.Count, infrequent.Address));

        Assert.Same(infrequent, array.Find(Bindings + (ulong)(2 * stride + trailing))?.Object);
    }

    [Fact]
    public void A_Pointer_Found_In_An_Object_Becomes_A_Field_Named_By_Its_Offset_In_The_Innermost_Object()
    {
        var heapRow = (ulong)HeapRowField.Offset;

        var session = ReadSession(new FakeTraceReplay(), [Session + 0x158, Session + heapRow + 0x08]);

        Assert.Equal(0x158, session.Fields.Single(f => f.Name == "Pointer+0x158").Offset);

        Assert.Equal(0x08, session.Children.Single(c => c.Name == "Heap Row").Fields.Single(f => f.Name == "Pointer+0x8").Offset);
    }

    [Fact]
    public void A_Pointer_Inside_A_Known_Field_Adds_No_Field()
    {
        var offset = Fragment.Get("Page Handle").Offset;

        var session = ReadSession(new FakeTraceReplay(), [Session + (ulong)(HeapRowField.Offset + FragmentField.Offset + offset)]);

        var fragment = session.Children.Single(c => c.Name == "Heap Row").Children.Single(c => c.Name == "Fragment 0");

        Assert.DoesNotContain(fragment.Fields, f => f.Name == $"Pointer+0x{offset:X}");
    }

    [Fact]
    public void An_Address_Between_Fields_Finds_The_Object_But_No_Field()
    {
        var session = ReadSession(new FakeTraceReplay(), [Session + 0x158]);

        Assert.Equal((session, -1), session.Find(Session + 0x160));
    }

    [Fact]
    public void A_Block_Of_Objects_Of_The_Tab_Class_Reads_As_An_Array()
    {
        var pool = ReadExpressions(2);

        Assert.Equal(["Operator[0]", "Child Count[0]", "Children[0]", "Operator[1]", "Child Count[1]", "Children[1]"],
                     pool.Fields.Select(f => f.Name));
    }

    [Fact]
    public void Each_Element_Of_An_Array_Block_Is_An_Indexed_Child()
    {
        var pool = ReadExpressions(2);

        Assert.Equal([("COptExpr[0]", Expressions), ("COptExpr[1]", Expressions + 0xB0)], pool.Children.Select(c => (c.Name, c.Address)));
    }

    [Fact]
    public void A_Block_That_Is_Not_A_Whole_Number_Of_Elements_Keeps_Its_Embedded_Objects()
    {
        var block = LayoutObjectReader.Read(new FakeTraceReplay(),
                                            new MemoryTab("Expression", "COptExpr", MemoryTabLayout.Column),
                                            Expressions,
                                            0xB0 + 0x40,
                                            embedded: [new EmbeddedObject(Expressions + 0xB0, "COptExpr", 0x40)]);

        Assert.DoesNotContain(block.Fields, f => f.Name.EndsWith(']'));
    }

    [Fact]
    public void An_Object_Found_Inside_A_Block_Is_A_Byte_Field_Named_By_Its_Class()
    {
        var block = ReadBlock([], [new EmbeddedObject(Session + 0x48, "CMxcContainer", 0x20)]);

        var field = Assert.Single(block.Fields);

        Assert.Equal(("CMxcContainer", 0x48, 0x20, true, null), (field.Name, field.Offset, field.Length, field.IsBytes, field.Structure));

        Assert.Equal(Session + 0x48, block.Rows[0][0]);

        Assert.Empty(block.Children);
    }

    [Fact]
    public void A_Pointer_Inside_An_Object_Found_Inside_A_Block_Keeps_Its_Own_Field()
    {
        var block = ReadBlock([Session + 0x58], [new EmbeddedObject(Session + 0x48, "CMxcContainer", 0x20)]);

        Assert.Equal(["CMxcContainer", "Pointer+0x58"], block.Fields.Select(f => f.Name));
    }

    [Fact]
    public void An_Object_Found_Inside_A_Block_Ends_Where_The_Next_Pointer_Starts()
    {
        var block = ReadBlock([Session + 0x58], [new EmbeddedObject(Session + 0x48, "CMxcContainer", 0x20)]);

        Assert.Equal(0x10, block.Fields.Single(f => f.Name == "CMxcContainer").Length);
    }

    [Fact]
    public void An_Object_Found_Inside_A_Block_Ends_Where_The_Next_Object_Starts()
    {
        var block = ReadBlock([],
                              [
                                  new EmbeddedObject(Session + 0x48, "CMxcContainer", 0x40),
                                  new EmbeddedObject(Session + 0x60, "HeapShortRecord", 0x10)
                              ]);

        Assert.Equal([("CMxcContainer", 0x18), ("HeapShortRecord", 0x10)], block.Fields.Select(f => (f.Name, f.Length)));
    }

    [Fact]
    public void A_Pointer_At_The_Start_Of_An_Object_Found_Inside_A_Block_Takes_The_Name_Of_The_Object()
    {
        var block = ReadBlock([Session + 0x48, Session + 0x58], [new EmbeddedObject(Session + 0x48, "CMxcContainer", 0x20)]);

        Assert.Equal([("CMxcContainer", 0x48, 8, false), ("Pointer+0x58", 0x58, 8, false)],
                     block.Fields.Select(f => (f.Name, f.Offset, f.Length, f.IsBytes)));
    }

    [Fact]
    public void A_Named_Pointer_At_The_Start_Of_An_Object_Found_Inside_A_Block_Keeps_Its_Name()
    {
        var block = LayoutObjectReader.Read(new FakeTraceReplay(),
                                            "Block",
                                            [],
                                            Session,
                                            0x100,
                                            [Session + 0x48, Session + 0x58],
                                            [new EmbeddedObject(Session + 0x48, "CMxcContainer", 0x20)],
                                            new Dictionary<ulong, string> { [Session + 0x48] = "Vtable" });

        Assert.Equal([("CMxcContainer", 0x48, 0x10, true), ("Vtable", 0x48, 8, false), ("Pointer+0x58", 0x58, 8, false)],
                     block.Fields.Select(f => (f.Name, f.Offset, f.Length, f.IsBytes)));
    }

    [Fact]
    public void A_Pointer_Slot_Given_A_Name_Takes_That_Name()
    {
        var block = LayoutObjectReader.Read(new FakeTraceReplay(),
                                            "Block",
                                            [],
                                            Session,
                                            0x100,
                                            [Session, Session + 0x10],
                                            pointerNames: new Dictionary<ulong, string> { [Session] = "Vtable" });

        Assert.Equal(["Vtable", "Pointer+0x10"], block.Fields.Select(f => f.Name));
    }

    [Fact]
    public void An_Object_Found_Inside_A_Block_Reads_Its_Fields_When_Its_Layout_Is_Known()
    {
        var size = Layout.GetKnownSize("HeapRowObject");

        var block = LayoutObjectReader.Read(new FakeTraceReplay(),
                                            "Block",
                                            [],
                                            Session,
                                            0x40 + size,
                                            embedded: [new EmbeddedObject(Session + 0x40, "HeapRowObject", 0)]);

        var row = Assert.Single(block.Children);

        Assert.Equal(("HeapRowObject", Session + 0x40, size), (row.Type, row.Address, row.Size));

        Assert.Contains(row.Fields, f => f is { Name: "Fragment 0", Structure: "HeapFragment" });
    }

    [Fact]
    public void An_Object_The_Layout_Already_Declares_Is_Not_Added_Again()
    {
        var session = ReadSession(new FakeTraceReplay(),
                                  embedded: [new EmbeddedObject(Session + (ulong)HeapRowField.Offset, "HeapRowObject", 0)]);

        Assert.Equal(HeapRowField, Assert.Single(session.Fields, f => f.Offset == HeapRowField.Offset));
    }

    [Fact]
    public void A_Storage_Column_Reads_Its_Column_Info_With_The_Type_And_Column_Id()
    {
        var columnInfo = (ulong)Layout.GetStructure("CValRefSS").Get("Column Info").Offset;

        var memory = new FakeTraceReplay().Write(StorageReference + columnInfo, Convert.FromHexString("A7030000A7000000FFFFFFFFFFFFFFFF"))
                                          .Write(StorageReference + (ulong)Layout.ColumnReference.StorageColumnIdField.Offset, 2);

        var reference = LayoutObjectReader.Read(memory,
                                                new MemoryTab("Column Reference", "CValRefSS", MemoryTabLayout.Column),
                                                StorageReference,
                                                Layout.GetKnownSize("CValRefSS"));

        var column = Assert.Single(reference.Children);

        var type = column.Fields.IndexOf(Layout.TypeInfo.TypeField);

        Assert.Equal(("CColumnInfo", StorageReference + columnInfo, "varchar NOT NULL", 2UL),
                     (column.Type,
                      column.Address,
                      column.Fields[type].Format?.GetText(Layout, column.Rows[0][type] ?? 0),
                      column.Rows[0][column.Fields.FindIndex(f => f.Name == "Column Id")]));
    }

    private static LayoutObject ReadExpressions(int count)
        => LayoutObjectReader.Read(new FakeTraceReplay(),
                                   new MemoryTab("Expression", "COptExpr", MemoryTabLayout.Column),
                                   Expressions,
                                   count * 0xB0,
                                   embedded: [.. Enumerable.Range(1, count - 1).Select(Expression)]);

    private static EmbeddedObject Expression(int index) => new(Expressions + (ulong)(index * 0xB0), "COptExpr", 0xB0);

    private static LayoutObject ReadBlock(List<ulong> pointers, IReadOnlyList<EmbeddedObject> embedded)
        => LayoutObjectReader.Read(new FakeTraceReplay(), "Block", [], Session, 0x100, pointers, embedded);

    private static LayoutObject ReadSession(FakeTraceReplay memory,
                                            List<ulong>? pointers = null,
                                            IReadOnlyList<EmbeddedObject>? embedded = null)
        => LayoutObjectReader.Read(memory,
                                   new MemoryTab("Heap Data Set Session", "HeapDataSetSession", MemoryTabLayout.Column),
                                   Session,
                                   SessionSize,
                                   pointers,
                                   embedded);
}
