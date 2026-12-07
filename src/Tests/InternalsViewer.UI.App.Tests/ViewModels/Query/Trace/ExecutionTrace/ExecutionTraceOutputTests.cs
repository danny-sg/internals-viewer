using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.ExecutionTrace;

public class ExecutionTraceOutputTests
{
    private const TraceCompileNodeType Linked = TraceCompileNodeType.LinkedObject;

    private const TraceCompileNodeType Row = TraceCompileNodeType.EmbeddedObject;

    private const string Panel = "Query Output";

    private static List<TraceCompileSnapshotNode> Nodes =>
    [
        Node(1, -1, Linked, "Statement"),
        Node(2, 1, Linked, "Output Executor", "Output Executor") with { Panel = Panel, PanelRoot = 2 },
        Node(3, 2, Linked, "Client Row", "Operands") with { Panel = Panel, PanelRoot = 2 },
        Node(4, 3, Linked, "TDS Buffer") with { IsDetached = true, IsOwned = true, Panel = Panel, PanelRoot = 2 },
        Node(5, 4, Row, "Column 1", "Columns", 0),
        Node(6, 1, Linked, "Output Format", "Output Format") with { Links = [4] },
        Node(7, 1, Linked, "Prefetch Buffer", "Prefetch Buffer") with { Fills = [4], IdleFills = [4] }
    ];

    [Fact]
    public void A_Shown_Output_Box_Hangs_From_Nothing_Off_The_Panel()
    {
        var output = ExecutionTraceOutput.Apply(Nodes, true).Single(n => n.Key == 4);

        Assert.Equal((-1L, false, (long?)null, (string?)null), (output.Parent, output.IsOwned, output.PanelRoot, output.Panel));
    }

    [Fact]
    public void The_Object_A_Shown_Output_Box_Hung_From_Links_To_It()
        => Assert.Equal([4], ExecutionTraceOutput.Apply(Nodes, true).Single(n => n.Key == 3).Links);

    [Fact]
    public void A_Shown_Output_Box_Keeps_What_Hangs_Under_It()
        => Assert.Equal(4L, ExecutionTraceOutput.Apply(Nodes, true).Single(n => n.Key == 5).Parent);

    [Fact]
    public void Hiding_The_Output_Leaves_Out_The_Box_And_Everything_Under_It()
        => Assert.Equal([1, 2, 3, 6, 7], ExecutionTraceOutput.Apply(Nodes, false).Select(n => n.Key).Order());

    [Fact]
    public void Hiding_The_Output_Leaves_Out_The_Lines_Into_It()
    {
        var hidden = ExecutionTraceOutput.Apply(Nodes, false).ToDictionary(n => n.Key);

        Assert.Equal((0, 0, 0), (hidden[6].Links.Count, hidden[7].Fills.Count, hidden[7].IdleFills.Count));
    }

    [Fact]
    public void A_Tree_Without_Output_Is_Unchanged()
    {
        var nodes = Nodes.Where(n => n.Key is not (4 or 5)).ToList();

        Assert.Same(nodes, ExecutionTraceOutput.Apply(nodes, false));
    }

    private static TraceCompileSnapshotNode Node(long key,
                                                 long parent,
                                                 TraceCompileNodeType type,
                                                 string title,
                                                 string? field = null,
                                                 int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };
}
