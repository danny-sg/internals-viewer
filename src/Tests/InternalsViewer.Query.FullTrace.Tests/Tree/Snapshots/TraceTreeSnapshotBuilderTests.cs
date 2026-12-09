using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Tests.Tree.Snapshots;

[Trait("Category", "Unit")]
public class TraceTreeSnapshotBuilderTests
{
    [Fact]
    public void A_Fill_Into_A_Container_From_An_Object_The_Container_Already_Reaches_Is_Dropped()
    {
        List<TraceTreeSnapshotNode> nodes =
        [
            Node(1, -1) with { Container = 1 },
            Node(2, 1) with { Container = 1, Links = [4] },
            Node(3, 2) with { Container = 1 },
            Node(4, -1) with { Fills = [3] },
            Node(5, -1) with { Fills = [3] }
        ];

        TraceTreeSnapshotBuilder.DropContainedFills(nodes);

        Assert.Equal((0, 1), (nodes[3].Fills.Count, nodes[4].Fills.Count));
    }

    [Fact]
    public void A_Fill_Between_Two_Objects_In_One_Container_Is_Kept()
    {
        List<TraceTreeSnapshotNode> nodes =
        [
            Node(1, -1) with { Container = 1, Fills = [2] },
            Node(2, 1) with { Container = 1 }
        ];

        TraceTreeSnapshotBuilder.DropContainedFills(nodes);

        Assert.Single(nodes[0].Fills);
    }

    private static TraceTreeSnapshotNode Node(long key, long parent)
        => new(key, parent, TraceTreeNodeType.LinkedObject, $"Node {key}", 0, default);
}
