using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.History.Values;

[Trait("Category", "Unit")]
public class MemoryHistoryChangeReaderTests
{
    private const ulong First = 0x1000;

    private const ulong Second = 0x2000;

    private const ulong Third = 0x3000;

    [Fact]
    public void Data_Changes_After_The_Setup_Write_Are_Listed_For_The_Bytes_Of_The_Object_Asked_For()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(First, 0x20)],
                                                   [(2, First, Number(5)),
                                                    (3, First, Number(6)),
                                                    (4, First + 0x10, Number(1)),
                                                    (5, First + 0x10, Number(2))]);

        var block = MemoryHistoryStoreHelper.GetBlock(store, First);

        var reader = new MemoryHistoryChangeReader(store, TraceBufferPool.Empty, default, TracePosition.Unknown);

        Assert.Equal((Describe(At(3), At(5)), Describe(At(3)), Describe(At(5))),
                     (GetPositions(reader.GetDataChanges(block, First, 0)),
                      GetPositions(reader.GetDataChanges(block, First, 0x10)),
                      GetPositions(reader.GetDataChanges(block, First + 0x10, 0x10))));
    }

    [Fact]
    public void Data_Changes_From_The_End_Of_The_Window_Are_Left_Out()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(First, 0x10)],
                                                   [(2, First, Number(5)), (3, First, Number(6)), (5, First, Number(7))]);

        var reader = new MemoryHistoryChangeReader(store, TraceBufferPool.Empty, default, At(4));

        Assert.Equal(Describe(At(3)), GetPositions(reader.GetDataChanges(MemoryHistoryStoreHelper.GetBlock(store, First), First, 0)));
    }

    [Fact]
    public void A_Field_Moving_To_Another_Object_After_It_Was_Set_Up_Is_A_Reference_Change_Of_That_Field()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(First, 0x10),
                                                    MemoryHistoryStoreHelper.Block(Second, 0x10),
                                                    MemoryHistoryStoreHelper.Block(Third, 0x10)],
                                                   [Touch(Second),
                                                    Touch(Third),
                                                    (2, First, Number(Second)),
                                                    (4, First, Number(Third))]);

        var reader = new MemoryHistoryChangeReader(store, TraceBufferPool.Empty, default, TracePosition.Unknown);

        Assert.Equal((Describe(At(4)), Describe()),
                     (GetPositions(reader.GetReferenceChanges(First, At(6))), GetPositions(reader.GetReferenceChanges(First + 8, At(6)))));
    }

    [Fact]
    public void Only_Moving_To_Another_Object_After_The_Setup_Call_Is_A_Reference_Change()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(First, 0x10),
                                                    MemoryHistoryStoreHelper.Block(Second, 0x10),
                                                    MemoryHistoryStoreHelper.Block(Third, 0x10)],
                                                   [Touch(Second),
                                                    Touch(Third),
                                                    (3, First, Number(Third)),
                                                    (4, First, Number(Second)),
                                                    (12, First, Number(0)),
                                                    (14, First, Number(Second)),
                                                    (16, First, Number(Third)),
                                                    (18, First, Number(Second)),
                                                    (32, First, Number(0))],
                                                   MemoryHistoryStoreHelper.Calls((2, 6), (10, 20), (30, 40)));

        var reader = new MemoryHistoryChangeReader(store, TraceBufferPool.Empty, default, TracePosition.Unknown);

        Assert.Equal(Describe(At(16), At(18)), GetPositions(reader.GetReferenceChanges(First, At(20))));
    }

    [Fact]
    public void A_Pointer_Back_Into_Its_Own_Object_Is_Not_A_Reference_Change()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Second, 0x10),
                                                    MemoryHistoryStoreHelper.Block(Third, 0x10)],
                                                   [Touch(Third),
                                                    (2, Second, Number(Third)),
                                                    (3, Second, Number(Second + 8)),
                                                    (4, Second, Number(Third))]);

        var reader = new MemoryHistoryChangeReader(store, TraceBufferPool.Empty, default, TracePosition.Unknown);

        Assert.Equal(Describe(), GetPositions(reader.GetReferenceChanges(Second, At(6))));
    }

    [Fact]
    public void The_Write_That_Finally_Clears_A_Field_Is_Not_A_Data_Change()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(First, 0x10)],
                                                   [(2, First, Number(5)), (3, First, Number(6)), (5, First, Number(0))]);

        var reader = new MemoryHistoryChangeReader(store, TraceBufferPool.Empty, default, TracePosition.Unknown);

        Assert.Equal(Describe(At(3)), GetPositions(reader.GetDataChanges(MemoryHistoryStoreHelper.GetBlock(store, First), First, 0)));
    }

    private static string GetPositions(List<MemoryHistoryWrite> writes) => Describe([.. writes.Select(w => w.Position)]);

    private static string Describe(params TracePosition[] positions) => string.Join(", ", positions);

    private static byte[] Number(ulong value) => BitConverter.GetBytes(value);

    private static (ulong Sequence, ulong Address, byte[] Bytes) Touch(ulong address) => (1, address + 8, [1]);
}
