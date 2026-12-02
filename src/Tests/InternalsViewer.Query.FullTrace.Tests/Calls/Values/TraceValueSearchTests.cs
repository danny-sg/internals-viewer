using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Calls.Values;
using static InternalsViewer.Query.FullTrace.Tests.TraceCallRowHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Calls.Values;

[Trait("Category", "Unit")]
public class TraceValueSearchTests
{
    [Fact]
    public async Task A_Value_Is_Found_In_The_Calls_Of_Every_Function()
    {
        var builder = new ReplayCallLog();

        builder.AddChunk(0x1000, 0, Chunk(Row(1, rcx: 0xA0), Row(2, rcx: 0xB0)), 2);
        builder.AddChunk(0x2000, 0, Chunk(Row(3, rcx: 0xB0)), 1);

        var uses = await new TraceValueSearch(builder.Build()).GetValueUsesAsync(0xB0, CancellationToken.None);

        Assert.Equal([(0x1000ul, "RCX", 1), (0x2000ul, "RCX", 0)], uses.Select(u => (u.FunctionAddress, u.Location, u.First.CallIndex)));
    }

    [Fact]
    public async Task A_Return_Value_Is_Only_Searched_When_The_Call_Returned()
    {
        var builder = new ReplayCallLog();

        builder.AddChunk(0x1000, 0, Chunk(Row(1, returnValue: 0xD0), Row(2, flags: TraceCallColumnSet.ReturnedFlag, returnValue: 0xD0)), 2);

        var use = Assert.Single(await new TraceValueSearch(builder.Build()).GetValueUsesAsync(0xD0, CancellationToken.None));

        Assert.Equal(("RAX", 1, 1), (use.Location, use.CallCount, use.First.CallIndex));
    }

    [Fact]
    public async Task Every_Use_In_One_Place_Is_Counted_From_Its_First_Call_To_Its_Last()
    {
        var builder = new ReplayCallLog();

        builder.AddChunk(0x1000, 0, Chunk([.. Enumerable.Range(0, 10).Select(i => Row((ulong)i + 100, rcx: 0xA0))]), 10);
        builder.AddChunk(0x1000, 0, Chunk([.. Enumerable.Range(10, 10).Select(i => Row((ulong)i + 100, rcx: 0xA0))]), 10);

        var use = Assert.Single(await new TraceValueSearch(builder.Build()).GetValueUsesAsync(0xA0, CancellationToken.None));

        Assert.Equal(20, use.CallCount);
        Assert.Equal((0, At(100)), (use.First.CallIndex, use.First.Position));
        Assert.Equal((19, At(119)), (use.Last.CallIndex, use.Last.Position));
    }

    [Fact]
    public async Task The_Calls_Behind_One_Use_Are_Listed_With_Their_Threads()
    {
        var builder = new ReplayCallLog();

        builder.AddChunk(0x1000, 0, Chunk(Row(10, flags: 7, rcx: 0xA0), Row(11, flags: 7, rcx: 0xB0)), 2);
        builder.AddChunk(0x1000, 0, Chunk(Row(12, flags: 8 | TraceCallColumnSet.ReturnedFlag, rcx: 0xA0, returnValue: 0xA0)), 1);

        var search = new TraceValueSearch(builder.Build());

        var use = (await search.GetValueUsesAsync(0xA0, CancellationToken.None)).Single(u => u.Location == "RCX");

        var calls = await search.GetTraceValueCallsAsync(use, 0xA0, CancellationToken.None);

        Assert.Equal([(0, At(10), 7u), (2, At(12), 8u)], calls.Select(c => (c.CallIndex, c.Position, c.Thread)));
    }

    [Fact]
    public async Task Calls_The_Filter_Leaves_Out_Are_Not_Found()
    {
        var tree = new CallTree();

        var kept = tree.AddCall(tree.Root, new CallTreeFrame { Module = new("sqlmin"), Address = 0x10, Rva = 0x10 }, 1);
        var dropped = tree.AddCall(tree.Root, new CallTreeFrame { Module = new("sqlmin"), Address = 0x20, Rva = 0x20 }, 1);

        var builder = new ReplayCallLog();

        builder.AddChunk(0x1000, 0, Chunk(Row(1, rcx: 0xA0, replayNodeIndex: 0), Row(2, rcx: 0xA0, replayNodeIndex: 1), Row(3, rcx: 0xA0, replayNodeIndex: 0)), 3);

        var store = builder.Build([kept, dropped]);

        bool Include(CallTreeNode? node) => !ReferenceEquals(node, dropped);

        var search = new TraceValueSearch(store);

        var use = Assert.Single(await search.GetValueUsesAsync(0xA0, CancellationToken.None, Include));

        var calls = await search.GetTraceValueCallsAsync(use, 0xA0, CancellationToken.None, Include);

        Assert.Equal(2, use.CallCount);
        Assert.Equal([0, 2], calls.Select(c => c.CallIndex));
        Assert.Equal([0, 2], store.GetIncludedCallIndexes(store.GetCallList(0x1000, 0)!, Include, CancellationToken.None));
    }

    [Fact]
    public async Task Uses_Are_Listed_In_The_Order_They_First_Happened()
    {
        var builder = new ReplayCallLog();

        builder.AddChunk(0x1000, 0, Chunk(Row(50, rcx: 0xA0)), 1);
        builder.AddChunk(0x2000, 0, Chunk(Row(10, flags: TraceCallColumnSet.ReturnedFlag, returnValue: 0xA0)), 1);

        var uses = await new TraceValueSearch(builder.Build()).GetValueUsesAsync(0xA0, CancellationToken.None);

        Assert.Equal(["RAX", "RCX"], uses.Select(u => u.Location));
    }
}
