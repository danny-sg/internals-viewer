using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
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

    [Fact]
    public void A_Tab_Keeps_Its_Roots_Hanging_From_Nothing_With_Everything_Under_Them_Expanded()
    {
        var nodes = Nodes.Select(n => n.Key == 9 ? n with { IsCollapsed = true } : n).ToList();

        var tab = SnapshotTreeStart.Apply(nodes, new SnapshotTreeTab([7, 8], false, "Prefetch Buffer")).ToDictionary(n => n.Key);

        Assert.Equal(("7,8,9,10", -1L, -1L, false),
                     (string.Join(",", tab.Keys.Order()), tab[7].Parent, tab[8].Parent, tab[9].IsCollapsed));
    }

    [Fact]
    public void A_Container_Tab_Leaves_The_Containers_Inside_It_In_The_Tree_It_Came_From()
    {
        List<TraceCompileSnapshotNode> nodes =
        [
            Node(1, -1, Linked, "Iterator") with { Container = 1 },
            Node(2, 1, Linked, "Rowset") with { Container = 1 },
            Node(3, 2, Row, "Row", "Row"),
            Node(4, 2, Linked, "Child Iterator") with { Container = 4 },
            Node(5, 4, Linked, "Child Rowset") with { Container = 4 }
        ];

        Assert.Equal([1, 2, 3], SnapshotTreeStart.Apply(nodes, new SnapshotTreeTab([1], true, "Hash Match")).Select(n => n.Key).Order());
    }

    [Fact]
    public void A_Tab_Whose_Roots_Are_Not_In_The_Tree_Is_Empty()
        => Assert.Empty(SnapshotTreeStart.Apply(Nodes, new SnapshotTreeTab([99], false, "Row")));

    [Fact]
    public void An_Object_Opened_In_A_Tab_Is_Drawn_As_A_Box()
    {
        var root = SnapshotTreeStart.Apply(Nodes, new SnapshotTreeTab([9], false, "Slots")).Single();

        Assert.Equal((false, -1L, (string?)null), (root.IsEmbedded, root.Parent, root.Field));
    }

    [Fact]
    public void Closing_An_Object_Keeps_Its_Row_And_Moves_What_Is_In_It_To_The_Tab()
    {
        List<TraceCompileSnapshotNode> nodes =
        [
            Node(1, -1, Linked, "HeapDataSetSession") with { Links = [3, 4] },
            Node(2, 1, Row, "HeapRowObject", "Primary") with { Properties = [new("Record", "(1:18976:43)")], Links = [4] },
            Node(3, 2, Row, "PageHandle", "Page Handle"),
            Node(4, 2, Linked, "LockOwner", "Page Lock Owner")
        ];

        var closed = SnapshotTreeStart.Close(nodes, [2]).ToDictionary(n => n.Key);

        Assert.Equal(("1,2", "", 0, 0),
                     (string.Join(",", closed.Keys.Order()),
                      string.Join(",", closed[1].Links),
                      closed[2].Properties.Count,
                      closed[2].Links.Count));
    }

    private static TraceCompileSnapshotNode Node(long key,
                                                 long parent,
                                                 TraceCompileNodeType type,
                                                 string title,
                                                 string? field = null,
                                                 int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };
}
