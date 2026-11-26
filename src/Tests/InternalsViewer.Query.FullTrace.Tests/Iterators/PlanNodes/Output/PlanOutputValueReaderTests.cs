using System.Data;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output.Enums;
using InternalsViewer.Query.FullTrace.Replay;

namespace InternalsViewer.Query.FullTrace.Tests.Iterators.PlanNodes.Output;

[Trait("Category", "Unit")]
public class PlanOutputValueReaderTests
{
    private const ulong Entry = 0x1F4_0000_1000;

    private const ulong Data = 0x1F4_0000_2000;

    private const ulong RowSlot = 0x1F4_0000_3000;

    private const ulong Row = 0x1F4_0000_4000;

    private const ulong Frame = 0x1F4_0001_0000;

    private const ulong PageHandle = 0x1F4_0000_5000;

    private const ulong Buffer = 0x1F4_0000_6000;

    private static readonly SqlTypeInfo IntType = new(56, 0, 4, 10, 0, 0);

    private static readonly SqlTypeInfo VarcharType = new(167, 0, 100, 0, 0, 0);

    private static readonly SqlTypeInfo CharType = new(175, 0, 10, 0, 0, 0);

    [Fact]
    public void A_Variant_Result_Is_Read_Through_Its_Pointer_With_Its_Length()
    {
        var memory = new FakeTraceReplay().Write(Data, "RowClu  "u8);

        var variant = new VariantLocator(VariantLocator.Create(1, VariantStatus.Value, Data, 6));

        Assert.Equal("RowClu", PlanOutputValueReader.ReadVariant(memory, variant, SqlDbType.VarChar));
    }

    [Fact]
    public void A_Null_Variant_Result_Is_Null()
    {
        var variant = new VariantLocator(VariantLocator.Create(1, VariantStatus.Null, 0, 0));

        Assert.Equal("NULL", PlanOutputValueReader.ReadVariant(new FakeTraceReplay(), variant, SqlDbType.VarChar));
    }

    [Fact]
    public void An_Empty_Variant_Reads_As_Empty()
    {
        var variant = new VariantLocator(VariantLocator.Create(1, VariantStatus.Empty, 0, 0));

        Assert.Equal(("Empty", "Empty"),
                     (PlanOutputValueReader.ReadVariant(new FakeTraceReplay(), variant, SqlDbType.VarChar), variant.ToString()));
    }

    [Theory]
    [InlineData(1, "123.75")]
    [InlineData(0, "-123.75")]
    public void A_Decimal_Is_Read_From_The_Numeric_Held_In_The_Variant(byte sign, string expected)
    {
        byte[] numeric = [5, 18, 2, sign, 0x57, 0x30, 0, 0];

        var variant = new VariantLocator(VariantLocator.Create(1, VariantStatus.Value, BitConverter.ToUInt64(numeric), 0));

        Assert.Equal(expected, PlanOutputValueReader.ReadVariant(new FakeTraceReplay(), variant, SqlDbType.Decimal));
    }

    [Fact]
    public void A_Fixed_Variant_Result_Is_Read_Inline()
    {
        var variant = new VariantLocator(VariantLocator.Create(1, VariantStatus.Value, 42, 0));

        Assert.Equal("42", PlanOutputValueReader.ReadVariant(new FakeTraceReplay(), variant, SqlDbType.Int));
    }

    [Fact]
    public void A_Fixed_Buffer_Entry_Is_Read_Inline()
    {
        var memory = new FakeTraceReplay().Write(Entry, (byte)0).Write(Entry + 0x08, 42);

        Assert.Equal("42", PlanOutputValueReader.Read(memory, Stage(IntType, PlanOutputLinkType.BufferEntry, Entry, [])));
    }

    [Fact]
    public void A_Variable_Buffer_Entry_Is_Read_Through_Its_Pointer()
    {
        var memory = new FakeTraceReplay().Write(Entry, (byte)0)
                                          .Write(Entry + 0x08, Data)
                                          .Write(Entry + 0x10, 3UL)
                                          .Write(Data, (byte)'a')
                                          .Write(Data + 1, (byte)'b')
                                          .Write(Data + 2, (byte)'c');

        Assert.Equal("abc", PlanOutputValueReader.Read(memory, Stage(VarcharType, PlanOutputLinkType.BufferEntry, Entry, [])));
    }

    [Fact]
    public void A_Null_Status_Reads_As_Null()
    {
        var memory = new FakeTraceReplay().Write(Entry, (byte)3);

        Assert.Equal("NULL", PlanOutputValueReader.Read(memory, Stage(IntType, PlanOutputLinkType.BufferEntry, Entry, [])));
    }

    [Fact]
    public void A_Hash_Column_Is_Read_From_The_Row_In_Its_Row_Slot()
    {
        var memory = new FakeTraceReplay().Write(RowSlot, Row).Write(Row + 4, 7);

        var value = PlanOutputValueReader.Read(memory, Stage(IntType, PlanOutputLinkType.RowSlot, RowSlot, [0], 4));

        Assert.Equal("7", value);
    }

    [Fact]
    public void A_Fixed_Char_Hash_Column_Is_Read_From_The_Row()
    {
        var memory = new FakeTraceReplay().Write(RowSlot, Row).Write(Row + 4, "Row 200   "u8);

        var value = PlanOutputValueReader.Read(memory, Stage(CharType, PlanOutputLinkType.RowSlot, RowSlot, [0], 4));

        Assert.Equal("Row 200   ", value);
    }

