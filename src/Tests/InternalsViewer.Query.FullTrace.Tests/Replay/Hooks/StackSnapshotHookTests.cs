using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.StackObjects;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Replay.Hooks;

[Trait("Category", "Unit")]
public class StackSnapshotHookTests
{
    private const ulong Method = 0x7FF8_0070_1000;

    private const ulong Consumer = 0x7FF8_0070_4000;

    private const ulong Unrelated = 0x7FF8_0070_6000;

    private const ulong Filler = 0x7FF8_0070_8000;

    private const ulong StackObject = 0x55_47EF_B300;

    private const ulong HeapObject = 0x21C_0BB4_C180;

    private const ulong StackPointer = 0x55_47EF_B200;

    private const ulong OwnerStackPointer = 0x55_47EF_B400;

    private const uint Thread = 9;

    private static readonly TraceHookFrame[] Frames = [new(5, OwnerStackPointer, 0, 2), new(3, 0x55_47EF_B800, 0, 1)];

    [Fact]
    public void An_Object_Is_Read_As_It_Is_Handed_Over_And_Again_When_The_Call_Returns()
    {
        var (hook, replay) = Create();

        replay.Write(StackObject, [1, 2, 3, 4, 5, 6, 7, 8]);

        hook.OnEntry(Call(Method, 10, At(10, 4), [StackObject, 0, 0, 0]), replay);

        replay.Write(StackObject + 2, (byte)9);

        hook.OnReturn(Call(Method, 10, At(20, 6)), replay);

        var snapshots = hook.Build();

        Assert.Equal([(At(10, 3), 0, 8), (At(20, 5), 2, 1)],
                     snapshots.Chunks.SelectMany(c => c.Hits).Select(r => (r.Position, r.Offset, (int)r.Length)));
        Assert.Equal(2, snapshots.SnapshotCount);
    }

    [Fact]
    public void An_Object_Belongs_To_The_Frame_That_Holds_It_And_Ends_With_It()
    {
        var (hook, replay) = Create();

        replay.Write(StackObject, [1, 2, 3, 4]);

        hook.OnEntry(Call(Method, 10, At(10, 4), [StackObject, 0, 0, 0]), replay);

        hook.OnFrameEnded(new TraceHookCall { CallId = 5, Position = At(99), Thread = Thread });

        var item = Assert.Single(hook.Build().Objects);

        Assert.Equal((StackObject, (int)(OwnerStackPointer - StackObject), 2, At(10, 3), At(99)),
                     (item.Address, item.Size, item.OwnerReplayNodeIndex, item.FromPosition, item.ToPosition));
        Assert.Equal([(Thread, 5ul)], replay.WatchedFrames);
    }

    [Fact]
    public void An_Object_Stops_Where_The_Next_Object_In_Its_Frame_Starts()
    {
        var (hook, replay) = Create();

        replay.Write(StackObject, new byte[0x40]);

        hook.OnEntry(Call(Consumer, 10, At(10, 4), [0, StackObject + 0x20, 0, 0]), replay);

        hook.OnEntry(Call(Method, 11, At(11, 4), [StackObject, 0, 0, 0]), replay);

        Assert.Equal([(StackObject + 0x20, (int)(OwnerStackPointer - StackObject - 0x20)), (StackObject, 0x20)],
                     hook.Build().Objects.Select(o => (o.Address, o.Size)));
    }

    [Fact]
    public void An_Object_Handed_Over_As_Its_Class_Is_Read_Across_The_Objects_Inside_It()
    {
        var (hook, replay) = Create();

        replay.Write(StackObject, new byte[0x40]);

        hook.OnEntry(Call(Filler, 10, At(10, 4), [0, StackObject + 0x08, 0, 0]), replay);

        hook.OnEntry(Call(Consumer, 11, At(11, 4), [0, StackObject, 0, 0]), replay);

        replay.Write(StackObject + 0x10, [7, 7]);

        hook.OnReturn(Call(Consumer, 11, At(20, 6)), replay);

        var snapshots = hook.Build();

        Assert.Equal([(StackObject + 0x08, 0, 8, 2)],
                     snapshots.Chunks.SelectMany(c => c.Hits)
                                     .Where(r => r.Position == At(20, 5))
                                     .Select(r => (snapshots.Objects[r.Object].Address, r.Object, r.Offset, (int)r.Length)));
    }

