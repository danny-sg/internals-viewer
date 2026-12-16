using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Arguments.Enums;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Capture;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.Watches;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using static InternalsViewer.Query.FullTrace.Tests.TraceCallRowHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Snapshots;

[Trait("Category", "Unit")]
public class TraceCallLocalReaderTests
{
    private const uint Thread = 7;

    private const ulong Session = 0x1000;

    private const ulong PageContext = 0x2000;

    private const ulong Fetch = 0x10;

    private const ulong SetUp = 0x20;

    private const ulong Scan = 0x30;

    private const ulong Writer = 0x7FF8_0080_0010;

    private const ulong PageManager = 0x4000;

    private const ulong PageHandle = 0x5000;

    private const ulong GetPage = 0x40;

    private const ulong GetRow = 0x50;

    private const ulong RowSlot = 0x6000;

    private const ulong FetchedRow = 0x7000;

    [Fact]
    public void An_Object_Off_The_Stack_Is_Held_Until_The_Owner_Method_That_Matches_The_Pattern_Returns()
    {
        var (store, history) = Build();

        var rule = new TraceTreeDefinition.LocalRule("TestSession",
                                                     "Page Context",
                                                     "TestPageContext",
                                                     GlobPattern.Parse("TestSession::Fetch"));

        var locals = TraceCallLocalReader.Read(store, history, [rule], _ => null);

        Assert.Equal([new TraceTreeLocal(Session, "Page Context", PageContext, At(20), At(60))], locals);
    }

    [Fact]
    public void An_Object_A_Call_Takes_As_An_Argument_Inside_The_Owner_Method_Is_Held_By_The_Owner()
    {
        var (store, history) = BuildArgument();

        var rule = new TraceTreeDefinition.LocalRule("TestSession", "Page Handle", "TestHPageHandle");

        var layout = new ArgumentLayout([new ArgumentSlot("handle", "TestHPageHandle *", ArgumentLocation.Register, 1, "RDX")], "bool");

        var locals = TraceCallLocalReader.Read(store, history, [rule], f => f == GetPage ? layout : null);

        Assert.Equal([new TraceTreeLocal(Session, "Page Handle", PageHandle, At(20), At(60))], locals);
    }

    private static (TraceStore Store, MemoryHistoryStore History) Build()
    {
        var tree = new CallTree();

        var fetch = tree.AddCall(tree.Root, Frame("TestSession", "Fetch", Fetch, Session), 1);
        var fetchSetUp = tree.AddCall(fetch, Frame("TestPageContext", "SetUp", SetUp, PageContext), 1);
        var scan = tree.AddCall(tree.Root, Frame("TestSession", "Scan", Scan, Session), 1);
        var scanSetUp = tree.AddCall(scan, Frame("TestPageContext", "SetUp", SetUp, PageContext), 1);

        var spans = new ReplaySpans();

        spans.Add([Span(0, 10, 60, 0), Span(1, 20, 30, 0), Span(2, 70, 100, 0), Span(3, 80, 90, 1)]);

        CallNode[] replayed =
        [
            new(-1, Fetch, Session, 1),
            new(0, SetUp, PageContext, 1),
            new(-1, Scan, Session, 1),
            new(2, SetUp, PageContext, 1)
        ];

        var timeline = spans.Build(replayed, [fetch, fetchSetUp, scan, scanSetUp]);

        var log = new ReplayCallLog();

        log.AddChunk(Fetch, Session, Chunk(Row(10, rcx: Session, endSequence: 60)), 1);
        log.AddChunk(SetUp, PageContext, Chunk(Row(20, rcx: PageContext, replayNodeIndex: 1, endSequence: 30),
                                               Row(80, rcx: PageContext, replayNodeIndex: 3, endSequence: 90)), 2);
        log.AddChunk(Scan, Session, Chunk(Row(70, rcx: Session, replayNodeIndex: 2, endSequence: 100)), 1);

        var store = new TraceStore(log.Build([fetch, fetchSetUp, scan, scanSetUp]), timeline);

        var block = new MemoryBlock(PageContext, 0xA8, Thread, At(5), TracePosition.Unknown);

        var writes = new WatchHitStore();

        writes.Add(new WatchHit(25, 0, PageContext + 0x30, Writer, Thread, 8, 0, 1), BitConverter.GetBytes(0x3000UL));

        var builder = new MemoryHistoryBuilder([new MemoryHistoryAllocation(block, false)],
                                               [0],
                                               new Dictionary<ulong, TracePosition>(),
                                               timeline);

        var history = builder.Build(new WatchResult(writes, 1)).Store;

        return (store, history);
    }

