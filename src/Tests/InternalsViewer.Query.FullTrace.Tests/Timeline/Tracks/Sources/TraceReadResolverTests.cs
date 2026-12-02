using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.Events.Operators;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Tests.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;
using InternalsViewer.Query.FullTrace.Timeline.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Ticks;
using InternalsViewer.Query.FullTrace.Timeline.Tracks;
using InternalsViewer.Query.Plans.Model;
using static InternalsViewer.Query.FullTrace.Tests.TraceCallRowHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Usage;
using InternalsViewer.Query.FullTrace.Timeline.Lifetimes;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Spans.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources;

namespace InternalsViewer.Query.FullTrace.Tests.Timeline.Tracks.Sources;

[Trait("Category", "Unit")]
public class TraceReadResolverTests
{
    private const uint Thread = 7;

    private const string ReadTrack = "Read";

    private const ulong Helper = 0x1000;

    private const ulong GetFunction = 0x2000;

    private const ulong ReadAheadFunction = 0x3000;

    private const ulong GetFromDiskFunction = 0x4000;

    private const ulong BufferPool = 0x1F4_0000_0100;

    private const ulong JoinIterator = 0x1F4_0000_1000;

    private const ulong ScanIterator = 0x1F4_0000_2000;

    private static readonly ExecutionOperatorEvent Join = new()
    {
        Name = "Nested Loops",
        OperatorDescription = "Nested Loops",
        PlanNodeIdentifier = new PlanNodeIdentifier(1, 0)
    };

    private static readonly ExecutionOperatorEvent Scan = new()
    {
        Name = "Table Scan",
        OperatorDescription = "Table Scan",
        PlanNodeIdentifier = new PlanNodeIdentifier(1, 1),
        ParentNodeId = 0
    };

    private static readonly CallNode[] Nodes =
    [
        new(-1, Helper, JoinIterator, 1),
        new(0, Helper, ScanIterator, 1),
        new(1, GetFunction, BufferPool, 1),
        new(0, ReadAheadFunction, BufferPool, 1),
        new(-1, GetFunction, BufferPool, 1),
        new(2, GetFromDiskFunction, BufferPool, 1)
    ];

    private static byte PageReadValue => GetValue("Page Read");

    private static byte ReadAheadValue => GetValue("Read Ahead");

    [Fact]
    public void A_Buffer_Pool_Get_Is_A_One_Page_Read_Over_Its_Call()
    {
        var (reads, calls) = Build();

        var read = Assert.Single(reads.GetAllTicks(), r => r.Value == PageReadValue && r.Operator is not null);

        Assert.Equal(((new PageAddress(1, 1056), 1, false), At(20), At(25)),
                     (GetRead(calls, read), read.Span.From.Position, read.Span.To.Position));
    }

    [Fact]
    public void A_Read_Ahead_Reads_The_Page_Count_In_Its_Third_Argument()
    {
        var (reads, calls) = Build();

        var read = Assert.Single(reads.GetAllTicks(), r => r.Value == ReadAheadValue);

        Assert.Equal((new PageAddress(1, 1536), 40, true), GetRead(calls, read));
    }

    [Fact]
    public void A_Read_Belongs_To_The_Innermost_Operator_Call_Around_It()
    {
        var reads = Build().Reads;

        Assert.Same(Scan, reads.GetAllTicks().Single(r => r.Value == PageReadValue && r.Operator is not null).Operator);

        Assert.Same(Join, reads.GetAllTicks().Single(r => r.Value == ReadAheadValue).Operator);
    }

    [Fact]
    public void A_Read_Outside_Every_Operator_Call_Is_Not_Kept()
        => Assert.DoesNotContain(Build().Reads.GetAllTicks(), r => r.Span.From.Position == At(70));

    [Fact]
    public void Buffer_Pool_Functions_Other_Than_Get_And_ReadAhead_Are_Not_Reads()
    {
        Assert.Equal(2, Build().Reads.Count);
    }

    [Fact]
    public void Reads_Are_Indexed_By_The_Operator_And_Thread_That_Made_Them()
    {
        var reads = Build().Reads;

        Assert.Equal((1, 1, null),
                     (reads.GetTicks(Scan, Thread)?.Count, reads.GetTicks(Join, Thread)?.Count, reads.GetTicks(Scan, Thread + 1)?.Count));
    }

    [Fact]
    public void The_Nearest_Read_Of_An_Operator_Within_The_Tolerance_Is_Found()
    {
        var reads = Build().Reads.GetTicks(Scan, Thread)!;

        Assert.Equal((At(20), (TracePosition?)null),
                     (reads.GetNearest(TraceTimelineAxis.Position, 28, 5)?.Span.From.Position,
                      reads.GetNearest(TraceTimelineAxis.Position, 40, 5)?.Span.From.Position));
    }

