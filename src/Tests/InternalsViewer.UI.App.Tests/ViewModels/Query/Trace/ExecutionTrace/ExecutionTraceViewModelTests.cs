using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.ExecutionTrace;

public class ExecutionTraceViewModelTests
{
    [Fact]
    public void Next_And_Previous_Row_Step_From_The_Playhead()
    {
        TracePoint[] rows = [Row(10), Row(20), Row(30)];

        Assert.Equal((Row(30), Row(10), Row(20), Row(10)),
                     (ExecutionTraceViewModel.GetRow(rows, At(20), true),
                      ExecutionTraceViewModel.GetRow(rows, At(20), false),
                      ExecutionTraceViewModel.GetRow(rows, At(15), true),
                      ExecutionTraceViewModel.GetRow(rows, At(15), false)));
    }

    [Fact]
    public void Next_And_Previous_Breakpoint_Go_To_The_Nearest_Hit()
    {
        TracePoint[] hits = [Row(10), Row(20), Row(30)];

        Assert.Equal((Row(30), Row(10), Row(20), Row(10), (TracePoint?)null),
                     (ExecutionTraceViewModel.GetAdjacentHit(hits, At(20), true),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(20), false),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(15), true),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(15), false),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(30), true)));
    }

    [Fact]
    public void Play_Stops_At_The_First_Hit_After_The_Previous_Playhead()
    {
        TracePoint[] hits = [Row(10), Row(20), Row(30)];

        Assert.Equal((Row(20), Row(20), (TracePoint?)null),
                     (ExecutionTraceViewModel.GetFirstHit(hits, At(10), At(25)),
                      ExecutionTraceViewModel.GetFirstHit(hits, At(15), At(20)),
                      ExecutionTraceViewModel.GetFirstHit(hits, At(20), At(29))));
    }

    [Fact]
    public void An_Instruction_Step_Goes_To_The_Nearest_Step_Of_Any_Executor()
    {
        TraceCompileSnapshotNode Executor(long key, ulong previous, ulong next)
            => Node(key, 0, TraceCompileNodeType.LinkedObject, "CEsExec") with
            {
                IsSteppable = true,
                PreviousStep = Row(previous),
                NextStep = Row(next)
            };

        TraceCompileSnapshotNode[] nodes =
        [
            Executor(1, 12, 40),
            Executor(2, 18, 25),
            Executor(3, 5, 22),
            Node(4, 0, TraceCompileNodeType.LinkedObject, "CEsComp")
        ];

        var (previous, next) = ExecutionTraceViewModel.GetNearestSteps(nodes, p => p != At(18));

        Assert.Equal((1L, 3L), (previous?.Key, next?.Key));
    }

    [Fact]
    public void There_Is_No_Row_Past_The_First_Or_Last()
    {
        TracePoint[] rows = [Row(10), Row(20)];

        Assert.Equal(((TracePoint?)null, (TracePoint?)null),
                     (ExecutionTraceViewModel.GetRow(rows, At(20), true), ExecutionTraceViewModel.GetRow(rows, At(10), false)));
    }

    [Fact]
    public void Flows_Start_After_The_Shown_Position_And_Are_Kept_When_The_Tree_Reloads_In_Place()
    {
        Assert.Equal((At(10), At(5), (TracePosition?)null, (TracePosition?)null),
                     (ExecutionTraceViewModel.GetFlowsAfter(true, At(10), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(true, At(20), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(true, At(30), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(true, null, At(20), At(5))));
    }

    [Fact]
    public void Nothing_Flows_While_The_Timeline_Is_Stopped()
    {
        Assert.Equal(((TracePosition?)null, (TracePosition?)null),
                     (ExecutionTraceViewModel.GetFlowsAfter(false, At(10), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(false, At(20), At(20), At(5))));
    }

    private static TracePosition At(ulong sequence) => new(sequence, 0);

    private static TracePoint Row(ulong sequence) => new(At(sequence), sequence);

    private static TraceCompileSnapshotNode Node(long key,
                                                 long parent,
                                                 TraceCompileNodeType type,
                                                 string title,
                                                 string? field = null,
                                                 int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };
}
