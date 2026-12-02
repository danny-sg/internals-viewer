using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.QueryTree;

public class QueryTreeViewModelTests
{
    [Fact]
    public void A_Link_Ends_On_The_Row_Of_The_Field_It_Reads()
    {
        var instruction = Node(4, 0, TraceCompileNodeType.EmbeddedObject, "GetData") with { Sources = [3] };

        TraceCompileSnapshotNode[] nodes =
        [
            Node(1, 0, TraceCompileNodeType.LinkedObject, "Prefetch Buffer"),
            Node(2, 1, TraceCompileNodeType.EmbeddedObject, "Column 1", "Slots", 0),
            Node(3, 1, TraceCompileNodeType.EmbeddedObject, "Column 2", "Slots", 1)
        ];

        var plan = QueryTreeRowPlan.Build(nodes,
                                          (n, depth, _, name) => new QueryTreeRow { Name = name ?? n.Title, Depth = depth });

        Dictionary<long, (long Box, int Depth)> owners = new() { [2] = (1, 0), [3] = (1, 0) };

        Assert.Equal((plan.EmbeddedRows[3], 3L), QueryTreeViewModel.GetTargetRow(instruction, 1, owners, plan));
    }

    [Fact]
    public void A_Link_To_A_Collapsed_Node_Ends_On_The_Row_It_Is_Collapsed_Under()
    {
        static (long Box, int Row) GetShown(long node, int row) => node == 5 ? (1, 3) : (node, row);

        Assert.Equal(new QueryTreeLink(2, 0, 1, TargetRow: 3),
                     QueryTreeViewModel.GetShownLink(new QueryTreeLink(2, 0, 5, TargetRow: 0), GetShown));
    }

    [Fact]
    public void A_Link_Collapsed_Into_One_Node_Is_Not_Drawn()
        => Assert.Null(QueryTreeViewModel.GetShownLink(new QueryTreeLink(5, 0, 6), (_, _) => (1, 3)));

    [Fact]
    public void Next_And_Previous_Row_Step_From_The_Playhead()
    {
        TracePoint[] rows = [Row(10), Row(20), Row(30)];

        Assert.Equal((Row(30), Row(10), Row(20), Row(10)),
                     (QueryTreeViewModel.GetRow(rows, At(20), true),
                      QueryTreeViewModel.GetRow(rows, At(20), false),
                      QueryTreeViewModel.GetRow(rows, At(15), true),
                      QueryTreeViewModel.GetRow(rows, At(15), false)));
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

        var (previous, next) = QueryTreeViewModel.GetNearestSteps(nodes, p => p != At(18));

        Assert.Equal((1L, 3L), (previous?.Key, next?.Key));
    }

    [Fact]
    public void There_Is_No_Row_Past_The_First_Or_Last()
    {
        TracePoint[] rows = [Row(10), Row(20)];

        Assert.Equal(((TracePoint?)null, (TracePoint?)null),
                     (QueryTreeViewModel.GetRow(rows, At(20), true), QueryTreeViewModel.GetRow(rows, At(10), false)));
    }

    [Fact]
    public void Flows_Start_After_The_Shown_Position_And_Are_Kept_When_The_Tree_Reloads_In_Place()
    {
        Assert.Equal((At(10), At(5), (TracePosition?)null, (TracePosition?)null),
                     (QueryTreeViewModel.GetFlowsAfter(true, At(10), At(20), At(5)),
                      QueryTreeViewModel.GetFlowsAfter(true, At(20), At(20), At(5)),
                      QueryTreeViewModel.GetFlowsAfter(true, At(30), At(20), At(5)),
                      QueryTreeViewModel.GetFlowsAfter(true, null, At(20), At(5))));
    }

    [Fact]
    public void Nothing_Flows_While_The_Timeline_Is_Stopped()
    {
        Assert.Equal(((TracePosition?)null, (TracePosition?)null),
                     (QueryTreeViewModel.GetFlowsAfter(false, At(10), At(20), At(5)),
                      QueryTreeViewModel.GetFlowsAfter(false, At(20), At(20), At(5))));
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
