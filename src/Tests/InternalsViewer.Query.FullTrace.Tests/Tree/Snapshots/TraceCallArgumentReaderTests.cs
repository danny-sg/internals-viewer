using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Snapshots;

[Trait("Category", "Unit")]
public class TraceCallArgumentReaderTests
{
    private const ulong RowAddress = 0x5000;

    private const uint Thread = 7;

    private const string GetLockFunction = "GetTestLock";

    private const string LockFunction = "lck_testInternal<0>";

    [Fact]
    public void A_Caller_Call_Counts_As_A_Call_On_The_Object_Of_The_Nearest_Method_Below_It()
    {
        var calls = Read("AcquireLock");

        Assert.Equal(("GetTestLock,TestRow::AcquireLock,lck_testInternal<0>",
                      "5000 TestRow AcquireLock,5000 TestRow GetTestLock,5000 TestRow lck_testInternal<0>",
                      "AcquireLock; AcquireLock GetTestLock; AcquireLock GetTestLock lck_testInternal<0>",
                      3,
                      1),
                     (string.Join(",", calls.GetMethods("TestRow")),
                      string.Join(",", calls.GetStack(At(1, 12)).Select(c => $"{c.Instance:X} {c.ClassName} {c.MethodName}")),
                      string.Join("; ", calls.GetNestedCalls(At(1, 0), At(1, 40), c => c == "TestRow")
                                             .Select(c => string.Join(" ", c.Select(s => s.MethodName)))),
                      calls.GetClassCalls("TestRow", c => c == "TestRow").Length,
                      calls.GetCalls(RowAddress, LockFunction).Length));
    }

    [Fact]
    public void A_Caller_Call_Made_From_A_Constructor_Is_Not_Shown()
    {
        var calls = Read("TestRow");

        Assert.Equal((string.Empty, "TestRow", 0),
                     (string.Join(",", calls.GetMethods("TestRow")),
                      string.Join(",", calls.GetStack(At(1, 12)).Select(c => c.MethodName)),
                      calls.GetCalls(RowAddress, LockFunction).Length));
    }

    private static TraceTreeCallMap Read(string methodName)
    {
        var tree = new CallTree();

        var method = tree.AddCall(tree.Root, Frame("TestRow", methodName, 0x10), 1);

        var getLock = tree.AddCall(method, Frame(null, GetLockFunction, 0x20), 1);

        var lockCall = tree.AddCall(getLock, Frame(null, LockFunction, 0x30), 1);

        CallNode[] nodes = [new(-1, 0x10, 0, 1), new(0, 0x20, 0, 1), new(1, 0x30, 0, 1)];

        CallSpan[] spans = [Span(0, 0, 40), Span(1, 5, 30), Span(2, 10, 20)];

        var builder = new ReplaySpans();

        builder.Add(spans);

        var log = new ReplayCallLog();

        for (var index = 0; index < spans.Length; index++)
        {
            var row = TraceCallRowHelper.Row(1,
                                             flags: Thread,
                                             rcx: index == 0 ? RowAddress : 0x9000,
                                             replayNodeIndex: index,
                                             steps: spans[index].FromSteps,
                                             endSequence: 1,
                                             endSteps: spans[index].ToSteps);

            log.AddChunk(nodes[index].FunctionAddress, nodes[index].InstanceAddress, TraceCallRowHelper.Chunk(row), 1);
        }

        var store = new TraceStore(log.Build(), builder.Build(nodes, [method, getLock, lockCall]));

        return TraceCallArgumentReader.Read(store, _ => null, f => f is GetLockFunction or LockFunction);
    }

    private static CallSpan Span(int replayNodeIndex, ulong start, ulong end)
        => new(1, start, 1, end, start, end, replayNodeIndex, Thread, 0, 1);

    private static CallTreeFrame Frame(string? className, string methodName, uint rva) => new()
    {
        Module = new("sqlmin"),
        Address = rva,
        Rva = rva,
        Function = new FrameFunction { ClassName = className, MethodName = methodName }
    };
}
