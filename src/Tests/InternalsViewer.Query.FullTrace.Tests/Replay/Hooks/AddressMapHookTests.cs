using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.StackObjects;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Replay.Hooks;

[Trait("Category", "Unit")]
public class AddressMapHookTests
{
    private const ulong Constructor = 0x7FF8_0070_0000;

    private const ulong Method = 0x7FF8_0070_1000;

    private const ulong OperatorNew = 0x7FF8_0070_2000;

    private const ulong Factory = 0x7FF8_0070_3000;

    private const ulong Consumer = 0x7FF8_0070_4000;

    private const ulong Getter = 0x7FF8_0070_5000;

    private const ulong StackObject = 0x55_47EF_B300;

    private const ulong HeapObject = 0x21C_0BB4_C180;

    private const ulong Vtable = 0x7FF8_0090_0000;

    private const ulong StackPointer = 0x55_47EF_B200;

    private const uint Thread = 9;

    private static readonly TraceHookFrame[] Frames = [new(5, 0x55_47EF_B400, 0, 2), new(3, 0x55_47EF_B800, 0, 1)];

    [Fact]
    public void An_Object_On_The_Stack_Is_Owned_By_The_Frame_That_Holds_It()
    {
        var (hook, replay) = Create();

        hook.OnEntry(Call(Constructor, 10, arguments: [StackObject, 0, 0, 0]), replay);

        var entry = Assert.Single(hook.Build());

        Assert.Equal((StackObject, 10ul, At(10), 5ul, AddressMapOperation.Constructed),
                     (entry.Address, entry.Frame, entry.FromPosition, entry.Owner, entry.Operation));
        Assert.Equal([(Thread, 5ul)], replay.WatchedFrames);
    }

    [Fact]
    public void An_Owned_Object_Ends_With_Its_Frame()
    {
        var (hook, replay) = Create();

        hook.OnEntry(Call(Constructor, 10, arguments: [StackObject, 0, 0, 0]), replay);

        hook.OnFrameEnded(new TraceHookCall { CallId = 5, Position = At(99), Thread = Thread });

        Assert.Equal(At(99), Assert.Single(hook.Build()).ToPosition);
    }

    [Fact]
    public void An_Allocation_Is_Recorded_When_It_Returns()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        var entry = Assert.Single(hook.Build());

