using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Enums;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Locators.Values;

namespace InternalsViewer.Query.FullTrace.Tests.Replay.Hooks;

[Trait("Category", "Unit")]
public class PlanNodeHookTests
{
    private const uint Thread = 7;

    private const ulong GetRow = 0x1000;

    private const ulong BatchHelperGetRow = 0x1100;

    private const ulong BatchGetData = 0x2100;

    private const ulong BatchFactory = 0x2200;

    private const ulong Constructor = 0x2300;

    private const ulong Teardown = 0x2400;

    private const ulong PlanObjectTable = 0x7000;

    private const ulong BatchPlanObjectTable = 0x7100;

    private const ulong PlanObject = 0x1F4_0000_7000;

    private const ulong BatchPlanObject = 0x1F4_0000_7100;

    private const ulong Query = 0x1F4_0000_7200;

    private const ulong Parent = 0x1F4_0000_1000;

    private const ulong Child = 0x1F4_0000_2000;

    private const ulong Context = 0x1F4_0000_3000;

    private const ulong Value = 0x1F4_0000_6000;


    [Fact]
    public void A_Row_Iterator_Reports_The_Plan_Node_Of_Its_Plan_Object()
    {
        var replay = PlanObjects().Write(Parent + 0x10, PlanObject);

        var hook = CreateHook();

        hook.OnEntry(Call(GetRow, 1, Parent), replay);

        Assert.Equal(new IteratorPlanNode(Parent, PlanObject, 0, Query, 2), Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void A_Row_Iterator_On_SQL_Server_2022_Reports_The_Plan_Node_Of_Its_Plan_Object()
    {
        var replay = PlanObjects(EngineLayout.Get(new Version(16, 0))).Write(Parent + 0x10, Parent + 0x10)
                                                                      .Write(Parent + 0x48, PlanObject);

        var hook = CreateHook();

        hook.OnEntry(Call(GetRow, 1, Parent), replay);

        Assert.Equal(new IteratorPlanNode(Parent, PlanObject, 0, Query, 2), Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void A_Batch_Helper_On_SQL_Server_2022_Reports_The_Plan_Node_Of_The_Operator_It_Adapts()
    {
        var replay = PlanObjects(EngineLayout.Get(new Version(16, 0))).Write(Parent + 0x10, Parent + 0x10)
                                                                      .Write(Parent + 0x48, PlanObject);

        var hook = CreateHook();

        hook.OnEntry(Call(BatchHelperGetRow, 1, Parent), replay);

        Assert.Equal(new IteratorPlanNode(Parent, PlanObject, 0, Query, 2, IsBatchHelper: true), Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void A_Batch_Helper_Reports_The_Plan_Node_Of_The_Operator_It_Adapts_And_Is_Marked_As_A_Helper()
    {
        var replay = PlanObjects().Write(Parent + 0x10, PlanObject);

        var hook = CreateHook();

        hook.OnEntry(Call(BatchHelperGetRow, 1, Parent), replay);

        Assert.Equal(new IteratorPlanNode(Parent, PlanObject, 0, Query, 2, IsBatchHelper: true), Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void A_Batch_Iterator_Reports_The_Plan_Node_Of_The_Row_Plan_Object_It_Points_To()
    {
        var replay = PlanObjects().Write(Child + 0x10, BatchPlanObject);

        var hook = CreateHook();

        hook.OnEntry(Call(BatchGetData, 1, Child), replay);

        Assert.Equal(new IteratorPlanNode(Child, PlanObject, BatchPlanObject, Query, 2), Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void A_Batch_Iterator_Built_By_Its_Factory_Reports_Its_Plan_Node()
    {
        var replay = PlanObjects();

        var hook = CreateHook();

        hook.OnEntry(Call(BatchFactory, 1, BatchPlanObject), replay);

        hook.OnReturn(Call(BatchFactory, 1, BatchPlanObject, returnValue: Child, at: 3), replay);

        Assert.Equal(new IteratorPlanNode(Child, PlanObject, BatchPlanObject, Query, 2, new TracePoint(At(1), 1)),
                     Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void A_Plan_Object_Missing_From_The_Trace_Is_Read_Again_On_A_Later_Call()
    {
        var hook = CreateHook();

        var built = Slots(0, 0).Write(BatchPlanObject, BatchPlanObjectTable);

        hook.OnEntry(Call(BatchFactory, 1, BatchPlanObject), built);

        hook.OnReturn(Call(BatchFactory, 1, BatchPlanObject, returnValue: Child), built);

        Assert.Empty(hook.GetPlanNodes());

        hook.OnEntry(Call(BatchGetData, 2, Parent), PlanObjects());

        Assert.Equal(new IteratorPlanNode(Child, PlanObject, BatchPlanObject, Query, 2, new TracePoint(At(1), 1)),
                     Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void An_Iterator_Sharing_A_Plan_Object_Already_Read_Reports_Its_Plan_Node_When_The_Plan_Object_Is_Not_In_The_Trace()
    {
        var hook = CreateHook();

        hook.OnEntry(Call(GetRow, 1, Parent), PlanObjects().Write(Parent + 0x10, PlanObject));

        hook.OnEntry(Call(GetRow, 2, Child), new FakeTraceReplay().Write(Child + 0x10, PlanObject));

        Assert.Equal(new IteratorPlanNode(Child, PlanObject, 0, Query, 2), hook.GetPlanNodes().Single(n => n.Iterator == Child));
    }

    [Fact]
    public void A_Row_Iterator_Reports_When_Its_Constructor_Ran()
    {
        var replay = PlanObjects().Write(Parent + 0x10, PlanObject);

        var hook = CreateHook();

        hook.OnEntry(Call(Constructor, 1, Parent), replay);

        hook.OnReturn(Call(Constructor, 1, Parent), replay);

        hook.OnEntry(Call(GetRow, 2, Parent), replay);

        Assert.Equal(new TracePoint(At(1), 1), Assert.Single(hook.GetPlanNodes()).Constructed);
    }

    [Fact]
    public void A_Plan_Object_Missing_From_The_Trace_Is_Read_Again_When_The_Query_Is_Torn_Down()
    {
        var hook = CreateHook();

        var built = Slots(0, 0).Write(BatchPlanObject, BatchPlanObjectTable);

        hook.OnEntry(Call(BatchFactory, 1, BatchPlanObject), built);

        hook.OnReturn(Call(BatchFactory, 1, BatchPlanObject, returnValue: Child), built);

        hook.OnEntry(Call(Teardown, 2, Parent), PlanObjects());

        Assert.Equal(new IteratorPlanNode(Child, PlanObject, BatchPlanObject, Query, 2, new TracePoint(At(1), 1)),
                     Assert.Single(hook.GetPlanNodes()));
    }

    [Fact]
    public void The_Query_Teardown_Is_Watched_On_Entry_Only()
    {
        var hook = CreateHook();

        Assert.Equal(TraceHookEvents.Entry, hook.Functions.Single(f => f.Address == Teardown).Events);
    }

    [Fact]
    public void An_Iterator_Whose_Plan_Object_Is_Not_A_Plan_Object_Reports_No_Plan_Node()
    {
        var replay = PlanObjects().Write(Parent + 0x10, Value).Write(Value, 0x7200UL);

        var hook = CreateHook();

        hook.OnEntry(Call(GetRow, 1, Parent), replay);

        Assert.Empty(hook.GetPlanNodes());
    }

    [Fact]
    public void An_Output_Column_Names_The_Plan_Node_That_Produces_It()
    {
        var type = new SqlTypeInfo(0x38, 1, 4, 10, 0, 0);

        var top = new IteratorPlanNode(Parent, BatchPlanObject, 0, Query, 0) { Outputs = [new PlanOutputColumn(Value, PlanObject, type)] };

        var scan = new IteratorPlanNode(Child, PlanObject, 0, Query, 1) { Outputs = [new PlanOutputColumn(Value, PlanObject, type)] };

        var columns = IteratorPlanNode.GetOutputColumns([top, scan]);

        Assert.Equal((1, 1), (Assert.Single(columns[0]).ProducerNodeId, Assert.Single(columns[1]).ProducerNodeId));
    }

    [Fact]
    public void Entering_A_Known_Iterator_Does_Not_Allocate()
    {
        var replay = PlanObjects().Write(Parent + 0x10, PlanObject);

        var hook = CreateHook();

        ulong[] arguments = [Parent, Context, 0, 0];

        hook.OnEntry(Call(GetRow, 1, Parent), replay);

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            var call = new TraceHookCall
            {
                FunctionAddress = GetRow,
                InstanceAddress = Parent,
                CallId = 2,
                CallIndex = 2,
                Position = At(2),
                Thread = Thread,
                Arguments = arguments
            };

            hook.OnEntry(call, replay);
        });

        Assert.Single(hook.GetPlanNodes());
        Assert.Equal(0, allocated);
    }

    private static FakeTraceReplay Slots(ulong first, ulong second, EngineLayout? layout = null)
        => new FakeTraceReplay { Layout = layout ?? EngineLayout.Latest }.Write(Context, first).Write(Context + sizeof(ulong), second);

    private static FakeTraceReplay PlanObjects(EngineLayout? layout = null)
        => Slots(0, 0, layout).Write(PlanObject, PlanObjectTable)
                      .Write(PlanObject + 0x0C, 2)
                      .Write(PlanObject + 0x28, Query)
                      .Write(BatchPlanObject, BatchPlanObjectTable)
                      .Write(BatchPlanObject + 0x10, PlanObject);

    private static PlanNodeHook CreateHook()
        => new(new(new Dictionary<ulong, PlanNodeFunctionType>
               {
                   [GetRow] = PlanNodeFunctionType.Iterator,
                   [BatchHelperGetRow] = PlanNodeFunctionType.BatchHelper,
                   [BatchGetData] = PlanNodeFunctionType.BatchIterator,
                   [BatchFactory] = PlanNodeFunctionType.BatchFactory,
                   [Constructor] = PlanNodeFunctionType.Constructor,
                   [Teardown] = PlanNodeFunctionType.Teardown
               }),
               new(new Dictionary<ulong, PlanObjectClass>
               {
                   [PlanObjectTable] = PlanObjectClass.Row,
                   [BatchPlanObjectTable] = PlanObjectClass.Batch
               }));

    private static TraceHookCall Call(ulong function, ulong id, ulong iterator, ulong returnValue = 0, ulong? at = null)
        => new()
        {
            FunctionAddress = function,
            InstanceAddress = iterator,
            CallId = id,
            CallIndex = (uint)id,
            Position = At(at ?? id),
            Instructions = at ?? id,
            Thread = Thread,
            Arguments = new[] { iterator, Context, 0UL, 0UL },
            ReturnValue = returnValue
        };
}