    [Fact]
    public void What_Was_Read_Into_An_Object_Before_Another_Object_Was_Found_Inside_It_Belongs_To_That_Object()
    {
        var (hook, replay) = Create();

        replay.Write(StackObject, new byte[0x40]);

        hook.OnEntry(Call(Filler, 10, At(10, 4), [0, StackObject, 0, 0]), replay);

        replay.Write(StackObject + 0x10, [7, 7]);

        hook.OnReturn(Call(Filler, 10, At(20, 6)), replay);

        hook.OnEntry(Call(Filler, 11, At(30, 4), [0, StackObject + 0x08, 0, 0]), replay);

        var snapshots = hook.Build();

        Assert.Equal([(StackObject + 0x08, 8, 2)],
                     snapshots.Chunks.SelectMany(c => c.Hits)
                                     .Where(r => r.Position == At(20, 5))
                                     .Select(r => (snapshots.Objects[r.Object].Address, r.Offset, (int)r.Length)));
    }

    [Fact]
    public void Only_Objects_On_The_Stack_Handed_To_A_Tracked_Argument_Are_Read()
    {
        var (hook, replay) = Create();

        replay.Write(StackObject, [1, 2, 3, 4]);

        hook.OnEntry(Call(Consumer, 10, At(10, 4), [0, HeapObject, 0, 0]), replay);

        hook.OnEntry(Call(Consumer, 11, At(11, 4), [0, 0x55_47EF_C000, 0, 0]), replay);

        hook.OnEntry(Call(Consumer, 12, At(12, 4), [StackObject, 0, 0, 0]), replay);

        hook.OnEntry(Call(Unrelated, 13, At(13, 4), [StackObject, 0, 0, 0]), replay);

        Assert.Empty(hook.Build().Objects);
    }

    [Fact]
    public void A_Local_Handed_Over_As_An_Untyped_Pointer_In_A_Register_Or_On_The_Stack_Is_Read()
    {
        var (hook, replay) = Create();

        replay.Write(StackObject, new byte[0x40]);

        replay.Write(StackPointer + 0x20, StackObject + 0x10);

        hook.OnEntry(Call(Filler, 10, At(10, 4), [0, StackObject, 0, 0]), replay);

        Assert.Equal([(StackObject, 0x10), (StackObject + 0x10, (int)(OwnerStackPointer - StackObject - 0x10))],
                     hook.Build().Objects.Select(o => (o.Address, o.Size)));
    }

    private static (StackSnapshotHook Hook, FakeTraceReplay Replay) Create()
        => (new StackSnapshotHook(AddressMapHook.GetOperations([new AddressMapFunction(Method, AddressMapOperation.Visited),
                                                                new AddressMapFunction(Consumer, AddressMapOperation.Declared)
                                                                {
                                                                    DeclaredClasses = [new DeclaredClass(1, "BaseXact")]
                                                                },
                                                                new AddressMapFunction(Filler, AddressMapOperation.Declared)
                                                                {
                                                                    Pointers = [1, 4]
                                                                }]),
                                  c => c == "BaseXact" ? 0x20 : 0),
            new FakeTraceReplay { Frames = Frames });

    private static TraceHookCall Call(ulong function, ulong id, TracePosition position, ulong[]? arguments = null)
        => new()
        {
            FunctionAddress = function,
            CallId = id,
            Position = position,
            Thread = Thread,
            ReplayNodeIndex = 7,
            Arguments = arguments ?? [0, 0, 0, 0],
            StackPointer = StackPointer
        };
}