        Assert.Equal((HeapObject, 20ul, At(20), 0ul, AddressMapOperation.Allocated),
                     (entry.Address, entry.Frame, entry.FromPosition, entry.Owner, entry.Operation));
        Assert.Empty(replay.WatchedFrames);
    }

    [Fact]
    public void The_Outermost_Allocation_Of_An_Address_Is_Kept()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        hook.OnReturn(Call(OperatorNew, 12, returnValue: HeapObject), replay);

        Assert.Equal(12ul, Assert.Single(hook.Build()).Frame);
    }

    [Fact]
    public void A_Visit_Only_Counts_On_Allocated_Memory()
    {
        var (hook, replay) = Create();

        hook.OnEntry(Call(Constructor, 10, arguments: [HeapObject, 0, 0, 0]), replay);

        hook.OnEntry(Call(Method, 11, arguments: [HeapObject, 0, 0, 0]), replay);

        Assert.Single(hook.Build());
    }

    [Fact]
    public void A_Declared_Parameter_Names_Memory_Nothing_Else_Has()
    {
        var (hook, replay) = Create();

        hook.OnEntry(Call(Consumer, 10, arguments: [0, HeapObject, 0, 0]), replay);

        var entry = Assert.Single(hook.Build());

        Assert.Equal((HeapObject, AddressMapOperation.Declared, "BaseXact"), (entry.Address, entry.Operation, entry.ClassName));
    }

    [Fact]
    public void A_Declared_Return_Is_Recorded_When_The_Call_Returns()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(Factory, 20, returnValue: HeapObject), replay);

        var entry = Assert.Single(hook.Build());

        Assert.Equal((HeapObject, At(20), AddressMapOperation.Declared, "AccBindings"),
                     (entry.Address, entry.FromPosition, entry.Operation, entry.ClassName));
    }

    [Fact]
    public void A_Declared_Type_Never_Replaces_A_Member_Call()
    {
        var (hook, replay) = Create();

        hook.OnEntry(Call(Method, 10, arguments: [HeapObject, 0, 0, 0]), replay);

        hook.OnEntry(Call(Consumer, 11, arguments: [0, HeapObject, 0, 0]), replay);

        Assert.Equal(AddressMapOperation.Visited, Assert.Single(hook.Build()).Operation);
    }

    [Fact]
    public void A_Member_Call_Follows_A_Declared_Type()
    {
        var (hook, replay) = Create();

        hook.OnEntry(Call(Consumer, 10, arguments: [0, HeapObject, 0, 0]), replay);

        hook.OnEntry(Call(Method, 11, arguments: [HeapObject, 0, 0, 0]), replay);

        Assert.Equal([AddressMapOperation.Declared, AddressMapOperation.Visited], hook.Build().Select(e => e.Operation));
    }

    [Fact]
    public void A_Function_Is_Hooked_For_Every_Event_Its_Types_Need()
    {
        var (hook, _) = Create();

        var events = hook.Functions.ToDictionary(f => f.Address, f => f.Events);

        Assert.Equal((TraceHookEvents.Entry, TraceHookEvents.Return, TraceHookEvents.Entry | TraceHookEvents.Return),
                     (events[Consumer], events[Factory], events[Getter]));
    }

    [Fact]
    public void An_Unnamed_Allocation_Is_Named_By_Its_Vtable()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        replay.Write(HeapObject, Vtable);

        hook.OnEntry(Call(Method, 21, arguments: [0, HeapObject, 0, 0]), replay);

        var entry = Assert.Single(hook.Build());

        Assert.Equal((AddressMapOperation.Allocated, "CQScanTableScanNew"), (entry.Operation, entry.ClassName));
    }

    [Fact]
    public void A_Vtable_Outranks_Later_Member_Calls_And_Declared_Types()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        replay.Write(HeapObject, Vtable);

        hook.OnEntry(Call(Method, 21, arguments: [HeapObject, 0, 0, 0]), replay);

        hook.OnEntry(Call(Consumer, 22, arguments: [0, HeapObject, 0, 0]), replay);

        Assert.Equal("CQScanTableScanNew", Assert.Single(hook.Build()).ClassName);
    }

    [Fact]
    public void An_Allocation_Is_Read_Once()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        replay.Write(HeapObject, 0x1234ul);

        hook.OnEntry(Call(Method, 21, arguments: [0, HeapObject, 0, 0]), replay);

        replay.Write(HeapObject, Vtable);

        hook.OnEntry(Call(Method, 22, arguments: [0, HeapObject, 0, 0]), replay);

        Assert.Null(Assert.Single(hook.Build()).ClassName);
    }

    [Fact]
    public void An_Object_No_Constructor_Named_Is_Named_By_The_Vtable_It_Holds()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        replay.Write(HeapObject, Vtable);

        hook.OnEntry(Call(Consumer, 21, arguments: [0, HeapObject, 0, 0]), replay);

        Assert.Equal("CQScanTableScanNew", hook.Build()[^1].VtableClassName);
    }

    [Fact]
    public void An_Object_A_Constructor_Named_Is_Not_Renamed_By_Its_Vtable()
    {
        var (hook, replay) = Create();

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        replay.Write(HeapObject, 0x1234ul);

        hook.OnEntry(Call(Constructor, 21, arguments: [HeapObject, 0, 0, 0]), replay);

        replay.Write(HeapObject, Vtable);

        hook.OnEntry(Call(Consumer, 22, arguments: [0, HeapObject, 0, 0]), replay);

        Assert.All(hook.Build(), e => Assert.Null(e.VtableClassName));
    }

    [Fact]
    public void Memory_With_No_Allocation_Is_Not_Read()
    {
        var (hook, replay) = Create();

        replay.Write(HeapObject, Vtable);

        hook.OnEntry(Call(Method, 21, arguments: [0, HeapObject, 0, 0]), replay);

        Assert.Empty(hook.Build());
    }

    [Fact]
    public void Visiting_A_Mapped_Object_Does_Not_Allocate()
    {
        var (hook, replay) = Create();

        ulong[] arguments = [HeapObject, 0, 0, 0];

        replay.Write(HeapObject, Vtable);

        hook.OnReturn(Call(OperatorNew, 20, returnValue: HeapObject), replay);

        hook.OnEntry(Call(Method, 21, arguments), replay);

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            var call = new TraceHookCall
            {
                FunctionAddress = Method,
                CallId = 22,
                Position = At(22),
                Thread = Thread,
                Arguments = arguments,
                StackPointer = StackPointer
            };

            hook.OnEntry(call, replay);
        });

        Assert.Equal("CQScanTableScanNew", Assert.Single(hook.Build()).ClassName);
        Assert.Equal(0, allocated);
    }

    private static (AddressMapHook Hook, FakeTraceReplay Replay) Create()
        => (new AddressMapHook(AddressMapHook.GetOperations([new AddressMapFunction(Constructor, AddressMapOperation.Constructed),
                                                            new AddressMapFunction(Method, AddressMapOperation.Visited),
                                                            new AddressMapFunction(Factory, AddressMapOperation.Declared)
                                                            {
                                                                DeclaredClasses = [new DeclaredClass(ArgumentLayout.ReturnArgumentSlot, "AccBindings")]
                                                            },
                                                            new AddressMapFunction(Consumer, AddressMapOperation.Declared)
                                                            {
                                                                DeclaredClasses = [new DeclaredClass(1, "BaseXact")]
                                                            },
                                                            new AddressMapFunction(Getter, AddressMapOperation.Visited)
                                                            {
                                                                DeclaredClasses = [new DeclaredClass(ArgumentLayout.ReturnArgumentSlot, "CTypeInfo")]
                                                            }]),
                              [new AddressMapFunction(OperatorNew, AddressMapOperation.Allocated)],
                              new Dictionary<ulong, string> { [Vtable] = "CQScanTableScanNew" }),
            new FakeTraceReplay { Frames = Frames });

    private static TraceHookCall Call(ulong function, ulong id, ulong[]? arguments = null, ulong returnValue = 0)
        => new()
        {
            FunctionAddress = function,
            CallId = id,
            Position = At(id),
            Thread = Thread,
            ReplayNodeIndex = 7,
            Arguments = arguments ?? [0, 0, 0, 0],
            ReturnValue = returnValue,
            StackPointer = StackPointer
        };
}
