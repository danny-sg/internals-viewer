using InternalsViewer.Query.FullTrace.Memory.Allocation;
using System.Text;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Capture;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.StackObjects;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.Watches;
using InternalsViewer.Query.FullTrace.Memory.MemoryObject;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Tests.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;
using InternalsViewer.Query.FullTrace.Timeline;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Replay;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.History.Capture;

[Trait("Category", "Unit")]
public class MemoryHistoryBuilderTests
{
    private const ulong Page = 0x21C_0BB4_C000;

    private const ulong Iterator = 0x21C_0BB4_C060;

    private const ulong Owned = 0x21C_0BB5_0000;

    private const ulong Writer = 0x7FF8_0080_0010;

    private const ulong StackAddress = 0x55_47EF_B300;

    private const uint Thread = 9;

    [Fact]
    public void A_First_Write_Initialises_Bytes_And_Later_Writes_Change_Them()
    {
        var store = Build([Block(Owned, 0x10, from: 1)], [Write(2, Owned, 0, 0, 0, 0), Write(3, Owned + 2, 5)]);

        var writes = store.GetWrites(0);

        Assert.Equal([MemoryHistoryAccessType.Initialised, MemoryHistoryAccessType.Changed], writes.Select(m => m.Type));
        Assert.Equal(2, writes[1].Offset);
        Assert.Equal([5], store.GetBytes(writes[1]).ToArray());
    }

    [Fact]
    public void A_Write_That_Changes_Two_Separate_Runs_Records_Each_At_Its_Position()
    {
        var store = Build([Block(Owned, 0x10, from: 1)], [Write(2, Owned, new byte[4]), Write(3, Owned, 1, 0, 1, 0)]);

        Assert.Equal([(At(2), 0, 4, MemoryHistoryAccessType.Initialised),
                      (At(3), 0, 1, MemoryHistoryAccessType.Changed),
                      (At(3), 2, 1, MemoryHistoryAccessType.Changed)],
                     store.GetWrites(0).Select(w => (w.Position, w.Offset, (int)w.Length, w.Type)));
        Assert.Equal(new byte[] { 1, 0, 1, 0 }, store.GetImage(0, store.GetWriteCount(0, At(3)) - 1).Data[..4]);
    }

    [Fact]
    public void A_Write_That_Leaves_The_Value_Alone_Is_Not_Kept()
    {
        var store = Build([Block(Owned, 0x10, from: 1)], [Write(2, Owned, 7), Write(3, Owned, 7)]);

        Assert.Single(store.GetWrites(0));
    }

    [Fact]
    public void A_Write_Belongs_To_The_Innermost_Live_Allocation()
    {
        var store = Build([Block(Page, 0x2000, from: 1), Block(Page + 0x100, 0x20, from: 2)],
                          [Write(3, Page + 0x108, 1), Write(4, Page + 0x10, 2)]);

        Assert.Equal([(Page, 0x10), (Page + 0x100, 8)],
                     store.Blocks.Select((b, index) => (b.Address, Assert.Single(store.GetWrites(index)).Offset)));
    }

    [Fact]
    public void A_Write_Across_Two_Allocations_Is_Split_Between_Them()
    {
        var store = Build([Block(Owned, 8, from: 1), Block(Owned + 8, 8, from: 1)], [Write(2, Owned + 6, 1, 2, 3, 4)]);

        Assert.Equal([(6, 2), (0, 2)],
                     store.Blocks.Select((_, index) => Assert.Single(store.GetWrites(index))).Select(w => (w.Offset, (int)w.Length)));
    }

    [Fact]
    public void Writes_Interleaved_Across_Allocations_Are_Grouped_By_Allocation_In_Position_Order()
    {
        var store = Build([Block(Owned, 8, from: 1), Block(Owned + 0x100, 8, from: 1)],
                          [Write(2, Owned, 1, 2), Write(3, Owned + 0x100, 3), Write(4, Owned, 4), Write(5, Owned + 0x100, 5)]);

        Assert.Equal([[At(2), At(4)], [At(3), At(5)]],
                     store.Blocks.Select((_, index) => store.GetWrites(index).Select(w => w.Position)));
        Assert.Equal([[1, 2], [4], [3], [5]],
                     store.Blocks.SelectMany((_, index) => store.GetWrites(index))
                          .Select(w => store.GetBytes(w).ToArray().Select(b => (int)b)));
    }

