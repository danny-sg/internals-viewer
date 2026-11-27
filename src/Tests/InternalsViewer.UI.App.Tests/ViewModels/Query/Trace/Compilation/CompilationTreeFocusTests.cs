using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeFocusTests
{
    private const TraceCompileNodeType Box = TraceCompileNodeType.LinkedObject;

    private const TraceCompileNodeType Row = TraceCompileNodeType.EmbeddedObject;

    private static TraceCompileSnapshotNode[] Nodes =>
    [
        Node(1, -1, Box, "Statement"),
        Node(2, 1, Box, "Output Executor", "Output Executor"),
        Node(3, 2, Box, "Program", "Program"),
        Node(4, 3, Row, "GetData", "Instructions", 0) with { Sources = [9] },
        Node(5, 3, Row, "End", "Instructions", 1),
        Node(6, 1, Box, "Operator", "Query Scan"),
        Node(7, 6, Box, "Prefetch Buffer", "Prefetch Buffer"),
        Node(8, 6, Box, "Range Enumerator", "Range Enumerator"),
        Node(9, 7, Row, "Column 1", "Slots", 0),
        Node(10, 7, Row, "Column 2", "Slots", 1)
    ];

    [Fact]
    public void Focus_Keeps_The_Path_And_The_Boxes_That_Lead_To_It()
        => Assert.Equal([2, 3, 4, 6, 7, 9], CompilationTreeFocus.Apply(Nodes, 4).Select(n => n.Key).Order());

    [Fact]
    public void A_Box_Whose_Parent_Is_Left_Out_Hangs_From_Nothing()
    {
        var focused = CompilationTreeFocus.Apply(Nodes, 4).ToDictionary(n => n.Key);

        Assert.Equal((-1L, (string?)null, 2L), (focused[2].Parent, focused[2].Field, focused[3].Parent));
    }

    [Fact]
    public void Focus_On_A_Node_Not_In_The_Tree_Changes_Nothing()
        => Assert.Equal(Nodes.Length, CompilationTreeFocus.Apply(Nodes, 99).Count);

    private static TraceCompileSnapshotNode Node(long key,
                                                 long parent,
                                                 TraceCompileNodeType type,
                                                 string title,
                                                 string? field = null,
                                                 int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };
}
