using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.BufferPool.Pages;

[Trait("Category", "Unit")]
public class TracePageReadListTests
{
    [Fact]
    public void Page_Reads_Round_Trip_Through_An_Export()
    {
        var read = new TracePageRead(At(3, 7), 9, 0x20A_5448_05B3, 10);

        using var stream = new MemoryStream();

        new TracePageReadList([read]).Write(new BinaryWriter(stream));

        stream.Position = 0;

        var isSupported = TracePageReadList.IsSupported(new BinaryReader(stream));

        stream.Position = 0;

        var list = TracePageReadList.Read(new BinaryReader(stream));

        Assert.Equal((true, 1, read), (isSupported, list.Count, list[0]));
    }

    [Theory]
    [InlineData(7, 10, 20, "0x2000,0x3000,0x5000")]
    [InlineData(7, 12, 19, "0x2000,0x3000")]
    [InlineData(8, 10, 20, "0x4000")]
    [InlineData(7, 20, 30, "")]
    public void A_Threads_Reads_In_A_Range_Run_From_Its_Start_Up_To_Its_End(uint thread, ulong from, ulong to, string expected)
    {
        var list = new TracePageReadList([new TracePageRead(At(5), 7, 0x1000, 2),
                                          new TracePageRead(At(12), 7, 0x2000, 2),
                                          new TracePageRead(At(15), 8, 0x4000, 2),
                                          new TracePageRead(At(18), 7, 0x3000, 2),
                                          new TracePageRead(At(19), 7, 0x5000, 2)]);

        Assert.Equal(expected, string.Join(',', list.GetReads(thread, At(from), At(to)).Select(r => $"0x{r.Address:X}")));
    }
}
