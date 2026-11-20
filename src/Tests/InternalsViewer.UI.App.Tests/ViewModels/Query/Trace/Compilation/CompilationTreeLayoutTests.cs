using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation.CompilationTreeLayout;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeLayoutTests
{
    [Fact]
    public void Leaf_Children_Stack_In_A_Column_Under_Their_Parent()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0)]);

        var (first, second) = (scene.Boxes[1], scene.Boxes[2]);

        Assert.Equal((Margin + Indent, first.X, first.Y + BoxHeight + RowGap),
                     (first.X, second.X, second.Y));
    }

    [Fact]
    public void Children_With_Children_Sit_Side_By_Side()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 1), Item(4, 2)]);

        var (first, second) = (scene.Boxes[1], scene.Boxes[2]);

        Assert.Equal((first.Y, true), (second.Y, second.X >= first.X + BoxWidth + ColumnGap));
    }

    [Fact]
    public void A_Parent_Sits_Above_Its_First_Child()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 1), Item(4, 2)]);

        Assert.Equal(scene.Boxes[1].X, scene.Boxes[0].X);
    }

    [Fact]
    public void Stages_Without_Children_Stay_In_The_Row()
    {
        var scene = Build([Item(0, -1), StageItem(1, 0), StageItem(2, 0)]);

        Assert.Equal((scene.Boxes[1].Y, scene.Boxes[1].X + BoxWidth + ColumnGap), (scene.Boxes[2].Y, scene.Boxes[2].X));
    }

    [Fact]
    public void The_Scene_Carries_The_Stage_In_Focus()
        => Assert.Equal(1, Build([Item(0, -1), StageItem(1, 0)], 1).Focus);

    [Fact]
    public void Separate_Roots_Are_Placed_Side_By_Side()
    {
        var scene = Build([Item(0, -1), Item(1, -1)]);

        Assert.Equal((Margin, Margin + BoxWidth + ColumnGap), (scene.Boxes[0].X, scene.Boxes[1].X));
    }

    [Fact]
    public void A_Newly_Linked_Child_Has_New_Connectors()
    {
        var scene = Build([Item(0, -1), new CompilationTreeLayoutItem(Box(1), 0, true), Item(2, 0)]);

        Assert.Equal(2, scene.Lines.Count(l => l.IsNew));
    }

    [Fact]
    public void Nothing_To_Draw_Gives_An_Empty_Scene()
        => Assert.Same(CompilationTreeScene.Empty, Build([]));

    private static CompilationTreeLayoutItem Item(int node, int parent) => new(Box(node), parent, false);

    private static CompilationTreeBox Box(int node) => new() { Node = node, Name = $"Node {node}", Detail = string.Empty };

    private static CompilationTreeLayoutItem StageItem(int node, int parent)
        => new(new CompilationTreeBox { Node = node, Name = $"Stage {node}", Detail = string.Empty, IsStage = true }, parent, false);
}
