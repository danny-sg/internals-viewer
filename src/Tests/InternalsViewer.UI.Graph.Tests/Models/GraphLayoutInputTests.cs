using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Tests.Models;

public class GraphLayoutInputTests
{
    [Fact]
    public void A_Copy_Reads_Back_As_The_Same_Input()
    {
        var input = CreateInput();

        var json = input.ToJson();

        Assert.Equal(json, GraphLayoutInput.FromJson(json).ToJson());
    }

    [Fact]
    public void A_Copy_Keeps_Each_Box_With_Its_Size_Rows_And_Place_In_The_Tree()
    {
        var copy = GraphLayoutInput.FromJson(CreateInput().ToJson());

        var (root, child) = (copy.Items[0].Node, copy.Items[1].Node);

        Assert.Equal(("Root", 190.0, 82.0, 2, true, "Child", 2L, 5L, "Left", true, true, true),
                     (root.Name,
                      root.Width,
                      root.Height,
                      root.Rows.Count,
                      root.Rows[1].IsRight,
                      child.Name,
                      child.Container,
                      child.Panel,
                      child.Align,
                      child.HasContainerHeader,
                      child.IsContainerCollapsed,
                      child.IsPinned));

        Assert.Equal((1L, 0, true, true, GraphBoxPosition.Corner), (copy.Items[1].Parent,
                                                                    copy.Items[1].Row,
                                                                    copy.Items[1].IsOwned,
                                                                    copy.Items[1].IsRight,
                                                                    copy.Items[1].BoxPosition));
    }

    [Fact]
    public void A_Copy_Keeps_Links_Into_The_First_Row_Apart_From_Links_Into_The_Node()
    {
        var copy = GraphLayoutInput.FromJson(CreateInput().ToJson());

        Assert.Equal([0, -1], copy.Links.Select(l => l.TargetRow));
    }

    [Fact]
    public void A_Copy_Keeps_The_Direction_Of_The_Data_Between_Boxes()
    {
        var copy = GraphLayoutInput.FromJson(CreateInput().ToJson());

        Assert.Equal((true, true, false, GraphArrow.Target, GraphArrow.Source),
                     (copy.Flow.HasData,
                      copy.Flow.IsData(1, 2),
                      copy.Flow.IsData(2, 1),
                      copy.Flow.GetArrow(1, 2),
                      copy.Flow.GetArrow(1, 2, 10, 20)));
    }

    private static GraphLayoutInput CreateInput()
    {
        var root = new GraphNode { Id = 1, Name = "Root", Width = 190, Height = 82, Rows = [new(), new(IsRight: true)] };

        var child = new GraphNode
        {
            Id = 2,
            Name = "Child",
            Width = 120,
            Height = 42,
            TitleTop = 4,
            Container = 2,
            Panel = 5,
            Align = "Left",
            HasContainerHeader = true,
            IsContainerCollapsed = true,
            IsPinned = true,
            Rows = [new(IsOutput: true, IsCopy: true)]
        };

        return new GraphLayoutInput([new(root, -1), new(child, 1, 0, IsOwned: true, IsRight: true, GraphBoxPosition.Corner)],
                                    [
                                        new(1, 0, 2, IsDotted: true, Label: "Rows", TargetRow: 0, From: 10, To: 20),
                                        new(1, 1, 2)
                                    ],
                                    GraphDirection.LeftRight,
                                    new GraphFlow(true,
                                                  [new(1, 2, true, GraphArrow.Target)],
                                                  [new(10, 20, false, GraphArrow.Source)]));
    }
}