    private static (TraceTickSeries Reads, TraceCallStore Calls) Build()
    {
        CallSpan[] spans =
        [
            Span(0, 10, 60),
            Span(1, 15, 30),
            Span(2, 20, 25),
            Span(3, 35, 45),
            Span(4, 70, 72, callIndex: 1),
            Span(5, 21, 24)
        ];

        var builder = new ReplaySpans();

        builder.Add(spans);

        var tree = new CallTree();

        var join = tree.AddCall(tree.Root, Frame(Helper, JoinIterator, "CQScanNLJoinNew", "GetRow"), 1);

        var scan = tree.AddCall(join, Frame(Helper, ScanIterator, "CQScanTableScanNew", "GetRow"), 1);

        var scanGet = tree.AddCall(scan, Frame(GetFunction, BufferPool, "BPool", "Get"), 1);

        var readAhead = tree.AddCall(join, Frame(ReadAheadFunction, BufferPool, "BPool", "ReadAhead"), 1);

        var rootGet = tree.AddCall(tree.Root, Frame(GetFunction, BufferPool, "BPool", "Get"), 1);

        var fromDisk = tree.AddCall(scanGet, Frame(GetFromDiskFunction, BufferPool, "BPool", "GetFromDisk"), 1);

        CallTreeNode[] nodes = [join, scan, scanGet, readAhead, rootGet, fromDisk];

        var timeline = builder.Build(Nodes, nodes);

        var store = new ReplayCallLog();

        store.AddChunk(Helper, JoinIterator, Chunk(Call(10, 60, 0)), 1);

        store.AddChunk(Helper, ScanIterator, Chunk(Call(15, 30, 1)), 1);

        store.AddChunk(GetFunction, BufferPool, Chunk(Call(20, 25, 2), Call(70, 72, 4)), 2);

        store.AddChunk(ReadAheadFunction, BufferPool, Chunk(Call(35, 45, 3, pageCount: 40)), 1);

        store.AddChunk(GetFromDiskFunction, BufferPool, Chunk(Call(21, 24, 5, pageCount: 1)), 1);

        store.AddLocator(GetFunction, BufferPool, 0, Page(1, 1056), false);

        store.AddLocator(GetFunction, BufferPool, 1, Page(1, 1), false);

        store.AddLocator(ReadAheadFunction, BufferPool, 0, Page(1, 1536), false);

        store.AddLocator(GetFromDiskFunction, BufferPool, 0, Page(1, 1056), false);

        var calls = store.Build(nodes);

        TraceOperatorLifetime[] lifetimes =
        [
            new(Thread, Join, 0, [Whole()], MemoryUsageCurve.Empty, timeline.Scale) { Instances = [JoinIterator] },
            new(Thread, Scan, 1, [Whole()], MemoryUsageCurve.Empty, timeline.Scale) { Instances = [ScanIterator] }
        ];

        var trace = new TraceResult(new CallTree(), new TraceStore(calls, timeline))
        {
            Lifetimes = new TraceOperatorLifetimeList(lifetimes)
        };

        TraceTrackRule[] rules = [.. TraceTrackRule.GetPredefined().Where(d => d.Name == ReadTrack)];

        return (TraceTrackBuilder.BuildTrack(trace, rules, r => TraceTrackBuilder.Build(trace, r)).Series, calls);
    }

    private static byte GetValue(string label)
        => (byte)TraceTrackRule.GetPredefined().Where(d => d.Name == ReadTrack).ToList().FindIndex(r => r.Label == label);

    private static (PageAddress Page, int PageCount, bool IsReadAhead)? GetRead(TraceCallStore calls, TraceTick read)
        => TraceReadResolver.GetRead(read.Node.Frame!, calls.GetCallList(read.FunctionAddress, read.InstanceAddress)![read.CallIndex]);

    private static ulong[] Call(ulong start, ulong end, int replayNodeIndex, ulong pageCount = 0)
    {
        var row = Row(start, flags: Thread | TraceCallColumnSet.ReturnedFlag, rcx: BufferPool, replayNodeIndex: replayNodeIndex, endSequence: end);

        row[TraceCallColumnSet.IntegerOffset + 3] = pageCount;

        return row;
    }

    private static Locator Page(short file, int page) => new(2, LocatorValueType.Page, ((ulong)(ushort)file << 32) | (uint)page);

    private static CallTreeFrame Frame(ulong address, ulong instance, string className, string method) => new()
    {
        Module = new("sqlmin"),
        Rva = 0x10,
        Address = address,
        InstanceAddress = instance,
        Function = new FrameFunction
        {
            ClassName = className,
            MethodName = method,
            SymbolCategory = SymbolCategory.Unknown
        }
    };

    private static TraceSpan Whole() => new(new TracePoint(At(0), 0), new TracePoint(At(1000), 1000), 0, 0, TraceSpanFlags.None);

    private static CallSpan Span(int replayNodeIndex, ulong start, ulong end, uint callIndex = 0) => new(start, 0, end, 0, start, end, replayNodeIndex, Thread, callIndex, 1);
}