    [Fact]
    public void An_Object_A_Call_Passes_Back_Through_A_Reference_Argument_Is_Held_From_When_The_Call_Returns()
    {
        var (store, history) = BuildReference();

        var rule = new TraceTreeDefinition.LocalRule("TestSession", "Fetched Row", "TestRow", GlobPattern.Parse("TestSession::Fetch"));

        var layout = new ArgumentLayout([new ArgumentSlot("row", "TestRow * &", ArgumentLocation.Register, 1, "RDX")], "int");

        var locals = TraceCallLocalReader.Read(store, history, [rule], f => f == GetRow ? layout : null);

        Assert.Equal([new TraceTreeLocal(Session, "Fetched Row", FetchedRow, At(30), At(60))], locals);
    }

    private static (TraceStore Store, MemoryHistoryStore History) BuildReference()
    {
        var tree = new CallTree();

        var fetch = tree.AddCall(tree.Root, Frame("TestSession", "Fetch", Fetch, Session), 1);
        var getRow = tree.AddCall(fetch, Frame("TestSession", "GetRow", GetRow, Session), 1);

        var spans = new ReplaySpans();

        spans.Add([Span(0, 10, 60, 0), Span(1, 20, 30, 0)]);

        CallNode[] replayed =
        [
            new(-1, Fetch, Session, 1),
            new(0, GetRow, Session, 1)
        ];

        var timeline = spans.Build(replayed, [fetch, getRow]);

        var log = new ReplayCallLog();

        log.AddChunk(Fetch, Session, Chunk(Row(10, rcx: Session, endSequence: 60)), 1);
        log.AddChunk(GetRow, Session, Chunk(Row(20, rcx: Session, rdx: RowSlot, replayNodeIndex: 1, endSequence: 30)), 1);

        var store = new TraceStore(log.Build([fetch, getRow]), timeline);

        var writes = new WatchHitStore();

        writes.Add(new WatchHit(22, 0, FetchedRow, Writer, Thread, 8, 0, 1), BitConverter.GetBytes(0x8000UL));

        writes.Add(new WatchHit(25, 0, RowSlot, Writer, Thread, 8, 0, 1), BitConverter.GetBytes(FetchedRow));

        MemoryHistoryAllocation[] allocations =
        [
            new(new MemoryBlock(FetchedRow, 0x40, Thread, At(5), TracePosition.Unknown), false),
            new(new MemoryBlock(RowSlot, 8, Thread, At(5), TracePosition.Unknown), false)
        ];

        var builder = new MemoryHistoryBuilder(allocations,
                                               [0, 0],
                                               new Dictionary<ulong, TracePosition>(),
                                               timeline);

        return (store, builder.Build(new WatchResult(writes, 2)).Store);
    }

    private static (TraceStore Store, MemoryHistoryStore History) BuildArgument()
    {
        var tree = new CallTree();

        var fetch = tree.AddCall(tree.Root, Frame("TestSession", "Fetch", Fetch, Session), 1);
        var getPage = tree.AddCall(fetch, Frame("TestPageManager", "GetPage", GetPage, PageManager), 1);

        var spans = new ReplaySpans();

        spans.Add([Span(0, 10, 60, 0), Span(1, 20, 30, 0)]);

        CallNode[] replayed =
        [
            new(-1, Fetch, Session, 1),
            new(0, GetPage, PageManager, 1)
        ];

        var timeline = spans.Build(replayed, [fetch, getPage]);

        var log = new ReplayCallLog();

        log.AddChunk(Fetch, Session, Chunk(Row(10, rcx: Session, endSequence: 60)), 1);
        log.AddChunk(GetPage, PageManager, Chunk(Row(20, rcx: PageManager, rdx: PageHandle, replayNodeIndex: 1, endSequence: 30)), 1);

        var store = new TraceStore(log.Build([fetch, getPage]), timeline);

        var block = new MemoryBlock(PageHandle, 0x28, Thread, At(5), TracePosition.Unknown);

        var writes = new WatchHitStore();

        writes.Add(new WatchHit(25, 0, PageHandle, Writer, Thread, 8, 0, 1), BitConverter.GetBytes(0x6000UL));

        var builder = new MemoryHistoryBuilder([new MemoryHistoryAllocation(block, false)],
                                               [0],
                                               new Dictionary<ulong, TracePosition>(),
                                               timeline);

        return (store, builder.Build(new WatchResult(writes, 1)).Store);
    }

    private static CallTreeFrame Frame(string className, string method, ulong address, ulong instance) => new()
    {
        Module = new("sqlmin"),
        Rva = (uint)address,
        Address = address,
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
}
