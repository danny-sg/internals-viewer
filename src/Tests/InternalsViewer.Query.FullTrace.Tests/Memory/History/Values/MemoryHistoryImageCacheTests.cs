using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.History.Values;

[Trait("Category", "Unit")]
public class MemoryHistoryImageCacheTests
{
    private const ulong Owned = 0x21C_0BB5_0000;

    private static readonly MemoryHistoryStore Store = Build([Block(Owned, 0x10)],
                                                             [(2, Owned, [1, 2, 3, 4]), (4, Owned, [9]), (6, Owned + 2, [7])]);

    [Fact]
    public void Readers_Sharing_A_Cache_Read_What_Each_Position_Held_Moving_Forward_And_Back()
    {
        var images = MemoryHistoryImageCache.Forward(Store);

        string Read(ulong sequence)
        {
            var bytes = new byte[4];

            new MemoryHistoryReader(Store, At(sequence), images).Read(Owned, bytes);

            return string.Join(",", bytes);
        }

        Assert.Equal(["1,2,3,4", "9,2,3,4", "9,2,7,4", "1,2,3,4"], [Read(3), Read(5), Read(7), Read(3)]);
    }

    [Fact]
    public void A_Reader_On_A_Fixed_Cache_Keeps_What_Its_Position_Held_When_A_Later_Reader_Shares_The_Cache()
    {
        var images = MemoryHistoryImageCache.Fixed(Store);

        var earlier = new MemoryHistoryReader(Store, At(5), images);

        var bytes = new byte[4];

        earlier.Read(Owned, bytes);

        new MemoryHistoryReader(Store, At(7), images).Read(Owned, new byte[4]);

        earlier.Read(Owned, bytes);

        Assert.Equal("9,2,3,4", string.Join(",", bytes));
    }
}