    [Fact]
    public void Writes_Outside_An_Allocation_Lifetime_Are_Not_Kept()
    {
        var store = Build([Block(Owned, 0x10, from: 2, to: 4)], [Write(1, Owned, 1), Write(3, Owned, 2), Write(5, Owned, 3)]);

        Assert.Equal(At(3), Assert.Single(store.GetWrites(0)).Position);
    }

    [Fact]
    public void An_Allocation_Ends_When_The_Allocation_Holding_It_Is_Freed()
    {
        var store = Build([Block(Page, 0x2000, from: 1, to: 5), Block(Page + 0x100, 0x20, from: 2)], [Write(6, Page + 0x100, 1)]);

        Assert.Empty(store.Blocks);
    }

    [Fact]
    public void An_Allocation_Over_Memory_Still_Held_By_An_Older_One_Ends_The_Older_One()
    {
        var store = Build([Block(Owned, 0x58, from: 1), Block(Owned + 0x20, 0x70, from: 5)],
                          [Write(2, Owned + 0x30, 1), Write(6, Owned + 0x30, 2), Write(7, Owned + 0x30, 3)]);

        Assert.Equal([(At(1), At(5), 1), (At(5), TracePosition.Unknown, 2)],
                     store.Blocks.Select((b, index) => (b.FromPosition, b.ToPosition, store.GetWrites(index).Count)));
    }

    [Fact]
    public void An_Allocation_Carved_From_A_Larger_One_Leaves_The_Larger_One_Live()
    {
        var store = Build([Block(Page, 0x2000, from: 1), Block(Page + 0x100, 0x20, from: 2)],
                          [Write(3, Page + 0x10, 1), Write(4, Page + 0x108, 2), Write(5, Page + 0x10, 3)]);

        Assert.Equal([TracePosition.Unknown, TracePosition.Unknown], store.Blocks.Select(b => b.ToPosition));
    }

    [Fact]
    public void An_Allocation_Inside_An_Older_One_On_A_Page_Another_Memory_Object_Took_Ends_The_Older_One()
    {
        var store = Build([Block(Owned, 0x800, from: 1), Block(Owned + 0x20, 0x80, from: 5)],
                          [Write(2, Owned + 0x10, 1), Write(6, Owned + 0x30, 2)],
                          getPageOwner: (_, p) => new MemoryObjectReference(p < At(5) ? 0xA000UL : 0xB000UL, null, 0x2000));

        Assert.Equal([(At(1), At(5)), (At(5), TracePosition.Unknown)], store.Blocks.Select(b => (b.FromPosition, b.ToPosition)));
    }

    [Fact]
    public void An_Allocation_Inside_An_Older_One_Of_The_Same_Memory_Object_Leaves_The_Older_One_Live()
    {
        var store = Build([Block(Owned, 0x800, from: 1), Block(Owned + 0x20, 0x80, from: 5)],
                          [Write(2, Owned + 0x10, 1), Write(6, Owned + 0x30, 2)],
                          getPageOwner: (_, _) => new MemoryObjectReference(0xA000, null, 0x2000));

        Assert.Equal([TracePosition.Unknown, TracePosition.Unknown], store.Blocks.Select(b => b.ToPosition));
    }

    [Fact]
    public void An_Iterator_Inside_A_Larger_Allocation_Gets_A_Block_To_Its_End()
    {
        var store = Build([Block(Page, 0x2000, from: 1)],
                          [Write(3, Iterator + 8, 1)],
                          iterators: new Dictionary<ulong, TracePosition> { [Iterator] = At(2) });

        var block = Assert.Single(store.Blocks);

        Assert.Equal((Iterator, Iterator, 0x2000 - 0x60, true, true),
                     (block.Iterator, block.Address, block.Size, block.IsIterator, block.IsInline));
    }

    [Fact]
    public void An_Iterator_Ends_Where_The_Next_Iterator_In_The_Same_Allocation_Starts()
    {
        var store = Build([Block(Page, 0x2000, from: 1)],
                          [Write(3, Iterator + 8, 1), Write(4, Iterator + 0x108, 1)],
                          iterators: new Dictionary<ulong, TracePosition> { [Iterator] = At(2), [Iterator + 0x100] = At(2) });

        Assert.Equal([(Iterator, 0x100), (Iterator + 0x100, 0x2000 - 0x160)], store.Blocks.Select(b => (b.Address, b.Size)));
    }

