using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation.CompilationTreeLayout;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.Compilation;

public class CompilationTreeLayoutTests
{
    [Fact]
    public void Children_Sit_Side_By_Side_Under_A_Parent_Centred_Over_Them()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0)]);

        var (parent, first, second) = (scene.Boxes[0], scene.Boxes[1], scene.Boxes[2]);

        Assert.Equal((first.Y, true, (first.X + second.X + second.Width) / 2),
                     (second.Y, second.X > first.X + first.Width, parent.X + parent.Width / 2));
    }

    [Fact]
    public void Only_A_Box_With_A_Value_Has_A_Value_Row()
    {
        var valued = new CompilationTreeBox { Node = 1, Name = "Node 1", Detail = "Value" };

        var scene = Build([Item(0, -1), new CompilationTreeLayoutItem(valued, 0, false)]);

        Assert.Equal((HeaderHeight, BoxHeight), (scene.Boxes[0].Height, scene.Boxes[1].Height));
    }

    [Fact]
    public void A_Box_With_Embedded_Rows_Is_Tall_Enough_For_Them_And_Wider_For_Long_Values()
    {
        var box = new CompilationTreeBox
        {
            Node = 1,
            Name = "CValRefOptTable",
            Detail = "Id",
            Rows =
            [
                new CompilationTreeRow { Name = "CQNameImp", Detail = "Id" },
                new CompilationTreeRow { Name = "CTableMetadata", Detail = "ClusteredTable" },
                new CompilationTreeRow { Name = "CIndex", Detail = "pk_ClusteredTable_With_A_Long_Name", Depth = 1 }
            ]
        };

        var scene = Build([new CompilationTreeLayoutItem(box, -1, false)]);

        Assert.Equal((HeaderHeight + 3 * CompilationTreeBox.RowHeight, true),
                     (scene.Boxes[0].Height, scene.Boxes[0].Width > BoxWidth));
    }

    [Fact]
    public void A_Child_Of_A_Nested_Row_Sits_To_The_Right_And_Connects_From_That_Row()
    {
        var parent = new CompilationTreeBox
        {
            Node = 0,
            Name = "CBndOutputs",
            Detail = string.Empty,
            Rows =
            [
                new CompilationTreeRow { Name = "CValRefPrefetch", Detail = "Id" },
                new CompilationTreeRow { Name = "CValRefCalculated", Detail = "Expr1002" }
            ]
        };

        var scene = Build([new CompilationTreeLayoutItem(parent, -1, false), new CompilationTreeLayoutItem(Box(1), 0, false, 1)]);

        var middle = parent.Y + HeaderHeight + 1.5 * CompilationTreeBox.RowHeight;

        Assert.Equal((true, true, false),
                     (scene.Lines.Any(l => l.X1 == parent.X + parent.Width && l.Y1 == middle),
                      scene.Boxes[1].X > parent.X + parent.Width,
                      scene.Lines.Any(l => l.Y1 == parent.Y + parent.Height)));
    }

    [Fact]
    public void Connections_Into_One_Box_From_Different_Rows_Never_Run_Along_Each_Other()
    {
        var expression = new CompilationTreeBox
        {
            Node = 3,
            Name = "CEsCompFull",
            Detail = string.Empty,
            Rows = [.. Enumerable.Range(0, 5).Select(i => new CompilationTreeRow { Name = $"{i}", Detail = "GetData" })]
        };

        var operand = new CompilationTreeBox
        {
            Node = 5,
            Name = "CValComp",
            Detail = "Operand 1",
            Rows = [new CompilationTreeRow { Name = "CValRefPrefetch", Detail = "TextField" }]
        };

        CompilationTreeLayoutItem[] items =
        [
            Item(0, -1), Item(1, 0), Item(2, 1),
            new(expression, -1, false),
            new(Box(4), 3, false, 0),
            new(operand, 3, false, 3),
            new(Box(6), 3, false, 4),
            new(Box(7), 3, false),
            new(Box(8), 3, false)
        ];

        CompilationTreeLink[] links = [new(5, 0, 2), new(3, 1, 2), new(2, -1, 1)];

        var scene = Build(items, links: links);

        var overlaps = scene.Lines.SelectMany((l, i) => scene.Lines.Skip(i + 1).Where(o => RunAlong(l, o)).Select(o => (l, o))).ToList();


        Assert.Empty(overlaps);
    }

    [Fact]
    public void Each_Child_And_Link_Has_A_Connection_From_Its_Box_To_The_Box_It_Reaches()
    {
        var parent = new CompilationTreeBox
        {
            Node = 0,
            Name = "CBndOutputs",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "CValRefPrefetch", Detail = "Id" }]
        };

        CompilationTreeLayoutItem[] items = [new(parent, -1, false), new(Box(1), 0, false, 0), Item(2, -1), Item(3, 2)];

        CompilationTreeLink[] links = [new(0, 0, 3)];

        var scene = Build(items, links: links);

        var below = scene.Connections.Single(c => c.Source == 2);

        var (owner, leaf) = (scene.Boxes[2], scene.Boxes[3]);

        Assert.Equal(("0:0>1; 0:0>3; 2:-1>3", owner.Y + owner.Height, leaf.Y),
                     (string.Join("; ", scene.Connections.Select(c => $"{c.Source}:{c.Row}>{c.Target}").Order()),
                      below.Lines[0].Y1,
                      below.Lines[^1].Y2));
    }

    [Fact]
    public void A_Link_Goes_Around_The_Boxes_In_Its_Way()
    {
        CompilationTreeLayoutItem[] items = [Item(0, -1), Item(1, -1), Item(2, -1), Item(3, 1)];

        CompilationTreeLink[] links = [new(0, -1, 2), new(3, -1, 0)];

        var scene = Build(items, links: links);

        var routed = scene.Connections.Where(c => c.Source != 1).SelectMany(c => c.Lines).ToList();

        var through = routed.Where(l => scene.Boxes.Any(b => IsThrough(l, b))).ToList();

        var overlaps = scene.Lines.SelectMany((l, i) => scene.Lines.Skip(i + 1).Where(o => RunAlong(l, o))).ToList();

        Assert.Equal((2, 0, 0), (scene.Connections.Count(c => c.Source != 1), through.Count, overlaps.Count));
    }

    [Fact]
    public void Crowded_Gaps_Grow_So_Links_Keep_Clear_Of_Boxes_And_Each_Other()
    {
        CompilationTreeLayoutItem[] GetItems() => [.. Enumerable.Range(0, 60).Select(i => Item(i, i % 6 == 0 ? -1 : i - 1 - i % 3))];

        var (plain, items) = (GetItems(), GetItems());

        CompilationTreeLink[] links = [.. Enumerable.Range(0, 20).Select(i => new CompilationTreeLink(i * 37 % 60, -1, (i * 53 + 11) % 60))];

        Build(plain);

        var scene = Build(items, links: links);

        var isSpaced = plain.Zip(items).Any(p => p.First.Box.X != p.Second.Box.X || p.First.Box.Y != p.Second.Box.Y);

        var through = scene.Connections.SelectMany(c => c.Lines).Count(l => scene.Boxes.Any(b => IsThrough(l, b)));

        var overlaps = scene.Lines.SelectMany((l, i) => scene.Lines.Skip(i + 1).Where(o => RunAlong(l, o))).Count();

        Assert.Equal((true, 0, 0), (isSpaced, through, overlaps));
    }

    [Fact]
    public void A_Link_Goes_Round_A_Branch_Rather_Than_Cross_Its_Line()
    {
        CompilationTreeLayoutItem[] items = [Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 0), Item(4, 1), Item(5, 2), Item(6, 5)];

        CompilationTreeLink[] links = [new(4, -1, 3)];

        var scene = Build(items, links: links);

        var link = scene.Connections.Single(c => c.Source == 4).Lines;

        var tree = scene.Connections.Where(c => c.Source != 4).SelectMany(c => c.Lines).ToList();

        Assert.Equal(0, link.Sum(l => tree.Count(t => IsCrossing(l, t))));
    }

    [Fact]
    public void Children_With_Children_Sit_Side_By_Side()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 1), Item(4, 2)]);

        var (first, second) = (scene.Boxes[1], scene.Boxes[2]);

        Assert.Equal((first.Y, true), (second.Y, second.X >= first.X + BoxWidth + ColumnGap));
    }

    [Fact]
    public void Children_Keep_Their_Order_Left_To_Right_On_One_Row()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 0), Item(4, 1)]);

        var (first, second, third) = (scene.Boxes[1], scene.Boxes[2], scene.Boxes[3]);

        Assert.Equal((true, true, first.Y, first.Y), (first.X < second.X, second.X < third.X, second.Y, third.Y));
    }

    [Fact]
    public void A_Parent_With_One_Child_Sits_Directly_Above_It()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0), Item(3, 1), Item(4, 2)]);

        Assert.Equal((scene.Boxes[3].X, scene.Boxes[4].X), (scene.Boxes[1].X, scene.Boxes[2].X));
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
    public void A_Newly_Linked_Child_Has_A_New_Connector_Down_To_It()
    {
        var scene = Build([Item(0, -1), new CompilationTreeLayoutItem(Box(1), 0, true), Item(2, 0)]);

        var child = scene.Boxes[1];

        Assert.Equal([(child.X + child.Width / 2, child.Y)], scene.Lines.Where(l => l.IsNew).Select(l => (l.X2, l.Y2)));
    }

    [Fact]
    public void Nothing_To_Draw_Gives_An_Empty_Scene()
        => Assert.Same(CompilationTreeScene.Empty, Build([]));

    private static bool IsCrossing(CompilationTreeLine first, CompilationTreeLine second)
    {
        var isHorizontal = Math.Abs(first.Y1 - first.Y2) < 0.5;

        if (isHorizontal == Math.Abs(second.Y1 - second.Y2) < 0.5)
        {
            return false;
        }

        var (across, along) = isHorizontal ? (first, second) : (second, first);

        return along.X1 > Math.Min(across.X1, across.X2) + 0.5
               && along.X1 < Math.Max(across.X1, across.X2) - 0.5
               && across.Y1 > Math.Min(along.Y1, along.Y2) + 0.5
               && across.Y1 < Math.Max(along.Y1, along.Y2) - 0.5;
    }

    private static bool IsThrough(CompilationTreeLine line, CompilationTreeBox box)
    {
        var (right, bottom) = (box.X + box.Width, box.Y + box.Height);

        return Math.Abs(line.Y1 - line.Y2) < 0.5
            ? line.Y1 > box.Y && line.Y1 < bottom && Shares(line.X1, line.X2, box.X, right)
            : line.X1 > box.X && line.X1 < right && Shares(line.Y1, line.Y2, box.Y, bottom);
    }

    private static bool RunAlong(CompilationTreeLine first, CompilationTreeLine second)
    {
        var isHorizontal = Math.Abs(first.Y1 - first.Y2) < 0.5;

        if (isHorizontal != Math.Abs(second.Y1 - second.Y2) < 0.5)
        {
            return false;
        }

        return isHorizontal
            ? Math.Abs(first.Y1 - second.Y1) < 1 && Shares(first.X1, first.X2, second.X1, second.X2)
            : Math.Abs(first.X1 - second.X1) < 1 && Shares(first.Y1, first.Y2, second.Y1, second.Y2);
    }

    private static bool Shares(double a1, double a2, double b1, double b2)
        => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)) > 1;

    private static CompilationTreeLayoutItem Item(int node, int parent) => new(Box(node), parent, false);

    private static CompilationTreeBox Box(int node) => new() { Node = node, Name = $"Node {node}", Detail = string.Empty };

    private static CompilationTreeLayoutItem StageItem(int node, int parent)
        => new(new CompilationTreeBox { Node = node, Name = $"Stage {node}", Detail = string.Empty, IsStage = true }, parent, false);
}
