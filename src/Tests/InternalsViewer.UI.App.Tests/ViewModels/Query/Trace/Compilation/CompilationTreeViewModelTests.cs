using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeViewModelTests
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

        var plan = CompilationTreeRowPlan.Build(nodes,
                                                (n, depth, _, name) => new CompilationTreeRow { Name = name ?? n.Title, Depth = depth });

        Dictionary<long, (long Box, int Depth)> owners = new() { [2] = (1, 0), [3] = (1, 0) };

        Assert.Equal((plan.EmbeddedRows[3], 3L), CompilationTreeViewModel.GetTargetRow(instruction, 1, owners, plan));
    }

    [Fact]
    public void A_Link_To_A_Collapsed_Box_Ends_On_The_Row_It_Is_Collapsed_Under()
    {
        static (long Box, int Row) GetShown(long box, int row) => box == 5 ? (1, 3) : (box, row);

        Assert.Equal(new CompilationTreeLink(2, 0, 1, TargetRow: 3),
                     CompilationTreeViewModel.GetShownLink(new CompilationTreeLink(2, 0, 5, TargetRow: 0), GetShown));
    }

    [Fact]
    public void A_Link_Collapsed_Into_One_Box_Is_Not_Drawn()
        => Assert.Null(CompilationTreeViewModel.GetShownLink(new CompilationTreeLink(5, 0, 6), (_, _) => (1, 3)));

    [Fact]
    public void Next_And_Previous_Row_Step_From_The_Playhead()
    {
        TracePoint[] rows = [Row(10), Row(20), Row(30)];

        Assert.Equal((Row(30), Row(10), Row(20), Row(10)),
                     (CompilationTreeViewModel.GetRow(rows, At(20), true),
                      CompilationTreeViewModel.GetRow(rows, At(20), false),
                      CompilationTreeViewModel.GetRow(rows, At(15), true),
                      CompilationTreeViewModel.GetRow(rows, At(15), false)));
    }

    [Fact]
    public void There_Is_No_Row_Past_The_First_Or_Last()
    {
        TracePoint[] rows = [Row(10), Row(20)];

        Assert.Equal(((TracePoint?)null, (TracePoint?)null),
                     (CompilationTreeViewModel.GetRow(rows, At(20), true), CompilationTreeViewModel.GetRow(rows, At(10), false)));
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