    [Fact]
    public void An_Allocation_Owned_By_Itself_Is_An_Iterator()
    {
        var store = Build([Block(Iterator, 0x258, from: 1), Block(Owned, 0x10, from: 2)],
                          [Write(3, Iterator, 1), Write(4, Owned, 1)],
                          owners: [Iterator, Iterator]);

        Assert.Equal([(Iterator, true), (Iterator, false)], store.Blocks.Select(b => (b.Iterator, b.IsIterator)));
    }

    [Fact]
    public void Allocations_Without_Writes_Are_Not_Kept()
    {
        var store = Build([Block(Owned, 0x10, from: 1), Block(Owned + 0x100, 0x10, from: 1)], [Write(2, Owned, 1)]);

        Assert.Equal(Owned, Assert.Single(store.Blocks).Address);
    }

    [Fact]
    public void Overlapping_Allocations_Are_Watched_As_One_Range()
    {
        var ranges = MemoryWatchPlanner.GetRanges([Block(Page, 0x2000, from: 1),
                                                     Block(Page + 0x100, 0x20, from: 2),
                                                     Block(Owned, 0x10, from: 3)], []);

        Assert.Equal([new WatchRange(Page, 0x2000), new WatchRange(Owned, 0x10)], ranges);
    }

    [Fact]
    public void Other_Ranges_Join_The_Allocations_They_Overlap()
    {
        var ranges = MemoryWatchPlanner.GetRanges([Block(Page, 0x2000, from: 1)],
                                                    [new WatchRange(Page + 0x1000, 0x2000), new WatchRange(Owned, 0x10)]);

        Assert.Equal([new WatchRange(Page, 0x3000), new WatchRange(Owned, 0x10)], ranges);
    }

    [Fact]
    public void A_Memory_Object_Page_Is_Watched_Unless_An_Allocation_Already_Covers_It()
    {
        var store = new ReplayCallLog().Build();

        var allocations = MemoryWatchPlanner.GetAllocations(store,
                                                              [],
                                                              [Block(Page, 0x2000, from: 1)],
                                                              [Block(Page, 0x2000, from: 2), Block(Owned, 0x2000, from: 3)]);

        Assert.Equal([(Page, true), (Owned, false)], allocations.Select(a => (a.Block.Address, a.IsBuffer)));
    }

    [Fact]
    public void An_Object_Is_Created_At_Its_Allocation_Or_Its_First_Write_When_Inline()
    {
        var store = Build([Block(Page, 0x2000, from: 1), Block(Owned, 0x10, from: 20)],
                          [Write(15, Iterator, 1), Write(25, Owned, 1)],
                          iterators: new Dictionary<ulong, TracePosition> { [Iterator] = At(2) });

        Assert.Equal([(Owned, At(20), true), (Iterator, At(15), false)],
                     store.Blocks.Select((b, index) => (b.Address,
                                                        store.GetCreatedPosition(index),
                                                        store.IsCreatedWithin(index, At(18), At(30)))));
    }

    [Fact]
    public void An_Allocation_Is_Made_By_The_First_Call_Outside_The_Memory_Functions()
    {
        var (timeline, nodes) = BuildTimeline();

        var store = Build([Block(Owned, 0x10, from: 24)], [Write(26, Owned, 1)], timeline: timeline);

        Assert.Same(nodes.GetRow, store.GetAllocatingCall(0, timeline));
    }

    [Fact]
    public void Writes_To_Clerk_Pages_And_Allocations_Under_The_Buffer_Pool_Are_Not_Kept()
    {
        var (timeline, _) = BuildTimeline();

        var store = Build([Block(Owned, 0x10, from: 1),
                           Block(Page, 0x2000, from: 1),
                           Block(Page + 0x100, 0x20, from: 2),
                           Block(Owned + 0x100, 0x10, from: 62)],
                          [Write(2, Owned, 1), Write(3, Page, 1), Write(4, Page + 0x108, 1), Write(63, Owned + 0x100, 1)],
                          timeline: timeline,
                          clerkPages: [Page]);

        Assert.Equal([Owned, Page + 0x100], store.Blocks.Select(b => b.Address));
    }

