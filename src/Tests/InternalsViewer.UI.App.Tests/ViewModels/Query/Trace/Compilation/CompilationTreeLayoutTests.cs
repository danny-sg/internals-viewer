using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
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
    public void Placing_New_Values_Keeps_The_Laid_Out_Positions_And_Skips_A_Box_Whose_Rows_Changed()
    {
        static CompilationTreeBox Valued(int node, params string[] values) => new()
        {
            Node = node,
            Name = $"Node {node}",
            Detail = string.Empty,
            Rows = [.. values.Select(v => new CompilationTreeRow { Name = "Value", Detail = v })]
        };

        var laidOut = Build([Item(0, -1), new CompilationTreeLayoutItem(Valued(1, "1"), 0, false), Item(2, 0)]);

        var placed = Place(laidOut, [Box(0), Valued(1, "2"), Valued(2, "Extra")]);

        var (before, after) = (laidOut.Boxes[1], placed.Boxes[1]);

        Assert.Equal(("2", before.X, before.Y, before.Width, laidOut.Boxes[2], laidOut.Lines),
                     (after.Rows[0].Detail, after.X, after.Y, after.Width, placed.Boxes[2], placed.Lines));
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

        CompilationTreeLink[] links =
            [.. Enumerable.Range(0, 20).Select(i => new CompilationTreeLink(i * 37 % 60, -1, (i * 53 + 11) % 60))];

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
    public void Children_Of_One_Row_Share_One_Line_Out_Of_It()
    {
        var parent = new CompilationTreeBox
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "0", Detail = "GetData" }]
        };

        var scene = Build([new(parent, -1, false), new(Box(1), 0, false, 0), new(Box(2), 0, false, 0)]);

        var right = parent.X + parent.Width;

        Assert.Equal(1, scene.Lines.Count(l => l.X1 == right || l.X2 == right));
    }

    [Fact]
    public void Left_Right_Puts_Children_In_A_Column_To_The_Right_Level_With_Their_Row()
    {
        var parent = new CompilationTreeBox
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "0", Detail = "GetData" }, new CompilationTreeRow { Name = "1", Detail = "End" }]
        };

        var scene = Build([new(parent, -1, false), Item(1, 0), new(Box(2), 0, false, 1)], direction: TraceCompileDirection.LeftRight);

        var (first, second) = (scene.Boxes[1], scene.Boxes[2]);

        var rowMiddle = parent.Y + HeaderHeight + 1.5 * CompilationTreeBox.RowHeight;

        Assert.Equal((true, first.X, parent.Y, true),
                     (first.X > parent.X + parent.Width, second.X, first.Y, second.Y + HeaderHeight / 2 >= rowMiddle));
    }

    [Fact]
    public void Separate_Roots_Are_Stacked_In_Left_Right()
    {
        var scene = Build([Item(0, -1), Item(1, -1)], direction: TraceCompileDirection.LeftRight);

        Assert.Equal((Margin, true), (scene.Boxes[1].X, scene.Boxes[1].Y > scene.Boxes[0].Y + scene.Boxes[0].Height));
    }

    [Fact]
    public void A_Link_To_The_Box_Below_Leaves_From_The_Bottom_And_Enters_At_The_Top()
    {
        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 0)], links: [new(1, -1, 2)], direction: TraceCompileDirection.LeftRight);

        var (upper, lower) = (scene.Boxes[1], scene.Boxes[2]);

        var link = scene.Connections.Single(c => c.Source == 1).Lines;

        Assert.Equal([(upper.Y + upper.Height, lower.Y)], link.Select(l => (l.Y1, l.Y2)));
    }

    [Fact]
    public void A_Link_To_A_Row_Ends_Beside_That_Row()
    {
        var target = new CompilationTreeBox
        {
            Node = 1,
            Name = "Prefetch Buffer",
            Detail = string.Empty,
            Rows = [.. Enumerable.Range(0, 3).Select(i => new CompilationTreeRow { Name = $"Column {i}", Detail = $"{i}" })]
        };

        var scene = Build([Item(0, -1), new(target, -1, false)], links: [new(0, -1, 1, TargetRow: 2)]);

        var end = scene.Connections.Single(c => c.Source == 0 && c.Target == 1).Lines[^1];

        var box = scene.Boxes.Single(b => b.Node == 1);

        Assert.Equal(box.Y + CompilationTreeBox.HeaderHeight + 2.5 * CompilationTreeBox.RowHeight, end.Y2);
    }

    [Fact]
    public void Links_From_One_Row_To_Different_Boxes_Leave_By_Separate_Lines()
    {
        var source = new CompilationTreeBox
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "0", Detail = "GetData" }]
        };

        CompilationTreeLink[] links = [new(0, 0, 1), new(0, 0, 2)];

        var scene = Build([new(source, -1, false), Item(1, -1), Item(2, -1)], links: links);

        var paths = scene.Connections.Where(c => c.Source == 0).Select(c => c.Lines).ToList();

        var shared = paths[0].Sum(l => paths[1].Count(o => RunAlong(l, o)));

        Assert.Equal((2, 0), (scene.Lines.Count(l => IsOnEdge(l.X1, l.Y1, source)), shared));
    }

    [Fact]
    public void Links_Into_One_Box_Join_Before_They_Reach_It()
    {
        CompilationTreeLink[] links = [new(1, -1, 0), new(2, -1, 0)];

        var scene = Build([Item(0, -1), Item(1, -1), Item(2, -1)], links: links);

        var target = scene.Boxes[0];

        Assert.Equal(1, scene.Lines.Count(l => IsOnEdge(l.X2, l.Y2, target) || IsOnEdge(l.X1, l.Y1, target)));
    }

    [Fact]
    public void Each_Link_Keeps_Its_Whole_Path_From_Its_Box_To_The_Box_It_Reaches()
    {
        var source = new CompilationTreeBox
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "0", Detail = "GetData" }]
        };

        CompilationTreeLink[] links = [new(0, 0, 1), new(0, 0, 2)];

        var scene = Build([new(source, -1, false), Item(1, -1), Item(2, -1)], links: links);

        var ends = scene.Connections.Select(c => (IsOnEdge(c.Lines[0].X1, c.Lines[0].Y1, source),
                                                  IsOnEdge(c.Lines[^1].X2, c.Lines[^1].Y2, scene.Boxes[(int)c.Target])));

        Assert.Equal([(true, true), (true, true)], ends);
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

    private static bool IsOnEdge(double x, double y, CompilationTreeBox box)
    {
        var (right, bottom) = (box.X + box.Width, box.Y + box.Height);

        var isAcross = y >= box.Y - 0.5 && y <= bottom + 0.5;

        var isAlong = x >= box.X - 0.5 && x <= right + 0.5;

        return (isAcross && (Math.Abs(x - box.X) < 0.5 || Math.Abs(x - right) < 0.5))
               || (isAlong && (Math.Abs(y - box.Y) < 0.5 || Math.Abs(y - bottom) < 0.5));
    }

    private static bool Shares(double a1, double a2, double b1, double b2)
        => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)) > 1;

    [Fact]
    public void A_Wrapper_Sits_Just_Above_The_Object_It_Wraps_Centred_On_It()
    {
        var scene = Build([Item(0, -1), new(Box(1), 0, false, IsWrapped: true)], direction: TraceCompileDirection.LeftRight);

        var (wrapper, wrapped) = (scene.Boxes[0], scene.Boxes[1]);

        Assert.Equal((wrapper.Y + wrapper.Height + 6, wrapper.X + wrapper.Width / 2),
                     (wrapped.Y, wrapped.X + wrapped.Width / 2));
    }

    [Fact]
    public void An_Owned_Object_Sits_Below_Its_Owner_And_A_Reference_Beside_It()
    {
        var owner = Box(0);

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, IsOwned: true), Item(2, 0)],
                          direction: TraceCompileDirection.LeftRight);

        var (parent, owned, reference) = (scene.Boxes[0], scene.Boxes[1], scene.Boxes[2]);

        Assert.Equal((true, true, true, true),
                     (owned.Y > parent.Y + parent.Height,
                      owned.X > parent.X && owned.X < parent.X + parent.Width,
                      reference.X > parent.X + parent.Width,
                      reference.Y < owned.Y));
    }

    [Fact]
    public void A_Wrapper_Takes_The_Width_Of_The_Wider_Of_It_And_What_It_Wraps()
    {
        var wrapper = new CompilationTreeBox { Node = 0, Name = "CQScanLightProfileNew Wrapping A Long Name", Detail = string.Empty };

        var scene = Build([new(wrapper, -1, false), new(Box(1), 0, false, IsWrapped: true)], direction: TraceCompileDirection.LeftRight);

        Assert.Equal((true, scene.Boxes[0].Width), (scene.Boxes[0].Width > BoxWidth, scene.Boxes[1].Width));
    }

    [Fact]
    public void An_Owned_Object_Is_Reached_From_The_Row_That_Names_It()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanTableScanNew",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Rowset" }, new CompilationTreeRow { Name = "Prefetch Buffer" }]
        };

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, 1, IsOwned: true)], direction: TraceCompileDirection.LeftRight);

        var (path, owned) = (scene.Connections.Single().Lines, scene.Boxes[1]);

        Assert.Equal((owner.X, owner.Y + HeaderHeight + 1.5 * CompilationTreeBox.RowHeight, owned.X + owned.Width / 2, owned.Y),
                     (path[0].X1, path[0].Y1, path[^1].X2, path[^1].Y2));
    }

    [Fact]
    public void An_Owned_Input_Leaves_The_Right_End_Of_Its_Row_And_Hangs_On_The_Right()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Build Output Values" }, new CompilationTreeRow { Name = "Build Input Values" }]
        };

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, 1, IsOwned: true, IsRight: true)],
                          direction: TraceCompileDirection.LeftRight);

        var (path, owned) = (scene.Connections.Single().Lines, scene.Boxes[1]);

        Assert.Equal((owner.X + owner.Width, owned.X + owned.Width / 2, owned.Y, true),
                     (path[0].X1, path[^1].X2, path[^1].Y2, owned.X + owned.Width / 2 > owner.X + owner.Width / 2));
    }

    [Fact]
    public void A_Child_Starts_Beside_Its_Parent_And_What_The_Parent_Owns_Goes_Below_The_Child()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Inputs" }, new CompilationTreeRow { Name = "Build Partition Group" }]
        };

        var wide = new CompilationTreeBox
        {
            Node = 2,
            Name = "CHashWorkfilePartitionGroup With A Long Name To Be Wide",
            Detail = string.Empty
        };

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, 0), new(wide, 0, false, 1, IsOwned: true)],
                          direction: TraceCompileDirection.LeftRight);

        var (child, owned) = (scene.Boxes[1], scene.Boxes[2]);

        Assert.Equal((true, true, true),
                     (child.X >= owner.X + owner.Width + 10, child.X < owned.X + owned.Width, owned.Y > child.Y + child.Height));
    }

    [Fact]
    public void A_Panel_Covers_Its_Boxes_With_Six_Pixels_Around_And_Leaves_The_Rest_Out()
    {
        var program = new CompilationTreeBox { Node = 1, Name = "CEsComp", Detail = string.Empty, Panel = 1 };

        var operand = new CompilationTreeBox { Node = 2, Name = "CValHashSwitch", Detail = string.Empty, Panel = 1 };

        var scene = Build([Item(0, -1), new(program, 0, false), new(operand, 1, false), Item(3, 2)],
                          direction: TraceCompileDirection.LeftRight);

        var panel = scene.Panels.Single();

        var outside = scene.Boxes[3];

        Assert.Equal((program.X - 6, program.Y - 6, operand.X + operand.Width + 6, true),
                     (panel.X, panel.Y, panel.X + panel.Width, outside.X > panel.X + panel.Width));
    }

    [Fact]
    public void A_Panel_Its_Owner_Owns_Rises_Into_The_Space_Below_The_Owner_Left_Of_A_Tall_Child()
    {
        var output = new CompilationTreeBox { Node = 6, Name = "Output Executor", Detail = string.Empty, Panel = 6 };

        var scene = Build([Item(0, -1),
                           Item(1, 0),
                           new(Box(2), 1, false, IsOwned: true),
                           new(Box(3), 1, false, IsOwned: true),
                           new(Box(4), 1, false, IsOwned: true),
                           new(Box(5), 1, false, IsOwned: true),
                           new(output, 0, false, IsOwned: true)],
                          direction: TraceCompileDirection.LeftRight);

        var panel = scene.Panels.Single();

        var child = scene.Boxes.Where(b => b.Node is >= 1 and <= 5).ToList();

        var isClear = child.TrueForAll(b => b.X > panel.X + panel.Width || b.Y > panel.Y + panel.Height || b.Y + b.Height < panel.Y);

        Assert.Equal((true, true, true),
                     (panel.Y > scene.Boxes[0].Y + scene.Boxes[0].Height, panel.Y + panel.Height < child.Max(b => b.Y + b.Height), isClear));
    }

    [Fact]
    public void A_Link_From_Outside_A_Panel_Keeps_Clear_Of_It()
    {
        var program = new CompilationTreeBox { Node = 1, Name = "CEsComp", Detail = string.Empty, Panel = 1 };

        var operand = new CompilationTreeBox { Node = 2, Name = "CValConstXVar", Detail = string.Empty, Panel = 1 };

        var scene = Build([Item(0, -1), new(program, 0, false), new(operand, 1, false), Item(3, 2), Item(4, 0)],
                          links: [new(3, -1, 4)],
                          direction: TraceCompileDirection.LeftRight);

        var panel = scene.Panels.Single();

        var (left, top, right, bottom) = (panel.X - 5, panel.Y - 5, panel.X + panel.Width + 5, panel.Y + panel.Height + 5);

        var lines = scene.Connections.Single(c => c.Source == 3 && c.Target == 4).Lines;

        Assert.DoesNotContain(lines, l => Math.Max(l.X1, l.X2) > left
                                          && Math.Min(l.X1, l.X2) < right
                                          && Math.Max(l.Y1, l.Y2) > top
                                          && Math.Min(l.Y1, l.Y2) < bottom);
    }

    [Fact]
    public void Boxes_Aligned_By_One_Name_Start_In_One_Column()
    {
        var shallow = new CompilationTreeBox { Node = 3, Name = "RowsetNewSS", Detail = string.Empty, Align = "Storage Engine" };

        var deep = new CompilationTreeBox { Node = 4, Name = "RowsetNewSS", Detail = string.Empty, Align = "Storage Engine" };

        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 1), new(shallow, 0, false), new(deep, 2, false)],
                          direction: TraceCompileDirection.LeftRight);

        static bool IsOverlapping(CompilationTreeBox b, CompilationTreeBox o)
            => b.X < o.X + o.Width && o.X < b.X + b.Width && b.Y < o.Y + o.Height && o.Y < b.Y + b.Height;

        var overlaps = scene.Boxes.SelectMany((b, i) => scene.Boxes.Skip(i + 1).Where(o => IsOverlapping(b, o))).Count();

        Assert.Equal((deep.X, true, 0), (shallow.X, shallow.X > scene.Boxes[2].X, overlaps));
    }

    [Fact]
    public void An_Aligned_Column_Starts_Right_Of_Every_Other_Box()
    {
        var rowset = new CompilationTreeBox { Node = 4, Name = "RowsetNewSS", Detail = string.Empty, Align = "Storage Engine" };

        var scene = Build([Item(0, -1), Item(1, 0), Item(2, 1), Item(3, 2), new(rowset, 1, false)],
                          direction: TraceCompileDirection.LeftRight);

        var others = scene.Boxes.Where(b => b != rowset).ToList();

        Assert.True(others.All(b => rowset.X >= b.X + b.Width + CompilationTreeLayout.ColumnGap));
    }

    [Fact]
    public void A_Panel_Rooted_At_A_Hat_Is_Drawn()
    {
        const long Hat = -8156294248785996896;

        var executor = new CompilationTreeBox { Node = 1, Name = "CEsExec", Detail = string.Empty, Panel = Hat };

        var program = new CompilationTreeBox { Node = 2, Name = "CEsComp", Detail = string.Empty, Panel = Hat };

        var scene = Build([Item(0, -1), new(executor, 0, false), new(program, 1, false, IsWrapped: true)],
                          direction: TraceCompileDirection.LeftRight);

        var panel = scene.Panels.Single();

        Assert.Equal((executor.Y - 6, program.Y + program.Height + 6), (panel.Y, panel.Y + panel.Height));
    }

    [Fact]
    public void Owned_Objects_Named_By_One_Row_Share_One_Lane_Beside_The_Owner()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Build Input Values" }]
        };

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, 0, IsOwned: true), new(Box(2), 0, false, 0, IsOwned: true)],
                          direction: TraceCompileDirection.LeftRight);

        var lanes = scene.Connections.Select(c => c.Lines[1].X1).Distinct().ToList();

        Assert.Equal((1, true), (lanes.Count, lanes[0] < owner.X));
    }

    [Fact]
    public void A_Table_With_A_Third_Heading_Makes_Room_For_Its_Column()
    {
        CompilationTreeBox Program(params string[] headings) => new()
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "I", Headings = headings },
                    new CompilationTreeRow { Index = "0", Name = "G", Detail = "1", Depth = 1, Cells = [new("Push 1")] }]
        };

        var (two, three) = (Program("Handler", "Operand"), Program("Handler", "Operand", "Stack"));

        Build([new(two, -1, false)]);

        Build([new(three, -1, false)]);

        Assert.Equal(CompilationTreeBox.CellWidth, three.Width - two.Width, 6);
    }

    [Fact]
    public void An_Operator_Box_Keeps_Its_Operator_Header_Above_Its_Rows()
    {
        var root = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Table Scan",
            Container = 0,
            Rows = [new CompilationTreeRow { Name = "Plan Object", Detail = "CXteTableScan" }]
        };

        Build([new(root, -1, false)]);

        Assert.Equal(CompilationTreeBox.OperatorHeight + HeaderHeight + CompilationTreeBox.RowHeight, root.Height);
    }

    [Fact]
    public void A_Collapsed_Container_Root_Is_Only_Its_Operator_Header()
    {
        var root = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Hash Match",
            Container = 0,
            IsContainerCollapsed = true
        };

        Build([new(root, -1, false)]);

        Assert.Equal(CompilationTreeBox.OperatorHeight, root.Height);
    }

    [Fact]
    public void A_Box_With_A_Data_Value_Grows_Past_The_Usual_Width_To_Fit_It()
    {
        CompilationTreeBox Hash(bool isData) => new()
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows =
            [
                new CompilationTreeRow
                {
                    Label = "Build Input Values",
                    Index = "0",
                    Name = "CValConstXVar",
                    Detail = "50",
                    Depth = 1,
                    IsData = isData
                }
            ]
        };

        var (plain, data) = (Hash(false), Hash(true));

        Build([new(plain, -1, false)]);

        Build([new(data, -1, false)]);

        Assert.Equal((MaximumBoxWidth, true), (plain.Width, data.Width > MaximumBoxWidth));
    }

    [Fact]
    public void Each_Added_Column_Makes_Room_For_Its_Heading_And_Cells()
    {
        CompilationTreeBox Program(string[] headings, string[] cells) => new()
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "I", Headings = headings },
                    new CompilationTreeRow
                    {
                        Index = "0",
                        Name = "G",
                        Detail = "1",
                        Depth = 1,
                        Cells = [.. cells.Select(c => new CompilationTreeCell(c))]
                    }]
        };

        var stack = Program(["Handler", "Operand", "Stack"], ["Push 1"]);

        var added = Program(["Handler", "Operand", "Stack", "Parameter 3"], ["Push 1", "0x1F4000260A8"]);

        Build([new(stack, -1, false)]);

        Build([new(added, -1, false)]);

        Assert.True(added.Width - stack.Width >= "0x1F4000260A8".Length * 7);
    }

    [Fact]
    public void A_Table_With_Its_Detail_Column_Turned_Off_Is_Narrower()
    {
        CompilationTreeBox Program(string detailHeading, string detail) => new()
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "I", Headings = ["Handler", detailHeading] },
                    new CompilationTreeRow { Index = "0", Name = "CTEsCompare<Int,Int>::BlCompareXcArgArg", Detail = detail, Depth = 1 }]
        };

        var (shown, hidden) = (Program("Operand", "1"), Program(string.Empty, string.Empty));

        Build([new(shown, -1, false)]);

        Build([new(hidden, -1, false)]);

        Assert.True(hidden.Width < shown.Width);
    }

    [Fact]
    public void A_Third_Column_Widens_For_Its_Longest_Text()
    {
        CompilationTreeBox Program(string extra) => new()
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "I", Headings = ["Handler", "Operand", "Stack"] },
                    new CompilationTreeRow { Index = "0", Name = "G", Detail = "1", Depth = 1, Cells = [new(extra)] }]
        };

        var (push, both) = (Program("Push 1"), Program("Pop 2, Push 1"));

        Build([new(push, -1, false)]);

        Build([new(both, -1, false)]);

        Assert.True(both.Width > push.Width);
    }

    [Fact]
    public void A_Table_Is_Wider_Than_A_Plain_Box_And_Keeps_Its_Width_When_Its_Operands_Change()
    {
        CompilationTreeBox Program(string operand) => new()
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Instructions", Headings = ["Handler", "Operand", "Stack"] },
                    new CompilationTreeRow { Index = "0", Name = "CTEsCompare<Int,Int>::BlCompareXcArgArg", Detail = operand, Depth = 1 }]
        };

        var (before, after) = (Program("9"), Program("Clustered table row 1000"));

        Build([new(before, -1, false)]);

        Build([new(after, -1, false)]);

        Assert.Equal((true, before.Width), (before.Width > MaximumBoxWidth, after.Width));
    }

    [Fact]
    public void A_Table_Leaves_Its_Values_The_Same_Room_As_A_Plain_Row()
    {
        var bindings = new CompilationTreeBox
        {
            Node = 0,
            Name = "AccBindings",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Column Bindings", Headings = ["Type", "Offset"] },
                    new CompilationTreeRow { Index = "0", Name = "Int", Detail = "4", Depth = 1 }]
        };

        Build([new(bindings, -1, false)]);

        Assert.True(bindings.Width < MaximumBoxWidth);
    }

    [Fact]
    public void A_List_Name_Widens_The_Column_Before_Its_Items_Like_A_Field_Name()
    {
        CompilationTreeBox Executor(string label) => new()
        {
            Node = 0,
            Name = "Predicate",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Index = "0", Label = label, Name = "CValEsConstXVar", Detail = "1000", Depth = 1 }]
        };

        var (narrow, wide) = (Executor("In"), Executor("Operand Values With A Long Name"));

        Build([new(narrow, -1, false)]);

        Build([new(wide, -1, false)]);

        Assert.True(wide.Width > narrow.Width);
    }

    [Fact]
    public void A_Box_Keeps_Its_Width_When_Its_Values_Change()
    {
        CompilationTreeBox Scan(string value) => new()
        {
            Node = 0,
            Name = "CQScanTopNew",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Rows Remaining", Detail = value }]
        };

        var (before, after) = (Scan("9"), Scan("Clustered table row 1000"));

        Build([new(before, -1, false)]);

        Build([new(after, -1, false)]);

        Assert.Equal(before.Width, after.Width);
    }

    [Fact]
    public void A_Row_That_Repeats_Its_Name_Needs_No_Value_Column()
    {
        CompilationTreeBox Owner(string detail) => new()
        {
            Node = 0,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Prefetch Buffer", Detail = detail }]
        };

        var (repeated, other) = (Owner("Prefetch Buffer"), Owner("RowsetNewSS Prefetch Buffer"));

        Build([new(repeated, -1, false)]);

        Build([new(other, -1, false)]);

        Assert.Equal((true, false, true), (repeated.Rows[0].IsNameOnly, other.Rows[0].IsNameOnly, repeated.Width < other.Width));
    }

    [Fact]
    public void A_Profiled_Operator_Adds_A_Header_Above_The_Title()
    {
        var box = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Clustered Index Seek",
            OperatorIcon = "ClusteredIndexSeek"
        };

        Build([new(box, -1, false)]);

        var needed = CompilationTreeBox.IconSize + CompilationTreeBox.IconGap + "Clustered Index Seek".Length * 7;

        Assert.Equal((CompilationTreeBox.OperatorHeight + HeaderHeight, true), (box.Height, box.Width >= needed));
    }

    [Fact]
    public void A_Container_Takes_Its_Header_From_The_Profiled_Operator_And_Surrounds_Its_Boxes()
    {
        var profile = new CompilationTreeBox
        {
            Node = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Operator = "Clustered Index Seek",
            OperatorIcon = "ClusteredIndexSeek",
            Container = 1
        };

        var iterator = new CompilationTreeBox { Node = 2, Name = "CQScanRangeNew", Detail = string.Empty, Container = 1 };

        var scene = Build([Item(0, -1), new(profile, 0, false), new(iterator, 1, false, IsWrapped: true)],
                          direction: TraceCompileDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal(("Clustered Index Seek", "ClusteredIndexSeek", profile.Y - 6, iterator.Y + iterator.Height + 6),
                     (container.Operator, container.OperatorIcon, container.Y, container.Y + container.Height));
    }

    [Fact]
    public void A_Container_Expands_And_Collapses_Through_The_Box_It_Is_Named_For()
    {
        Action expandAll = () => { };

        Action collapseAll = () => { };

        var profile = new CompilationTreeBox
        {
            Node = 1,
            Name = "CQScanProfileNew",
            Detail = string.Empty,
            Container = 1,
            ExpandAll = expandAll,
            CollapseAll = collapseAll
        };

        var iterator = new CompilationTreeBox
        {
            Node = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            ExpandAll = () => { }
        };

        var scene = Build([Item(0, -1), new(profile, 0, false), new(iterator, 1, false, IsWrapped: true)],
                          direction: TraceCompileDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.Equal((expandAll, collapseAll), (container.ExpandAll, container.CollapseAll));
    }

    [Fact]
    public void A_Line_Inside_A_Container_Stays_Inside_It_And_A_Line_Leaving_It_Runs_Outside()
    {
        var iterator = new CompilationTreeBox
        {
            Node = 1,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new CompilationTreeRow { Name = "Row Bindings" }, new CompilationTreeRow { Name = "Prefetch Buffer" }]
        };

        var buffer = new CompilationTreeBox { Node = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        var scene = Build([Item(0, -1),
                           new(iterator, 0, false),
                           new(buffer, 1, false, 1, IsOwned: true),
                           new(Box(3), 1, false, 0, IsOwned: true)],
                          direction: TraceCompileDirection.LeftRight);

        var container = scene.Containers.Single();

        var inside = scene.Connections.Single(c => c.Target == 2).Lines;

        var outside = scene.Connections.Single(c => c.Target == 3).Lines;

        Assert.Equal((true, true),
                     (inside.All(l => Math.Min(l.X1, l.X2) > container.X
                                      && Math.Max(l.X1, l.X2) < container.X + container.Width
                                      && Math.Min(l.Y1, l.Y2) > container.Y
                                      && Math.Max(l.Y1, l.Y2) < container.Y + container.Height),
                      outside.Min(l => Math.Min(l.X1, l.X2)) < container.X - 6));
    }

    [Fact]
    public void A_Line_Inside_A_Panel_Stays_Inside_It_And_A_Line_Leaving_It_Runs_Outside()
    {
        var executor = new CompilationTreeBox
        {
            Node = 1,
            Name = "Output Executor",
            Detail = string.Empty,
            Panel = 1,
            Rows = [new CompilationTreeRow { Name = "Evaluator" }, new CompilationTreeRow { Name = "Program" }]
        };

        var program = new CompilationTreeBox { Node = 2, Name = "CEsComp", Detail = string.Empty, Panel = 1 };

        var scene = Build([Item(0, -1),
                           new(executor, 0, false),
                           new(program, 1, false, 1, IsOwned: true),
                           new(Box(3), 1, false, 0, IsOwned: true)],
                          direction: TraceCompileDirection.LeftRight);

        var panel = scene.Panels.Single();

        var inside = scene.Connections.Single(c => c.Target == 2).Lines;

        var outside = scene.Connections.Single(c => c.Target == 3).Lines;

        Assert.Equal((true, true),
                     (inside.All(l => Math.Min(l.X1, l.X2) > panel.X
                                      && Math.Max(l.X1, l.X2) < panel.X + panel.Width
                                      && Math.Min(l.Y1, l.Y2) > panel.Y
                                      && Math.Max(l.Y1, l.Y2) < panel.Y + panel.Height),
                      outside.Min(l => Math.Min(l.X1, l.X2)) < panel.X - 6));
    }

    [Fact]
    public void An_Owned_Input_Linking_Into_A_Child_Beside_Its_Owner_Sits_Right_Of_The_Owner_Level_With_Its_Row()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Input" }, new CompilationTreeRow { Name = "Build Input Values" }]
        };

        var input = new CompilationTreeBox { Node = 3, Name = "CValConstXVar", Detail = string.Empty };

        var scene = Build([new(owner, -1, false),
                           new(Box(1), 0, false, 0),
                           new(Box(2), 1, false),
                           new(input, 0, false, 1, IsOwned: true, IsRight: true)],
                          links: [new(3, -1, 2)],
                          direction: TraceCompileDirection.LeftRight);

        Assert.Equal((true, owner.Y + HeaderHeight + 1.5 * CompilationTreeBox.RowHeight),
                     (input.X > owner.X + owner.Width, input.Y + HeaderHeight / 2));
    }

    [Fact]
    public void An_Input_Read_From_A_Child_Operator_Sits_In_That_Operators_Output_Column()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Inputs" }, new CompilationTreeRow { Name = "Build Input Values" }]
        };

        var profile = new CompilationTreeBox { Node = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var buffer = new CompilationTreeBox { Node = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        var input = new CompilationTreeBox { Node = 3, Name = "CValConstXVar", Detail = string.Empty };

        var scene = Build([new(owner, -1, false),
                           new(profile, 0, false, 0),
                           new(buffer, 1, false),
                           new(input, 0, false, 1, IsOwned: true, IsRight: true)],
                          links: [new(3, -1, 2)],
                          direction: TraceCompileDirection.LeftRight);

        var container = scene.Containers.Single();

        var isInside = input.X > container.X
                       && input.X + input.Width < container.X + container.Width
                       && input.Y > container.Y
                       && input.Y + input.Height < container.Y + container.Height;

        Assert.Equal((true, true, true), (isInside, input.X < profile.X, scene.Connections.Any(c => c.Source == 0 && c.Target == 3)));
    }

    [Fact]
    public void A_Container_Beside_Its_Parent_Leaves_Four_Lanes_Of_Room_For_Lines_Between_Them()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Inputs" }]
        };

        var profile = new CompilationTreeBox { Node = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var scene = Build([new(owner, -1, false), new(profile, 0, false, 0)], direction: TraceCompileDirection.LeftRight);

        Assert.True(scene.Containers.Single().X - (owner.X + owner.Width) >= 48);
    }

    [Fact]
    public void A_Line_Dropping_Into_A_Panel_Turns_Eight_Pixels_Above_It()
    {
        var statement = new CompilationTreeBox
        {
            Node = 1,
            Name = "CXStmtSelect",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Output Executor" }]
        };

        var executor = new CompilationTreeBox
        {
            Node = 2,
            Name = "Output Executor",
            Detail = string.Empty,
            Panel = 2,
            Rows = [new CompilationTreeRow { Name = "Program" }]
        };

        var program = new CompilationTreeBox { Node = 3, Name = "CEsComp", Detail = string.Empty, Panel = 2 };

        var scene = Build([Item(0, -1),
                           new(statement, 0, false),
                           new(executor, 1, false, 0, IsOwned: true),
                           new(program, 2, false, 0, IsOwned: true)],
                          direction: TraceCompileDirection.LeftRight);

        var panel = scene.Panels.Single();

        var turn = scene.Connections.Single(c => c.Target == 2).Lines.Where(l => Math.Abs(l.Y1 - l.Y2) < 0.5).Max(l => l.Y1);

        Assert.InRange(panel.Y - turn, 8 - 0.5, 8 + 0.5);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(1, false)]
    public void A_Table_Heading_With_Room_Is_Written_Upright_In_A_Narrow_Column(int count, bool expected)
    {
        var box = new CompilationTreeBox
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Instructions", Headings = ["Handler", "Operand"] },
                    .. Enumerable.Range(0, count).Select(i => new CompilationTreeRow { Index = $"{i}", Name = "GetData", Depth = 1 })]
        };

        Build([new(box, -1, false)]);

        Assert.Equal(expected, box.Rows[0].IsVertical);
    }

    [Fact]
    public void A_Link_Leaving_A_Container_Keeps_Eight_Pixels_Clear_Of_It_Once_Outside()
    {
        var profile = new CompilationTreeBox { Node = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var iterator = new CompilationTreeBox
        {
            Node = 2,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new CompilationTreeRow { Name = "Rowset" }]
        };

        var scene = Build([Item(0, -1), new(profile, 0, false), new(iterator, 1, false, IsWrapped: true), Item(3, 0)],
                          links: [new(2, 0, 3)],
                          direction: TraceCompileDirection.LeftRight);

        var container = scene.Containers.Single();

        var (left, top) = (container.X - 7.5, container.Y - 7.5);

        var (right, bottom) = (container.X + container.Width + 7.5, container.Y + container.Height + 7.5);

        var lines = scene.Connections.Single(c => c.Source == 2 && c.Target == 3).Lines;

        Assert.DoesNotContain(lines.Skip(1), l => Math.Max(l.X1, l.X2) > left
                                                  && Math.Min(l.X1, l.X2) < right
                                                  && Math.Max(l.Y1, l.Y2) > top
                                                  && Math.Min(l.Y1, l.Y2) < bottom);
    }

    [Fact]
    public void A_Box_In_A_Container_Sits_Under_Its_Iterator_Even_With_A_Tall_Branch_Beside_It()
    {
        var iterator = new CompilationTreeBox
        {
            Node = 1,
            Name = "CQScanTableScanNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new CompilationTreeRow { Name = "Rowset" }, new CompilationTreeRow { Name = "Prefetch Buffer" }]
        };

        var buffer = new CompilationTreeBox { Node = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        Build([Item(0, -1),
               new(iterator, 0, false),
               new(buffer, 1, false, 1, IsOwned: true),
               new(Box(3), 1, false, 0),
               Item(4, 3),
               Item(5, 3),
               Item(6, 3)],
              direction: TraceCompileDirection.LeftRight);

        Assert.Equal(iterator.Y + iterator.Height + RowGap, buffer.Y);
    }

    [Fact]
    public void A_Box_Below_A_Container_Keeps_Eight_Pixels_From_It()
    {
        var iterator = new CompilationTreeBox
        {
            Node = 1,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Container = 1,
            Rows = [new CompilationTreeRow { Name = "Range Enumerator" }, new CompilationTreeRow { Name = "Prefetch Buffer" }]
        };

        var buffer = new CompilationTreeBox { Node = 2, Name = "Prefetch Buffer", Detail = string.Empty, Container = 1 };

        var enumerator = Box(3);

        var scene = Build([Item(0, -1),
                           new(iterator, 0, false),
                           new(buffer, 1, false, 1, IsOwned: true),
                           new(enumerator, 1, false, 0, IsOwned: true)],
                          direction: TraceCompileDirection.LeftRight);

        var container = scene.Containers.Single();

        Assert.True(enumerator.Y - (container.Y + container.Height) >= 8);
    }

    [Fact]
    public void A_Container_Beside_Its_Parent_Keeps_Eight_Pixels_From_The_Line_Into_It()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQueryScan",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Root Iterator" }]
        };

        var profile = new CompilationTreeBox { Node = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var iterator = new CompilationTreeBox { Node = 2, Name = "CQScanTopNew", Detail = string.Empty, Container = 1 };

        var scene = Build([new(owner, -1, false), new(profile, 0, false, 0), new(iterator, 1, false, IsWrapped: true)],
                          direction: TraceCompileDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Target == 1).Lines;

        var container = scene.Containers.Single();

        Assert.DoesNotContain(lines, l => Math.Abs(l.X1 - l.X2) < 0.5 && container.X - l.X1 < 8);
    }

    [Fact]
    public void A_Link_From_Outside_A_Container_Keeps_Clear_Of_It()
    {
        var profile = new CompilationTreeBox { Node = 1, Name = "CQScanProfileNew", Detail = string.Empty, Container = 1 };

        var iterator = new CompilationTreeBox { Node = 2, Name = "CQScanRangeNew", Detail = string.Empty, Container = 1 };

        var scene = Build([Item(0, -1), new(profile, 0, false), new(iterator, 1, false), Item(3, 2), Item(4, 0)],
                          links: [new(3, -1, 4)],
                          direction: TraceCompileDirection.LeftRight);

        var container = scene.Containers.Single();

        var (left, top) = (container.X - 5, container.Y - 5);

        var (right, bottom) = (container.X + container.Width + 5, container.Y + container.Height + 5);

        var lines = scene.Connections.Single(c => c.Source == 3 && c.Target == 4).Lines;

        Assert.DoesNotContain(lines, l => Math.Max(l.X1, l.X2) > left
                                          && Math.Min(l.X1, l.X2) < right
                                          && Math.Max(l.Y1, l.Y2) > top
                                          && Math.Min(l.Y1, l.Y2) < bottom);
    }

    [Fact]
    public void Owned_Inputs_Sit_In_The_Order_Of_What_They_Link_To()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Inputs" },
                    new CompilationTreeRow { Name = "Build Input Values" },
                    new CompilationTreeRow { Name = "Probe Input Values" }]
        };

        var (build, probe) = (Box(3), Box(4));

        var scene = Build([new(owner, -1, false),
                           new(Box(1), 0, false, 0),
                           new(Box(2), 0, false, 0),
                           new(build, 0, false, 1, IsOwned: true),
                           new(probe, 0, false, 2, IsOwned: true)],
                          links: [new(3, -1, 1), new(4, -1, 2)],
                          direction: TraceCompileDirection.LeftRight);

        Assert.Equal((true, true), (scene.Boxes[1].Y < scene.Boxes[2].Y, build.Y < probe.Y));
    }

    [Fact]
    public void A_Link_From_An_Owned_Box_Leaves_Its_Right_Side()
    {
        var parent = new CompilationTreeBox
        {
            Node = 1,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Prefetch Buffer" }]
        };

        var owned = Box(2);

        var scene = Build([Item(0, -1), new(parent, 0, false), new(owned, 1, false, 0, IsOwned: true)],
                          links: [new(2, -1, 0)],
                          direction: TraceCompileDirection.LeftRight);

        var path = scene.Connections.Single(c => c.Source == 2 && c.Target == 0).Lines;

        Assert.Equal(owned.X + owned.Width, path[0].X1);
    }

    [Fact]
    public void A_Dotted_Link_Leaves_The_Right_Of_Its_Box_And_Is_Dotted_All_The_Way()
    {
        var scene = Build([Item(0, -1), Item(1, -1)], links: [new(1, -1, 0, true)]);

        var (target, source) = (scene.Boxes[0], scene.Boxes[1]);

        var path = scene.Connections.Single(c => c.Source == 1).Lines;

        Assert.Equal((true, source.X + source.Width, true),
                     (target.X < source.X, path[0].X1, path.All(l => l.IsDotted)));
    }

    [Fact]
    public void A_Labelled_Link_Puts_Its_Label_Beside_Its_Line_Clear_Of_The_Boxes()
    {
        var scene = Build([Item(0, -1), Item(1, -1)], links: [new(1, -1, 0, true, "Direct Select")]);

        var label = scene.Labels.Single();

        bool IsOverlapping(CompilationTreeBox box)
            => label.X < box.X + box.Width
               && label.X + label.Width > box.X
               && label.Y < box.Y + box.Height
               && label.Y + label.Height > box.Y;

        bool IsBeside(CompilationTreeLine line)
            => line.X1 == line.X2
                ? Math.Min(Math.Abs(label.X - line.X1), Math.Abs(label.X + label.Width - line.X1)) <= 6
                  && Math.Max(line.Y1, line.Y2) > label.Y
                  && Math.Min(line.Y1, line.Y2) < label.Y + label.Height
                : Math.Min(Math.Abs(label.Y - line.Y1), Math.Abs(label.Y + label.Height - line.Y1)) <= 6
                  && Math.Max(line.X1, line.X2) > label.X
                  && Math.Min(line.X1, line.X2) < label.X + label.Width;

        Assert.Equal(("Direct Select", false, true),
                     (label.Text, scene.Boxes.Any(IsOverlapping), scene.Connections.Single(c => c.Source == 1).Lines.Any(IsBeside)));
    }

    [Fact]
    public void A_Box_Outside_The_Trace_Fits_Its_Name_And_Its_Line_Ends_In_An_Arrow()
    {
        var outside = new CompilationTreeBox { Node = 1, Name = "TDS", Detail = string.Empty, IsOutside = true };

        var scene = Build([Item(0, -1), new(outside, 0, false)]);

        Assert.Equal((true, true, false),
                     (outside.Width < CompilationTreeLayout.BoxWidth,
                      scene.Connections.Single(c => c.Target == 1).HasArrow,
                      scene.Connections.Any(c => c.Target != 1 && c.HasArrow)));
    }

    [Fact]
    public void A_Line_To_A_Box_Outside_The_Trace_Leaves_The_Bottom_Centre_And_Runs_Right_In_Left_Right()
    {
        var sender = new CompilationTreeBox
        {
            Node = 0,
            Name = "CValOdsRow",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Id", Detail = "10900" }, new CompilationTreeRow { Name = "TextField", Detail = "Row" }]
        };

        var outside = new CompilationTreeBox { Node = 1, Name = "TDS", Detail = string.Empty, IsOutside = true };

        var scene = Build([new(sender, -1, false), new(outside, 0, false)], direction: TraceCompileDirection.LeftRight);

        var lines = scene.Connections.Single(c => c.Target == 1).Lines;

        var middle = outside.Y + CompilationTreeLayout.HeaderHeight / 2;

        Assert.Equal(((sender.X + sender.Width / 2, sender.Y + sender.Height), (outside.X, middle), true),
                     ((lines[0].X1, lines[0].Y1), (lines[^1].X2, lines[^1].Y2), middle > sender.Y + sender.Height));
    }

    [Fact]
    public void The_Line_From_An_Output_Row_Is_An_Output()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CEsComp",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "0", Detail = "GetData" },
                    new CompilationTreeRow { Name = "1", Detail = "SetMultData", IsOutput = true }]
        };

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, 0), new(Box(2), 0, false, 1)]);

        Assert.Equal([false, true], scene.Connections.OrderBy(c => c.Row).Select(c => c.IsOutput));
    }

    [Fact]
    public void With_Data_An_Owned_Child_Is_Entered_By_A_Drop_Long_Enough_For_An_Arrow_And_A_Lead_In()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanRangeNew",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Rowset" }, new CompilationTreeRow { Name = "Prefetch Buffer" }]
        };

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, 1, IsOwned: true), new(Box(2), 0, false, 0)],
                          direction: TraceCompileDirection.LeftRight,
                          lineage: Flowing(2, 1));

        var drop = scene.Connections.Single(c => c.Target == 1).Lines[^1];

        Assert.Equal(12, drop.Y2 - drop.Y1);
    }

    [Fact]
    public void With_Data_A_Side_Child_Is_Entered_By_A_Branch_Long_Enough_For_An_Arrow_And_A_Lead_In()
    {
        var owner = new CompilationTreeBox
        {
            Node = 0,
            Name = "CQScanHash",
            Detail = string.Empty,
            Rows = [new CompilationTreeRow { Name = "Build" }, new CompilationTreeRow { Name = "Probe" }]
        };

        var scene = Build([new(owner, -1, false), new(Box(1), 0, false, 1), new(Box(2), 0, false, 1)],
                          direction: TraceCompileDirection.LeftRight,
                          lineage: Flowing(1, 2));

        Assert.All(scene.Connections, c => Assert.True(c.Lines[^1].X2 - c.Lines[^1].X1 >= 12));
    }

    private static CompilationTreeLineage Flowing(long from, long to)
        => new(new Dictionary<long, IReadOnlyList<long>> { [to] = [from] }, new Dictionary<long, IReadOnlyList<long>>());

    private static CompilationTreeLayoutItem Item(int node, int parent) => new(Box(node), parent, false);

    private static CompilationTreeBox Box(int node) => new() { Node = node, Name = $"Node {node}", Detail = string.Empty };

    private static CompilationTreeLayoutItem StageItem(int node, int parent)
        => new(new CompilationTreeBox { Node = node, Name = $"Stage {node}", Detail = string.Empty, IsStage = true }, parent, false);
}
