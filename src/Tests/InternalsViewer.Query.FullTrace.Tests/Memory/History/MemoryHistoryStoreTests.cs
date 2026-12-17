using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.History;

[Trait("Category", "Unit")]
public class MemoryHistoryStoreTests
{
    private const ulong Owned = 0x2000;

    [Fact]
    public void A_Range_Reads_Its_Value_At_The_Start_And_After_Each_Write_That_Covers_It()
    {
        var store = Build([Block(Owned, 0x40)],
                          [(2, Owned + 8, BitConverter.GetBytes(0x1111_1111_1111_1111UL)),
                           (3, Owned + 0x20, BitConverter.GetBytes(0x9999UL)),
                           (5, Owned + 8, BitConverter.GetBytes(0x2222_2222_2222_2222UL)),
                           (6, Owned, BitConverter.GetBytes(0x8888U)),
                           (7, Owned + 0xC, BitConverter.GetBytes(0x3333_3333U))]);

        var values = store.GetRangeValues(GetBlock(store, Owned), 8, sizeof(ulong), At(4), At(10));

        Assert.Equal([(At(4), 0x1111_1111_1111_1111UL), (At(5), 0x2222_2222_2222_2222UL), (At(7), 0x3333_3333_2222_2222UL)],
                     values.Select(v => (v.Position, BitConverter.ToUInt64(v.Value!))));
    }

    [Fact]
    public void A_Range_Has_No_Value_Until_Every_Byte_Of_It_Has_Been_Written()
    {
        var store = Build([Block(Owned, 0x40)],
                          [(2, Owned + 8, BitConverter.GetBytes(0x1111_1111U)),
                           (5, Owned + 0xC, BitConverter.GetBytes(0x2222_2222U))]);

        var values = store.GetRangeValues(GetBlock(store, Owned), 8, sizeof(ulong), At(4), At(10));

        Assert.Equal([(At(4), (ulong?)null), (At(5), 0x2222_2222_1111_1111UL)],
                     values.Select(v => (v.Position, v.Value is { } value ? BitConverter.ToUInt64(value) : (ulong?)null)));
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(6, 8)]
    [InlineData(13, 3)]
    [InlineData(0x3C, 8)]
    public void Each_Value_Of_A_Range_Is_What_A_Read_Of_The_Block_Gives_At_Its_Position(int offset, int length)
    {
        var random = new Random(17);

        var writes = Enumerable.Range(0, 200)
                               .Select(i => ((ulong)(i + 2),
                                             Owned + (ulong)random.Next(0, 0x40 - 4),
                                             BitConverter.GetBytes(random.Next())[..random.Next(1, 5)]))
                               .ToArray();

        var store = Build([Block(Owned, 0x40)], writes);

        var values = store.GetRangeValues(GetBlock(store, Owned), offset, length, At(60), At(150));

        var read = values.Select(v => (v.Position, ReadValue(store, Owned + (ulong)offset, length, v.Position))).ToList();

        Assert.Equal(read.Select(r => (r.Position, Describe(r.Item2))), values.Select(v => (v.Position, Describe(v.Value))));
    }

    [Fact]
    public void Changes_After_A_Position_Run_Forward_From_The_First_Write_That_Changes_The_Byte()
    {
        var store = BuildChanges();

        var block = GetBlock(store, Owned);

        Assert.Equal([At(20), At(40)], store.GetChanges(block, 5, 1, At(15), true).Select(c => c.Position));

        Assert.Empty(store.GetChanges(block, 5, 1, At(40), true));
    }

    [Fact]
    public void Changes_Before_A_Position_Run_Backward_From_The_Last_Write_That_Changed_The_Byte()
    {
        var store = BuildChanges();

        var block = GetBlock(store, Owned);

        Assert.Equal([At(40), At(20)], store.GetChanges(block, 5, 1, At(60), false).Select(c => c.Position));

        Assert.Empty(store.GetChanges(block, 5, 1, At(20), false));
    }

    [Fact]
    public void Writes_That_Miss_The_Byte_Are_Not_Changes_To_It()
    {
        var store = BuildChanges();

        Assert.Equal([At(60)], store.GetChanges(GetBlock(store, Owned), 13, 1, At(1), true).Select(c => c.Position));
    }

    [Fact]
    public void Initialising_Writes_Are_Not_Changes()
    {
        var store = BuildChanges();

        var block = GetBlock(store, Owned);

        Assert.Empty(store.GetChanges(block, 0, 1, At(1), true));

        Assert.Empty(store.GetChanges(block, 9, 1, At(1), true));
    }

    private static MemoryHistoryStore BuildChanges()
        => Build([Block(Owned, 0x10)],
                 [(10, Owned, [1, 1, 1, 1, 1, 1, 1, 1]),
                  (20, Owned + 4, [2, 2]),
                  (30, Owned + 8, [3, 3, 3, 3]),
                  (40, Owned + 5, [4]),
                  (50, Owned + 12, [5, 5, 5, 5]),
                  (60, Owned + 12, [6, 6, 6, 6])]);

    private static byte[]? ReadValue(MemoryHistoryStore store, ulong address, int length, TracePosition position)
    {
        var value = new byte[length];

        return new MemoryHistoryReader(store, position).Read(address, value) == length ? value : null;
    }

    private static string Describe(byte[]? value) => value is null ? "Unknown" : Convert.ToHexString(value);
}