    [Fact]
    public void Neighbouring_First_Writes_From_One_Call_Are_Kept_As_One_Write()
    {
        var (timeline, _) = BuildTimeline();

        var store = Build([Block(Owned, 0x10, from: 1)], [Write(13, Owned, 1, 2), Write(14, Owned + 2, 3, 4)], timeline: timeline);

        var write = Assert.Single(store.GetWrites(0));

        Assert.Equal((At(13), 0, 4), (write.Position, write.Offset, (int)write.Length));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, store.GetBytes(write).ToArray());
    }

    [Fact]
    public void Neighbouring_First_Writes_From_Different_Calls_Are_Kept_Apart()
    {
        var (timeline, _) = BuildTimeline();

        var store = Build([Block(Owned, 0x10, from: 1)], [Write(13, Owned, 1, 2), Write(33, Owned + 2, 3, 4)], timeline: timeline);

        Assert.Equal([0, 2], store.GetWrites(0).Select(w => w.Offset));
    }

    [Fact]
    public void Clerk_Pages_Taken_For_A_Memory_Grant_Are_Kept()
    {
        var tree = new CallTree();

        var query = tree.AddCall(tree.Root, Frame("CQueryScan", "GetRow", 0x10), 1);
        var grant = tree.AddCall(query, Frame(string.Empty, "PbufGetGrantedBuf", 0x20), 1);
        var steal = tree.AddCall(grant, Frame("BPool", "Steal", 0x30), 1);

        var builder = new ReplaySpans();

        builder.Add([Span(0, 0, 100, 0), Span(1, 10, 20, 0), Span(2, 12, 18, 0)]);

        var timeline = builder.Build([new(-1, 0x10, 0, 1), new(0, 0x20, 0, 1), new(1, 0x30, 0, 1)], [query, grant, steal]);

        var store = Build([Block(Page, 0x2000, from: 15), Block(Owned, 0x2000, from: 30)],
                          [Write(40, Page, 1), Write(41, Owned, 1)],
                          timeline: timeline,
                          clerkPages: [Page, Owned]);

        Assert.Equal([Page], store.Blocks.Select(b => b.Address));
    }

    [Fact]
    public void An_Image_Is_Rebuilt_From_The_Changes_Up_To_A_Write()
    {
        var store = Build([Block(Owned, 0x10, from: 1)], [Write(2, Owned, new byte[0x10]), Write(3, Owned + 8, 7)]);

        Assert.Equal(((byte)0, (byte)7), (store.GetImage(0, 0).Data[8], store.GetImage(0, 1).Data[8]));
    }

    [Fact]
    public void The_Changes_Are_Rebuilt_From_What_Is_Written()
    {
        var (timeline, _) = BuildTimeline();

        var built = Build([Block(Owned, 0x10, from: 1)], [Write(5, Owned, new byte[0x10]), Write(15, Owned + 8, 7)], timeline: timeline);

        using var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            built.Write(writer);
        }

        stream.Position = 0;

        using var reader = new BinaryReader(stream);

        var store = MemoryHistoryStore.Read(reader, new TraceStore(new ReplayCallLog().Build(), timeline));

        var write = store.GetWrites(0)[1];

        Assert.Equal((1, 2, (byte)7), (store.Blocks.Count, store.WriteCount, store.GetImage(0, 1).Data[8]));
        Assert.Equal((2, 0, Iterator), (write.ReplayNodeIndex, write.CallIndex, store.GetIterator(write)));
        Assert.Equal((built.Blocks[0].ReplayNodeIndex, Thread), (store.Blocks[0].ReplayNodeIndex, store.Blocks[0].Thread));
    }

    [Fact]
    public void Instructions_Past_32_Bits_Are_Kept_And_Exported()
    {
        var start = 5ul << 32;

        var builder = new ReplaySpans();

        builder.Add([new CallSpan(0, 0, 100, 0, start, start + 100, 0, Thread, 0, 1)]);

        var timeline = builder.Build([new(-1, 0x10, 0, 1)]);

        var built = Build([Block(Owned, 0x10, from: 1)], [Write(50, Owned, 1)], timeline: timeline);

        using var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            built.Write(writer);
        }

        stream.Position = 0;

        using var reader = new BinaryReader(stream);

        var store = MemoryHistoryStore.Read(reader, new TraceStore(new ReplayCallLog().Build(), timeline));

        Assert.Equal(start + 50, built.GetPoint(0).Instructions);
        Assert.Equal(new TracePoint(At(50), start + 50), store.GetPoint(0));
    }

    [Fact]
    public void The_Changes_In_A_Window_Are_One_Range_Of_The_Blocks_Writes()
    {
        var store = Build([Block(Owned, 0x10, from: 1)],
                          [Write(2, Owned, 0, 0), Write(3, Owned, 1), Write(4, Owned + 4, 7), Write(5, Owned, 2), Write(6, Owned + 6, 7)]);

        Assert.Equal([(1, 3), (3, 1)],
                     [store.GetChangedWriteRange(0, default, TracePosition.Unknown), store.GetChangedWriteRange(0, At(4), At(6))]);
        Assert.Equal(0, store.GetChangedWriteRange(0, At(6), At(9)).Count);
    }

    [Fact]
    public void The_Writes_To_A_Slot_In_A_Window_Include_The_Write_That_Initialises_It()
    {
        var store = Build([Block(Owned, 0x10, from: 1)],
                          [Write(2, Owned + 8, 1), Write(3, Owned, 1), Write(4, Owned + 8, 2), Write(6, Owned + 8, 3)]);

        Assert.Equal([At(2), At(4)], store.GetWrites(0, 8, sizeof(ulong), At(1), At(5)).Select(w => w.Position));
    }

    [Fact]
    public void A_Pointer_Finds_The_Innermost_Block_Live_At_The_Position()
    {
        var store = Build([Block(Page, 0x2000, from: 1, to: 9), Block(Page + 0x100, 0x20, from: 2, to: 6)],
                          [Write(3, Page + 0x108, 1), Write(4, Page + 0x10, 2)]);

        Assert.Equal([1, 0, 0, -1, -1, -1],
                     [store.GetBlock(Page + 0x110, At(3)),
                      store.GetBlock(Page + 0x110, At(7)),
                      store.GetBlock(Page + 0x10, At(3)),
                      store.GetBlock(Page + 0x2000, At(3)),
                      store.GetBlock(Page + 0x10, At(0)),
                      store.GetBlock(Page + 0x10, At(9))]);
    }

    [Fact]
    public void The_Image_At_A_Position_Includes_The_Writes_Made_At_It()
    {
        var store = Build([Block(Owned, 0x10, from: 1)], [Write(2, Owned, 1), Write(4, Owned, 2), Write(6, Owned, 3)]);

        Assert.Equal([0, 1, 2, 3], [.. new ulong[] { 1, 2, 5, 9 }.Select(s => store.GetWriteCount(0, At(s)))]);
        Assert.Equal(2, store.GetImage(0, store.GetWriteCount(0, At(5)) - 1).Data[0]);
    }

    [Fact]
    public void A_64_KB_Write_Keeps_Every_Byte()
    {
        var bytes = new byte[0x10000];

        new Random(1119).NextBytes(bytes);

        var store = Build([Block(Owned, 0x10000, from: 1)], [Write(2, Owned, bytes)]);

        var writes = store.GetWrites(0);

        Assert.Equal(0x10000, writes.Sum(w => w.Length));
        Assert.Equal(bytes, store.GetImage(0, writes.Count - 1).Data);
    }

    [Fact]
    public void Writes_Out_Of_Order_On_A_Thread_Are_Applied_In_Position_Order()
    {
        var watched = Watched((Hit(5, Owned, 1), [2]), (Hit(3, Owned, 1), [1]));

        var (store, _) = new MemoryHistoryBuilder([new MemoryHistoryAllocation(Block(Owned, 0x10, from: 1), false)],
                                                            [0],
                                                            new Dictionary<ulong, TracePosition>(),
                                                            null).Build(watched);

        Assert.Equal([(At(3), MemoryHistoryAccessType.Initialised), (At(5), MemoryHistoryAccessType.Changed)],
                     store.GetWrites(0).Select(w => (w.Position, w.Type)));
    }

    [Fact]
    public void Writes_From_Interleaved_Threads_Are_Merged_In_Position_Order()
    {
        var other = new WatchHit(4, 0, Owned + 1, Writer, Thread + 1, 1, 0, 1);

        var watched = Watched((Hit(2, Owned, 1), [1]), (Hit(6, Owned, 1), [3]), (other, [2]));

        var (store, _) = new MemoryHistoryBuilder([new MemoryHistoryAllocation(Block(Owned, 0x10, from: 1), false)],
                                                            [0],
                                                            new Dictionary<ulong, TracePosition>(),
                                                            null).Build(watched);

        Assert.Equal([At(2), At(4), At(6)], store.GetWrites(0).Select(w => w.Position));
        Assert.Equal(new byte[] { 3, 2 }, store.GetImage(0, 2).Data[..2]);
    }

    [Fact]
    public void Each_Watched_Write_Is_Counted_By_What_Became_Of_It()
    {
        var watched = Watched((Hit(2, Owned, 1), [1]), (Hit(3, Owned, 1), [1]), (Hit(4, Page, 1), [1]), (Hit(5, Owned + 0x500, 1), [1]));

        var (_, counts) = new MemoryHistoryBuilder([new MemoryHistoryAllocation(Block(Owned, 0x10, from: 1), false),
                                                              new MemoryHistoryAllocation(Block(Page, 0x2000, from: 1), true)],
                                                             [0, 0],
                                                             new Dictionary<ulong, TracePosition>(),
                                                             null).Build(watched);

        Assert.Equal((1, 1, 1, 1), (counts.CapturedCount, counts.UnchangedCount, counts.BufferPoolCount, counts.OutsideCount));
    }

    [Fact]
    public void A_Buffer_Descriptor_Keeps_Its_Writes_Although_It_Belongs_To_The_Buffer_Pool()
    {
        var watched = Watched((Hit(2, Owned, 1), [1]));

        var (store, counts) = new MemoryHistoryBuilder([new MemoryHistoryAllocation(Block(Owned, 0xC0, from: 1),
                                                                                              IsClerkPage: true,
                                                                                              IsBuffer: true)],
                                                                 [0],
                                                                 new Dictionary<ulong, TracePosition>(),
                                                                 null).Build(watched);

        Assert.Equal((1, 0, 1), (counts.CapturedCount, counts.BufferPoolCount, store.Blocks[0].WriteCount));
    }

    [Fact]
    public void A_Buffer_Descriptor_Starts_From_The_Bytes_Its_Fetch_Returned_Without_Hiding_What_The_Fetch_Wrote()
    {
        var (timeline, _) = BuildTimeline();

        var watched = Watched((Hit(65, Owned + 0x58, 4), [3, 0, 0, 0]), (Hit(80, Owned, 1), [0x21]));

        var bytes = new byte[0x60];

        bytes[0] = 0x20;

        bytes[0x58] = 3;

        var (store, _) = new MemoryHistoryBuilder([new MemoryHistoryAllocation(Block(Owned, 0xC0, from: 60), false, IsBuffer: true)],
                                                  [0],
                                                  new Dictionary<ulong, TracePosition>(),
                                                  timeline,
                                                  bufferSnapshots: [new ReplayBufferSnapshot(Owned, Thread, At(60), At(70), bytes)])
            .Build(watched);

        var writes = store.GetWrites(0);

        Assert.Equal([(At(65), 0x58, 4, MemoryHistoryAccessType.Initialised, 4),
                      (At(70), 0, 0x58, MemoryHistoryAccessType.Initialised, 4),
                      (At(70), 0x5C, 4, MemoryHistoryAccessType.Initialised, 4),
                      (At(80), 0, 1, MemoryHistoryAccessType.Changed, 0)],
                     writes.Select(w => (w.Position, w.Offset, (int)w.Length, w.Type, w.ReplayNodeIndex)));
        Assert.Equal((0x20, 3), (store.GetBytes(writes[1])[0], store.GetImage(0, 2).Data[0x58]));
    }

    [Fact]
    public void The_Watch_Keeps_Only_Writes_That_Touch_A_Live_Allocation()
    {
        var keep = MemoryWatchPlanner.GetWatchFilter([new MemoryHistoryAllocation(Block(Owned, 0x10, from: 2, to: 6), false)]);

        Assert.Equal([false, true, true, false, false],
                     [keep(Hit(1, Owned, 4)),
                      keep(Hit(3, Owned + 0xC, 4)),
                      keep(Hit(3, Owned - 2, 4)),
                      keep(Hit(3, Owned + 0x10, 4)),
                      keep(Hit(6, Owned, 4))]);
    }

    [Fact]
    public void A_Stack_Object_Is_A_Block_Whose_Changes_Come_From_Its_Snapshots()
    {
        var store = BuildStack([]);

        var block = Assert.Single(store.Blocks);

        var writes = store.GetWrites(0);

        Assert.Equal((true, 6, At(5), At(50), 1),
                     (block.IsStack, block.ReplayNodeIndex, block.FromPosition, block.ToPosition, block.InstanceCount));
        Assert.Equal([MemoryHistoryAccessType.Initialised, MemoryHistoryAccessType.Changed], writes.Select(w => w.Type));
        Assert.Equal((2, (byte)9), (writes[1].Offset, store.GetBytes(writes[1])[0]));
    }

    [Fact]
    public void Each_Call_Holding_The_Same_Stack_Object_Is_An_Instance_Of_One_Object()
    {
        StackSnapshotRun[] runs = [new(0, At(5), 0, 0, 4), new(1, At(65), 0, 4, 4)];

        var stack = new StackSnapshotResult([new StackObject(StackAddress, 4, Thread, 6, At(5), At(50)),
                                        new StackObject(StackAddress, 4, Thread, 6, At(65), At(90))],
                                       [new(runs, [1, 2, 3, 4, 1, 2, 7, 4])],
                                       2);

        var recording = new MemoryHistoryBuilder([], [], new Dictionary<ulong, TracePosition>(), null, stack);

        var store = recording.Build(WatchResult.Empty).Store;

        var block = Assert.Single(store.Blocks);

        var second = store.GetWrites(0)[1];

        Assert.Equal((2, At(5), At(90)), (block.InstanceCount, block.FromPosition, block.ToPosition));
        Assert.Equal((true, false, true), (store.IsLive(0, At(20)), store.IsLive(0, At(55)), store.IsLive(0, At(70))));
        Assert.Equal((MemoryHistoryAccessType.Changed, 2, 1), (second.Type, second.Offset, (int)second.Length));
    }

    [Fact]
    public void A_Pointer_Into_The_Stack_Finds_The_Object_Only_While_A_Call_Holds_It()
    {
        StackSnapshotRun[] runs = [new(0, At(5), 0, 0, 4), new(1, At(65), 0, 4, 4)];

        var stack = new StackSnapshotResult([new StackObject(StackAddress, 4, Thread, 6, At(5), At(50)),
                                        new StackObject(StackAddress, 4, Thread, 6, At(65), At(90))],
                                       [new(runs, [1, 2, 3, 4, 1, 2, 7, 4])],
                                       2);

        var recording = new MemoryHistoryBuilder([new MemoryHistoryAllocation(Block(Owned, 0x10, from: 1), false)],
                                                           [0],
                                                           new Dictionary<ulong, TracePosition>(),
                                                           null,
                                                           stack);

        var store = recording.Build(Watched((Hit(2, Owned, 1), [1]))).Store;

        Assert.Equal((1, -1, 0),
                     (store.GetBlock(StackAddress + 2, At(70)),
                      store.GetBlock(StackAddress + 2, At(55)),
                      store.GetBlock(Owned + 4, At(70))));
    }

    [Fact]
    public void A_Watched_Write_Is_Never_Given_To_A_Stack_Object()
    {
        var store = BuildStack([Write(10, StackAddress, 7, 7, 7, 7)]);

        Assert.Equal(2, store.WriteCount);
    }

    [Fact]
    public void A_Stack_Object_Is_Still_On_The_Stack_After_An_Export()
    {
        var built = BuildStack([]);

        using var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            built.Write(writer);
        }

        stream.Position = 0;

        using var reader = new BinaryReader(stream);

        var store = MemoryHistoryStore.Read(reader, null);

        Assert.Equal((true, 2, 1), (store.Blocks[0].IsStack, store.WriteCount, store.GetInstances(0).Count));
    }

    private static MemoryHistoryStore BuildStack((ulong Sequence, ulong Address, byte[] Bytes)[] writes)
    {
        StackSnapshotRun[] runs = [new(0, At(5), 0, 0, 4), new(0, At(20), 2, 4, 1)];

        var stack = new StackSnapshotResult([new StackObject(StackAddress, 4, Thread, 6, At(5), At(50))],
                                       [new(runs, [1, 2, 3, 4, 9])],
                                       2);

        var hits = new WatchHitStore();

        foreach (var (sequence, address, bytes) in writes)
        {
            hits.Add(Hit(sequence, address, (uint)bytes.Length), bytes);
        }

        return new MemoryHistoryBuilder([],
                                                  [],
                                                  new Dictionary<ulong, TracePosition>(),
                                                  null,
                                                  stack).Build(new WatchResult(hits, 1)).Store;
    }

    private static (TraceTimeline Timeline, (CallTreeNode Query, CallTreeNode GetRow, CallTreeNode Scanner) Nodes) BuildTimeline()
    {
        var tree = new CallTree();

        var query = tree.AddCall(tree.Root, Frame("CQueryScan", "GetRow", 0x10), 1);
        var getRow = tree.AddCall(query, Frame("CQScanRangeNew", "GetRow", 0x20, Iterator), 3);
        var scanner = tree.AddCall(getRow, Frame("IndexRowScanner", "MoveNext", 0x30), 2);
        var pages = tree.AddCall(getRow, Frame("CMemThread<CMemObj>", "PbGetNewPages", 0x40), 1);
        var bufferPool = tree.AddCall(query, Frame("BPool", "Get", 0x50), 1);

        var builder = new ReplaySpans();

        builder.Add([Span(0, 0, 100, 0),
                     Span(1, 10, 20, 0),
                     Span(2, 12, 18, 0),
                     Span(1, 30, 40, 1),
                     Span(2, 32, 38, 1),
                     Span(1, 22, 28, 2),
                     Span(3, 23, 27, 0),
                     Span(4, 60, 70, 0)]);

        var timeline = builder.Build([new(-1, 0x10, 0, 1),
                                      new(0, 0x20, Iterator, 3),
                                      new(1, 0x30, 0, 2),
                                      new(1, 0x40, 0, 1),
                                      new(0, 0x50, 0, 1)], [query, getRow, scanner, pages, bufferPool]);

        return (timeline, (query, getRow, scanner));
    }

    private static CallTreeFrame Frame(string className, string method, uint rva, ulong instance = 0) => new()
    {
        Module = new("sqlmin"),
        Rva = rva,
        Address = rva,
        InstanceAddress = instance,
        Function = new FrameFunction
        {
            ClassName = className,
            MethodName = method,
            SymbolCategory = SymbolCategory.Unknown
        }
    };

    private static CallSpan Span(int replayNodeIndex, ulong start, ulong end, uint callIndex)
        => new(start, 0, end, 0, start, end, replayNodeIndex, Thread, callIndex, 1);

    private static MemoryBlock Block(ulong pointer, ulong bytes, ulong from, ulong? to = null)
        => new(pointer, bytes, Thread, At(from), to is { } end ? At(end) : TracePosition.Unknown);

    private static WatchHit Hit(ulong sequence, ulong address, uint size) => new(sequence, 0, address, Writer, Thread, size, 0, 1);

    private static WatchResult Watched(params (WatchHit Hit, byte[] Bytes)[] hits)
    {
        var store = new WatchHitStore();

        foreach (var (hit, bytes) in hits)
        {
            store.Add(hit, bytes);
        }

        return new WatchResult(store, 1);
    }

    private static (ulong Sequence, ulong Address, byte[] Bytes) Write(ulong sequence, ulong address, params byte[] bytes)
        => (sequence, address, bytes);

    private static MemoryHistoryStore Build(MemoryBlock[] blocks,
                                            (ulong Sequence, ulong Address, byte[] Bytes)[] writes,
                                            ulong[]? owners = null,
                                            Dictionary<ulong, TracePosition>? iterators = null,
                                            TraceTimeline? timeline = null,
                                            ulong[]? clerkPages = null,
                                            Func<ulong, TracePosition, MemoryObjectReference?>? getPageOwner = null)
    {
        var hits = new WatchHitStore();

        foreach (var (sequence, address, bytes) in writes)
        {
            hits.Add(new WatchHit(sequence, 0, address, Writer, Thread, (uint)bytes.Length, 0, 1), bytes);
        }

        var allocations = blocks.Select(b => new MemoryHistoryAllocation(b, clerkPages?.Contains(b.Address) ?? false)).ToList();

        var recording = new MemoryHistoryBuilder(allocations,
                                                           owners ?? new ulong[blocks.Length],
                                                           iterators ?? new Dictionary<ulong, TracePosition>(),
                                                           timeline,
                                                           getPageOwner: getPageOwner);

        return recording.Build(new WatchResult(hits, 1)).Store;
    }
}
