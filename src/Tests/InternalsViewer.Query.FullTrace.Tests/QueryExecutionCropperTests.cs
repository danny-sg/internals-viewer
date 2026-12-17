using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Replay.Native;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Replay;

namespace InternalsViewer.Query.FullTrace.Tests;

[Trait("Category", "Unit")]
public class QueryExecutionCropperTests
{
    [Fact]
    public void The_Query_Is_Rooted_At_Its_Execution_Leaving_Out_Compilation()
    {
        var tree = new CallTree();

        var source = tree.AddCall(tree.AddCall(tree.Root, Frame("ThreadEntry", "m", 0x10), 1), Frame("CSQLSource", "Execute", 0x20), 1);

        tree.AddCall(source, Frame("CSQLSource", "Transform", 0x30), 1);

        var execute = tree.AddCall(source, Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        tree.AddCall(execute, Frame("CQScanTableScanNew", "GetRow", 0x50), 5);

        Assert.Same(execute, Assert.Single(QueryExecutionCropper.GetRoots(tree)));
    }

    [Fact]
    public void The_Query_Is_Rooted_At_The_Statement_Leaving_Out_The_Batch_Around_It()
    {
        var tree = new CallTree();

        var thread = tree.AddCall(tree.Root, Frame("ThreadEntry", "m", 0x10), 1);

        var batch = tree.AddCall(thread, Frame("CMsqlExecContext", "FExecute", 0x18), 1);

        tree.AddCall(batch, Frame("CXStmtQuery", "XretSchemaChanged", 0x80), 1);

        var statement = tree.AddCall(batch, Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        tree.AddCall(batch, Frame("LockOwner", "RemoveGrantedLockOwner", 0x90), 3);

        Assert.Same(statement, Assert.Single(QueryExecutionCropper.GetRoots(tree)));
    }

    [Fact]
    public void An_Inner_Statement_Stays_Under_The_Statement_That_Ran_It()
    {
        var tree = new CallTree();

        var thread = tree.AddCall(tree.Root, Frame("ThreadEntry", "m", 0x10), 1);

        var statement = tree.AddCall(thread, Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        var function = tree.AddCall(statement, Frame("CUdfExecInfo", "Execute", 0x50), 1);

        tree.AddCall(function, Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        Assert.Same(statement, Assert.Single(QueryExecutionCropper.GetRoots(tree)));
    }

    [Fact]
    public void A_Thread_That_Never_Executes_The_Query_Keeps_Its_Own_Root()
    {
        var tree = new CallTree();

        tree.AddCall(tree.AddCall(tree.Root, Frame("ThreadEntry", "m", 0x10), 1), Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        var worker = tree.AddCall(tree.Root, Frame("SubprocEntrypoint", "m", 0x60), 1);

        tree.AddCall(worker, Frame("CQScanXProducerNew", "GetRow", 0x70, SymbolCategory.Iterator), 3);

        Assert.Equal(["CXStmtQuery::ErsqExecuteQuery", "SubprocEntrypoint::m"],
                     QueryExecutionCropper.GetRoots(tree).Select(n => n.Symbol).Order());
    }

    [Fact]
    public void A_Root_That_Neither_Executes_The_Query_Nor_Runs_The_Plan_Is_Dropped()
    {
        var tree = new CallTree();

        tree.AddCall(tree.AddCall(tree.Root, Frame("ThreadEntry", "m", 0x10), 1), Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        tree.AddCall(tree.Root, Frame("CXStmtQuery", "XretSchemaChanged", 0x80), 2);

        tree.AddCall(tree.AddCall(tree.Root, Frame("SystemTaskEntryPoint", "m", 0x90), 1), Frame("CheckpointTask", "Run", 0xA0), 4);

        Assert.Equal(["CXStmtQuery::ErsqExecuteQuery"], QueryExecutionCropper.GetRoots(tree).Select(n => n.Symbol));
    }

    [Fact]
    public void A_Compilation_On_Its_Own_Root_Is_Dropped_Though_It_Calls_Iterator_Code()
    {
        var tree = new CallTree();

        var transform = tree.AddCall(tree.Root, Frame("CSQLSource", "Transform", 0x30), 1);

        var compile = tree.AddCall(transform, Frame("CSQLSource", "FCompile", 0x38), 1);

        tree.AddCall(compile, Frame("CUpdUtil", "LoadConstraints", 0x58, SymbolCategory.Iterator), 1);

        tree.AddCall(tree.AddCall(tree.Root, Frame("CSQLSource", "Execute", 0x20), 1), Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        Assert.Equal(["CXStmtQuery::ErsqExecuteQuery"], QueryExecutionCropper.GetRoots(tree).Select(n => n.Symbol));
    }

    [Fact]
    public void A_Tree_Without_The_Query_Execution_Is_Not_Cropped()
    {
        var tree = new CallTree();

        tree.AddCall(tree.Root, Frame("ThreadEntry", "m", 0x10), 1);

        Assert.Empty(QueryExecutionCropper.GetRoots(tree));
    }

    [Fact]
    public void A_Trace_Keeps_Compilation_While_Its_Query_Timeline_Starts_At_The_Execution()
    {
        var tree = new CallTree();

        var source = tree.AddCall(tree.Root, Frame("CSQLSource", "Execute", 0x20), 1);

        var transform = tree.AddCall(source, Frame("CSQLSource", "Transform", 0x30), 1);

        var execute = tree.AddCall(source, Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        var builder = new ReplaySpans();

        builder.Add([Span(0, 0, 100), Span(1, 10, 20), Span(2, 30, 90)]);

        var timeline = builder.Build([new(-1, 0x20, 0, 1), new(0, 0x30, 0, 1), new(0, 0x40, 0, 1)], [source, transform, execute]);

        var trace = new TraceResult(tree, new TraceStore(new ReplayCallLog().Build(), timeline));

        Assert.Equal((3L, 1L), (trace.Store.Timeline.SpanCount, trace.Repository.QueryTimeline.SpanCount));
    }

    [Fact]
    public void Activity_Is_Spread_Over_The_Window_It_Is_Set_To()
    {
        var tree = new CallTree();

        var source = tree.AddCall(tree.Root, Frame("CSQLSource", "Execute", 0x20), 1);

        var transform = tree.AddCall(source, Frame("CSQLSource", "Transform", 0x30), 1);

        var execute = tree.AddCall(source, Frame("CXStmtQuery", "ErsqExecuteQuery", 0x40), 1);

        var scan = tree.AddCall(execute, Frame("CQScanTableScanNew", "GetRow", 0x50), 2);

        var builder = new ReplaySpans();

        builder.Add([Span(0, 0, 100), Span(1, 10, 20), Span(2, 30, 90), Span(3, 32, 35), Span(3, 80, 85)]);

        var timeline = builder.Build([new(-1, 0x20, 0, 1), new(0, 0x30, 0, 1), new(0, 0x40, 0, 1), new(2, 0x50, 0, 1)],
                                     [source, transform, execute, scan]);

        var trace = new TraceResult(tree, new TraceStore(new ReplayCallLog().Build(), timeline));

        trace.Repository.SetActivityWindow(trace.Repository.QueryTimeline);

        Assert.Equal([0, 3, 80], Buckets(execute));

        trace.Repository.SetActivityWindow(trace.Store.Timeline);

        Assert.Equal([28, 30, 76], Buckets(execute));
    }

    private static CallSpan Span(int replayNodeIndex, ulong start, ulong end)
        => new(1, start, 1, end, start, end, replayNodeIndex, 7, 0, 1);

    private static int[] Buckets(CallTreeNode node)
        => [.. Enumerable.Range(0, node.SubtreeActivityCounts.Length).Where(i => node.SubtreeActivityCounts[i] > 0)];

    private static CallTreeFrame Frame(string className,
                                        string methodName,
                                        uint rva,
                                        SymbolCategory category = SymbolCategory.Unknown) => new()
    {
        Module = new("sqllang"),
        Address = rva,
        Rva = rva,
        Function = new FrameFunction { ClassName = className, MethodName = methodName, SymbolCategory = category }
    };
}
