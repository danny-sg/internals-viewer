using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;

public class SnapshotTreeStartTests
{
    private const TraceCompileNodeType Linked = TraceCompileNodeType.LinkedObject;

    private const TraceCompileNodeType Row = TraceCompileNodeType.EmbeddedObject;

    private static List<TraceCompileSnapshotNode> Nodes =>
    [
        Node(1, -1, Linked, "Statement"),
        Node(2, 1, Linked, "Output Executor", "Output Executor"),
        Node(3, 2, Linked, "Program", "Program"),
        Node(4, 3, Row, "GetData", "Instructions", 0),
        Node(6, 1, Linked, "Operator", "Query Scan") with { IsOwned = true, Container = 1 },
        Node(7, 6, Linked, "Prefetch Buffer", "Prefetch Buffer") with { Links = [4, 9], Fills = [3, 10], Container = 1 },
        Node(8, 6, Linked, "Range Enumerator", "Range Enumerator") with { Container = 6 },
        Node(9, 7, Row, "Column 1", "Slots", 0),
        Node(10, 7, Row, "Column 2", "Slots", 1)
    ];

    [Fact]
    public void Start_Keeps_The_Node_And_Everything_Under_It()
        => Assert.Equal([6, 7, 8, 9, 10], SnapshotTreeStart.Apply(Nodes, 6).Select(n => n.Key).Order());

    [Fact]
    public void The_Start_Node_Hangs_From_Nothing()
    {
        var start = SnapshotTreeStart.Apply(Nodes, 6).Single(n => n.Key == 6);

        Assert.Equal((-1L, (string?)null, false), (start.Parent, start.Field, start.IsOwned));
    }

    [Fact]
    public void Lines_And_Containers_Outside_The_Start_Are_Left_Out()
    {
        var started = SnapshotTreeStart.Apply(Nodes, 6).ToDictionary(n => n.Key);

        Assert.Equal(("9", "10", (long?)null, (long?)6),
                     (string.Join(",", started[7].Links), string.Join(",", started[7].Fills), started[7].Container, started[8].Container));
    }

    [Fact]
    public void Start_On_A_Node_Not_In_The_Tree_Changes_Nothing()
        => Assert.Equal(Nodes.Count, SnapshotTreeStart.Apply(Nodes, 99).Count);

    private static TraceCompileSnapshotNode Node(long key,
                                                 long parent,
                                                 TraceCompileNodeType type,
                                                 string title,
                                                 string? field = null,
                                                 int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };
}
