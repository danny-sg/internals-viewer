using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Structures.Expressions;

[Trait("Category", "Unit")]
public class ExpressionStackMapTests
{
    private const ulong Handler = 0x7FF800001000;

    private static readonly (int?, ulong, bool?)[] BranchProgram =
    [
        (-1, 0, false),
        (-1, 0, false),
        (-1, 0, false),
        (-1, 0, false),
        (-1, 0, false),
        (1, 0, false),
        (1, 9, false),
        (-1, 0, false),
        (0, 10, false),
        (-1, 0, false),
        (4, 0, false),
        (0, 0, true)
    ];

    [Fact]
    public void Loads_Push_And_Count_Removes_Values_From_The_Stack()
    {
        var depths = ExpressionStackMap.Map(BranchProgram);

        Assert.Equal([1, 2, 3, 4, 5, 4, 3, 4, 4, 4, 0, 0], depths.Select(d => d.After));
    }

    [Fact]
    public void A_Branch_Target_Takes_The_Depth_From_The_Branch_Not_The_Jump_Before_It()
    {
        var depths = ExpressionStackMap.Map(BranchProgram);

        Assert.Equal((new ExpressionStackDepth(4, 3), new ExpressionStackDepth(3, 4), new ExpressionStackDepth(4, 0)),
                     (depths[6], depths[9], depths[10]));
    }

    [Fact]
    public void A_Program_With_Subsequences_Has_No_Depth()
    {
        (int?, ulong, bool?)[] instructions =
        [
            (-1, 0, false),
            (0, 7, false),
            (1, 0, false),
            (-1, 0, false),
            (-1, 0, false),
            (0, 0, true),
            (-1, 0, false),
            (1, 0, false),
            (0, 0, true)
        ];

        Assert.All(ExpressionStackMap.Map(instructions), d => Assert.False(d.IsKnown));
    }

    [Fact]
    public void Unread_Memory_Stops_The_Depth_Until_A_Branch_Target()
    {
        (int?, ulong, bool?)[] instructions =
        [
            (-1, 3, false),
            (null, 0, null),
            (-1, 0, false),
            (1, 0, false),
            (0, 0, true)
        ];

        Assert.Equal([1, -1, -1, 0, 0], ExpressionStackMap.Map(instructions).Select(d => d.After));
    }

    [Fact]
    public void A_Count_Below_The_Stack_Has_No_Depth()
    {
        (int?, ulong, bool?)[] instructions =
        [
            (-1, 0, false),
            (2, 0, false),
            (-1, 0, false)
        ];

        Assert.Equal([1, -1, -1], ExpressionStackMap.Map(instructions).Select(d => d.After));
    }

    [Fact]
    public void Slot_Count_Covers_What_The_Current_Instruction_Reads_And_Writes()
    {
        var depths = ExpressionStackMap.Map(BranchProgram);

        Assert.Equal((5, 4, 5, 3),
                     (ExpressionStackMap.GetSlotCount(depths, 5, 7),
                      ExpressionStackMap.GetSlotCount(depths, 10, 7),
                      ExpressionStackMap.GetSlotCount(depths, -1, 7),
                      ExpressionStackMap.GetSlotCount([ExpressionStackDepth.Unknown], 0, 3)));
    }

    [Fact]
    public void Instruction_Rows_Are_Read_Through_The_Layout_Fields()
    {
        var layout = EngineLayout.Latest;

        var code = layout.CodeInstruction;

        var item = new LayoutObject("Instructions", code.Name, 0x1000, 3 * code.Size, MemoryTabLayout.Row, layout.GetFields(code.Name))
        {
            Stride = code.Size
        };

        item.Rows.Add(Row(item, code, Handler, 0xFFFFFFFF, 0));
        item.Rows.Add(Row(item, code, Handler, 1, 0));
        item.Rows.Add(Row(item, code, 0, 0, 0));

        Assert.Equal([1, 0, 0], ExpressionStackMap.Map(code, item).Select(d => d.After));
    }

    private static ulong?[] Row(LayoutObject item, EngineLayout.CodeInstructionLayout code, ulong handler, ulong count, ulong target)
    {
        var values = new ulong?[item.Fields.Count];

        values[item.Fields.FindIndex(f => f.Offset == code.HandlerField.Offset)] = handler;

        values[item.Fields.FindIndex(f => f.Offset == code.StackChangeField.Offset)] = count;

        values[item.Fields.FindIndex(f => f.Offset == code.SecondParameterField.Offset)] = target;

        return values;
    }
}
