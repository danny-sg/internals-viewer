using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Enums;
using InternalsViewer.Query.FullTrace.Tests.Memory.History;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.BufferPool;

[Trait("Category", "Unit")]
public class BufferDescriptorTests
{
    private const ulong Buffer = 0x229_5796_2C40;

    private static EngineLayout.BufferLayout Layout => EngineLayout.Latest.Buffer;

    [Theory]
    [InlineData(0x0000ul, BufferLatchState.Released)]
    [InlineData(0x1000ul, BufferLatchState.Shared)]
    [InlineData(0x10_0000_0000ul, BufferLatchState.Keep)]
    [InlineData(0x10_0000_1000ul, BufferLatchState.Shared)]
    [InlineData(0x0002ul, BufferLatchState.Exclusive)]
    [InlineData(0x000Aul, BufferLatchState.Waiting)]
    [InlineData(0x1018ul, BufferLatchState.Waiting)]
    public void The_Latch_State_Comes_From_The_State_Word(ulong state, BufferLatchState expected)
        => Assert.Equal(expected, BufferDescriptor.GetLatchState(Layout, state));

    [Fact]
    public void Shared_Holders_Are_Counted_Above_The_Flags()
        => Assert.Equal(2, BufferDescriptor.GetSharedCount(Layout, 0x2010));

    [Fact]
    public void Keep_Holders_Are_Counted_Apart_From_Shared_Holders()
        => Assert.Equal((1, 2), (BufferDescriptor.GetSharedCount(Layout, 0x20_0000_1000),
                                 BufferDescriptor.GetKeepCount(Layout, 0x20_0000_1000)));

    [Fact]
    public void The_Latch_States_Follow_Every_Write_To_The_State_Word()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Buffer, (ulong)Layout.Size)],
                                              [(2, Buffer + (ulong)Layout.LatchStateField.Offset, [0x02, 0, 0, 0, 0, 0, 0, 0]),
                                               (3, Buffer + (ulong)Layout.PageField.Offset, [0x2B, 0, 0, 0]),
                                               (4, Buffer + (ulong)Layout.LatchStateField.Offset, [0x00]),
                                               (5, Buffer + (ulong)Layout.LatchStateField.Offset + 1, [0x10])]);

        Assert.Equal([(0, BufferLatchState.Exclusive), (2, BufferLatchState.Released), (3, BufferLatchState.Shared)],
                     BufferDescriptor.GetLatchStates(store, 0));
    }
}
