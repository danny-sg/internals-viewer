using InternalsViewer.Query.Events.Operators;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.Plans.Model;

namespace InternalsViewer.Query.FullTrace.Tests.Iterators;

[Trait("Category", "Unit")]
public class IteratorLayoutTests
{
    private const ulong Top = 0x1F4_0000_1000;

    private const ulong Inputs = 0x1F4_0000_2000;

    private const ulong Parent = 0x1F4_0000_3000;

    private const ulong Context = 0x1F4_0000_4000;

    private const ulong PlanObject = 0x1F4_0000_5000;


    [Theory]
    [InlineData("CQScanHash", IteratorTargetType.Iterator, "CQScanHash")]
    [InlineData("CQScanMadeUpNew", IteratorTargetType.Iterator, "CQScanNew")]
    [InlineData("CQScanHash", IteratorTargetType.ProfilingIterator, "CQScanNew")]
    [InlineData("CXteTop", IteratorTargetType.PlanObject, "CXteTop")]
    [InlineData("CXteHash", IteratorTargetType.PlanObject, "CXteHash")]
    [InlineData("CXteSpool", IteratorTargetType.PlanObject, "CXte")]
    public void An_Operator_Object_Shows_Its_Class_Or_The_Root_The_Layout_Knows(string className, IteratorTargetType type, string expected)
        => Assert.Equal(expected, IteratorLayout.GetLayoutType(EngineLayout.Latest, className, type));

    [Fact]
    public void An_Iterator_Lists_The_Fields_Its_Class_Adds_Below_The_Iterator_Header()
    {
        var fields = IteratorLayout.GetDerivedFields(EngineLayout.Latest, "CQScanTableScanNew");

        Assert.Equal(["Rowset", "HoBt Id", "Prefetch Manager", "Prefetch Buffer", "Row Bindings", "Rowset Accessor", "Client Row"],
                     fields.Select(f => f.Name));
    }

    [Theory]
    [InlineData("CQScanNew")]
    [InlineData("CXteTop")]
    [InlineData(null)]
    public void Only_A_Class_Below_The_Iterator_Header_Has_Fields_Of_Its_Own(string? className)
        => Assert.Empty(IteratorLayout.GetDerivedFields(EngineLayout.Latest, className));

    [Fact]
    public void Inputs_Are_Read_Until_An_Entry_Is_Not_An_Iterator()
    {
        var memory = new FakeTraceReplay().Write(Parent + 0x08, Inputs).Write(Inputs, Top).Write(Inputs + 0x08, 0x1234UL);

        Assert.Equal([Top], IteratorLayout.GetInputs(memory, Parent, Targets()));
    }

    [Fact]
    public void An_Iterator_Points_To_Its_Execution_Context_And_Its_Plan_Object()
    {
        var layout = EngineLayout.Latest.Iterator;

        var memory = new FakeTraceReplay().Write(Parent + (ulong)layout.ExecutionContextField.Offset, Context)
                                          .Write(Parent + (ulong)layout.PlanObjectField.Offset, PlanObject);

        Assert.Equal((Context, PlanObject),
                     (IteratorLayout.GetExecutionContext(memory, Parent), IteratorLayout.GetPlanObject(memory, Parent)));
    }

    private static Dictionary<ulong, IteratorTarget> Targets()
    {
        var tree = new CallTree();

        var frame = new CallTreeFrame { Module = new("sqlmin"), Address = 0x10, Rva = 0x10, InstanceAddress = Top };

        var getRow = tree.AddCall(tree.Root, frame, 1);

        var top = new ExecutionOperatorEvent
        {
            Name = "Top",
            OperatorDescription = "Top",
            PlanNodeIdentifier = new PlanNodeIdentifier { PlanHandleId = 1, NodeId = 0 }
        };

        return new Dictionary<ulong, IteratorTarget> { [Top] = new(getRow, top) };
    }
}