    [Fact]
    public void A_Variable_Hash_Column_Is_Read_From_The_Variable_Part_Of_The_Row()
    {
        byte[] row = [0x30, 0x00, 0x0C, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x03, 0x00, 0x00, 0x01, 0x00, 0x18, 0x00,
                      .. "Row 1"u8];

        var memory = new FakeTraceReplay().Write(RowSlot, Row).Write(Row, row);

        var value = PlanOutputValueReader.Read(memory, Stage(VarcharType, PlanOutputLinkType.RowSlot, RowSlot, [0], -1));

        Assert.Equal("Row 1", value);
    }

    [Fact]
    public void A_Column_Without_A_Readable_Source_Has_No_Value()
    {
        var value = PlanOutputValueReader.Read(new FakeTraceReplay(), new PlanOutputStage(Data, 0, -1) { ColumnType = IntType });

        Assert.Null(value);
    }

    [Fact]
    public void A_Record_Source_Locates_The_Current_Record_On_Its_Page()
    {
        var builder = new ReplayBufferPool();

        builder.AddSighting(new TraceBufferPage(Frame, new PageAddress(1, 2728), 6, At(1)));

        var memory = new FakeTraceReplay().Write(RowSlot, Frame + 0x81);

        var record = PlanOutputValueReader.ReadRecord(memory,
                                                      builder.Build(),
                                                      At(5),
                                                      new PlanOutputStage(Data, 0, -1)
                                                      {
                                                          Record = new PlanOutputValueSource(PlanOutputLinkType.Record, RowSlot, [0], -1)
                                                      });

        Assert.Equal(new PlanOutputRecord(new TraceBufferReference(new PageAddress(1, 2728), 6, 0x81), -1), record);
    }

    [Fact]
    public void A_Record_Source_With_A_Column_Id_Locates_The_Column_By_Id()
    {
        var builder = new ReplayBufferPool();

        builder.AddSighting(new TraceBufferPage(Frame, new PageAddress(1, 2728), 6, At(1)));

        var memory = new FakeTraceReplay().Write(RowSlot, Frame + 0x81);

        var source = new PlanOutputValueSource(PlanOutputLinkType.Record, RowSlot, [0], null, 2);

        var record = PlanOutputValueReader.ReadRecord(memory, builder.Build(), At(5), new PlanOutputStage(Data, 0, -1) { Record = source });

        Assert.Equal(new PlanOutputRecord(new TraceBufferReference(new PageAddress(1, 2728), 6, 0x81), 0, 2), record);
    }

    [Fact]
    public void A_Heap_Row_Record_Is_Found_From_Its_Page_And_Slot()
    {
        var source = new PlanOutputValueSource(PlanOutputLinkType.Record, Row, [], null, 2, IsHeapRow: true);

        var stage = new PlanOutputStage(Data, 0, -1) { Record = source };

        var record = PlanOutputValueReader.ReadRecord(GetHeapRow(2), GetHeapPage(), At(5), stage);

        Assert.Equal(new PlanOutputRecord(new TraceBufferReference(new PageAddress(1, 9104), 11, 0x94), 0, 2), record);
    }

    [Fact]
    public void A_Heap_Record_Link_Gives_The_Record_At_The_Rows_Current_Slot()
    {
        var slotField = EngineLayout.Latest.HeapRow.SlotField;

        var link = new PlanOutputLink(PlanOutputLinkType.Record, Row + (ulong)slotField.Offset, At(5))
        {
            Source = Row,
            SourceOffset = slotField.Offset,
            Field = slotField
        };

        Assert.Equal(Frame + 0x7A, PlanOutputValueReader.GetRecord(GetHeapRow(1), GetHeapPage(), At(5), link));
    }

    [Fact]
    public void A_Record_Link_Gives_The_Record_Its_Row_Points_To()
    {
        var recordField = EngineLayout.Latest.Row.RecordField;

        var memory = new FakeTraceReplay().Write(Row + (ulong)recordField.Offset, Frame + 0x81);

        var link = new PlanOutputLink(PlanOutputLinkType.Record, Row + (ulong)recordField.Offset, At(5))
        {
            Source = Row,
            SourceOffset = recordField.Offset,
            Field = recordField
        };

        Assert.Equal(Frame + 0x81, PlanOutputValueReader.GetRecord(memory, TraceBufferPool.Empty, At(5), link));
    }

    private static FakeTraceReplay GetHeapRow(int slot)
    {
        var layout = EngineLayout.Latest;

        return new FakeTraceReplay().Write(Row + (ulong)layout.HeapRow.PageHandleField.Offset, PageHandle)
                                    .Write(PageHandle + (ulong)layout.PageLocation.PageHandleBufferField.Offset, Buffer)
                                    .Write(Row + (ulong)layout.HeapRow.SlotField.Offset, slot);
    }

    private static TraceBufferPool GetHeapPage()
    {
        var builder = new ReplayBufferPool();

        var page = new PageAddress(1, 9104);

        builder.AddSighting(new TraceBufferPage(Frame, page, 11, At(1), Buffer));

        builder.AddLayout(page, 11, [0x60, 0x7A, 0x94]);

        return builder.Build();
    }

    private static PlanOutputStage Stage(SqlTypeInfo type, PlanOutputLinkType sourceType, ulong address, ulong[] chain, int? offset = null)
        => new(Data, 0, -1) { ColumnType = type, Value = new PlanOutputValueSource(sourceType, address, chain, offset) };
}
