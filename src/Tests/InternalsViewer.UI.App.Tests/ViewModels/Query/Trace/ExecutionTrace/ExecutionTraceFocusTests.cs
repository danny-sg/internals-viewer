using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.ExecutionTrace;

public class ExecutionTraceFocusTests
{
    private const TraceCompileNodeType Linked = TraceCompileNodeType.LinkedObject;

    private const TraceCompileNodeType Row = TraceCompileNodeType.EmbeddedObject;

    private static List<TraceCompileSnapshotNode> Nodes =>
    [
        Node(1, -1, Linked, "Statement"),
        Node(2, 1, Linked, "Output Executor", "Output Executor"),
        Node(3, 2, Linked, "Program", "Program"),
        Node(4, 3, Row, "GetData", "Instructions", 0) with { Sources = [9] },
        Node(5, 3, Row, "End", "Instructions", 1),
        Node(6, 1, Linked, "Operator", "Query Scan"),
        Node(7, 6, Linked, "Prefetch Buffer", "Prefetch Buffer"),
        Node(8, 6, Linked, "Range Enumerator", "Range Enumerator"),
        Node(9, 7, Row, "Column 1", "Slots", 0),
        Node(10, 7, Row, "Column 2", "Slots", 1)
    ];

    [Fact]
    public void Focus_Keeps_The_Path_And_The_Nodes_That_Lead_To_It()
        => Assert.Equal([2, 3, 4, 6, 7, 9], ExecutionTraceFocus.Apply(Nodes, 4).Select(n => n.Key).Order());

    [Fact]
    public void A_Node_Whose_Parent_Is_Left_Out_Hangs_From_Nothing()
    {
        var focused = ExecutionTraceFocus.Apply(Nodes, 4).ToDictionary(n => n.Key);

        Assert.Equal((-1L, (string?)null, 2L), (focused[2].Parent, focused[2].Field, focused[3].Parent));
    }

    [Fact]
    public void Focus_On_A_Node_Not_In_The_Tree_Changes_Nothing()
        => Assert.Equal(Nodes.Count, ExecutionTraceFocus.Apply(Nodes, 99).Count);

    private static TraceCompileSnapshotNode Node(long key,
                                                 long parent,
                                                 TraceCompileNodeType type,
                                                 string title,
                                                 string? field = null,
                                                 int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };
}
