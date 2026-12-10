using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Enums;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Replay.Hooks;

[Trait("Category", "Unit")]
public class TransactionLockHookTests
{
    private const ulong LockInternal = 0x7FFB_8B68_E130;

    private const ulong OwnerBlocks = 0x7FFB_8B6A_1200;

    private const ulong RemoveGrantedOwner = 0x7FFB_8B68_DC90;

    private const ulong Request = 0xBE_4D37_7540;

    private const ulong Resource = 0xBE_4D37_74C0;

    private const ulong Transaction = 0x1EA_24E0_B070;

    private const ulong Owner = 0x1EA_36D9_C900;

    private const ulong NewOwner = 0x1EA_36D9_C880;

    private const ulong OwnerSize = 0x40;

    private const ulong Lock = 0x1EA_36D8_2B00;

    private const ulong LockSize = 0x80;

    private const uint Thread = 31092;

    private static EngineLayout.TransactionLockLayout Layout => EngineLayout.Latest.TransactionLock!;

    private static ulong RequestTransaction => Request + (ulong)Layout.TransactionField.Offset;

    private static ulong LastLockOwner => Transaction + (ulong)Layout.LastLockOwnerField.Offset;

    private static ulong GrantedOwner => Lock + (ulong)Layout.GrantedOwnerField.Offset;

    [Fact]
    public void Only_The_Functions_Adding_Or_Releasing_Transaction_Locks_Are_Hooked_At_Their_Entry_And_Return()
        => Assert.Equal([new TraceHookFunction(RemoveGrantedOwner, TraceHookEvents.Entry | TraceHookEvents.Return),
                         new TraceHookFunction(LockInternal, TraceHookEvents.Entry | TraceHookEvents.Return)],
                        Create().Functions.OrderBy(f => f.Address));

    [Fact]
    public void A_Lock_Owner_Added_To_The_End_Of_The_Transaction_Is_Handed_Out_From_The_Start_Of_The_Call_At_Its_Size()
    {
        var hook = Create();

        var replay = Replay(Owner);

        hook.OnEntry(Call(10), replay);

        replay.Write(LastLockOwner, GetTransactionLink(NewOwner));

        hook.OnReturn(Call(12), replay);

        Assert.Equal([new MemoryBlock(NewOwner, OwnerSize, Thread, At(10), TracePosition.Unknown)], hook.GetOwners());
    }

    [Fact]
    public void A_Lock_Whose_Only_Granted_Owner_Is_The_Added_Owner_Is_Handed_Out_From_The_Start_Of_The_Call_At_Its_Size()
    {
        var hook = Create();

        var replay = Replay(Owner);

        hook.OnEntry(Call(10), replay);

        replay.Write(LastLockOwner, GetTransactionLink(NewOwner)).Write(GetOwnerLock(NewOwner), Lock).Write(GrantedOwner, NewOwner);

        hook.OnReturn(Call(12), replay);

        Assert.Equal([new MemoryBlock(Lock, LockSize, Thread, At(10), TracePosition.Unknown)], hook.GetLocks());
    }

    [Fact]
    public void A_Lock_Already_Granted_To_Another_Owner_Is_Not_Handed_Out_With_The_Added_Owner()
    {
        var hook = Create();

        var replay = Replay(Owner);

        hook.OnEntry(Call(10), replay);

        replay.Write(LastLockOwner, GetTransactionLink(NewOwner)).Write(GetOwnerLock(NewOwner), Lock).Write(GrantedOwner, Owner);

        hook.OnReturn(Call(12), replay);

        Assert.Equal([NewOwner], hook.GetOwners().Select(b => b.Address));

        Assert.Empty(hook.GetLocks());
    }

    [Fact]
    public void A_Call_That_Leaves_The_End_Of_The_Transaction_As_It_Was_Hands_Out_Nothing()
    {
        var hook = Create();

        var replay = Replay(Owner);

        hook.OnEntry(Call(10), replay);

        hook.OnReturn(Call(12), replay);

        Assert.Empty(hook.GetOwners());
    }

    [Fact]
    public void A_Transaction_Whose_List_End_Is_Unknown_At_The_Call_Hands_Out_The_Owner_At_Its_End_On_Return()
    {
        var hook = Create();

        var replay = new FakeTraceReplay().Write(RequestTransaction, Transaction);

        hook.OnEntry(Call(10), replay);

        replay.Write(LastLockOwner, GetTransactionLink(NewOwner));

        hook.OnReturn(Call(12), replay);

        Assert.Equal([NewOwner], hook.GetOwners().Select(b => b.Address));
    }

    [Fact]
    public void A_Released_Lock_Owner_Ends_Where_The_Release_Returns()
    {
        var hook = HandOutOwnerAndLock(grantedOwner: NewOwner);

        hook.OnEntry(Release(20, NewOwner), Replay(NewOwner));

        hook.OnReturn(Release(22, NewOwner), Replay(NewOwner));

        Assert.Equal([new MemoryBlock(NewOwner, OwnerSize, Thread, At(10), At(22))], hook.GetOwners());
    }

    [Fact]
    public void A_Lock_With_No_Granted_Owner_Left_Ends_Where_The_Release_Of_Its_Owner_Returns()
    {
        var hook = HandOutOwnerAndLock(grantedOwner: NewOwner);

        var replay = Replay(NewOwner).Write(GetOwnerLock(NewOwner), Lock).Write(GrantedOwner, NewOwner);

        hook.OnEntry(Release(20, NewOwner), replay);

        replay.Write(GrantedOwner, 0UL);

        hook.OnReturn(Release(22, NewOwner), replay);

        Assert.Equal([new MemoryBlock(Lock, LockSize, Thread, At(10), At(22))], hook.GetLocks());
    }

    [Fact]
    public void A_Lock_Still_Granted_To_Another_Owner_Stays_When_One_Of_Its_Owners_Is_Released()
    {
        var hook = HandOutOwnerAndLock(grantedOwner: NewOwner);

        var replay = Replay(NewOwner).Write(GetOwnerLock(NewOwner), Lock).Write(GrantedOwner, NewOwner);

        hook.OnEntry(Release(20, NewOwner), replay);

        replay.Write(GrantedOwner, Owner);

        hook.OnReturn(Release(22, NewOwner), replay);

        Assert.Equal((At(22), TracePosition.Unknown), (hook.GetOwners().Single().ToPosition, hook.GetLocks().Single().ToPosition));
    }

    private static TransactionLockHook HandOutOwnerAndLock(ulong grantedOwner)
    {
        var hook = Create();

        var replay = Replay(Owner);

        hook.OnEntry(Call(10), replay);

        replay.Write(LastLockOwner, GetTransactionLink(NewOwner)).Write(GetOwnerLock(NewOwner), Lock).Write(GrantedOwner, grantedOwner);

        hook.OnReturn(Call(12), replay);

        return hook;
    }

    private static TransactionLockHook Create()
        => new(new AddressTable<PoolFunction>(new Dictionary<ulong, PoolFunction>
               {
                   [LockInternal] = new("lck_lockInternal<0>", "LockOwner", PoolAddressSource.TransactionLock),
                   [RemoveGrantedOwner] = new("LockOwner::RemoveGrantedLockOwner", "LockOwner", PoolAddressSource.LockRelease),
                   [OwnerBlocks] = new("LockManager::GetLockOwnerBlocks", "LockOwner")
               }),
               type => type == Layout.LockClassName ? (int)LockSize : (int)OwnerSize);

    private static FakeTraceReplay Replay(ulong lastOwner)
        => new FakeTraceReplay().Write(RequestTransaction, Transaction).Write(LastLockOwner, GetTransactionLink(lastOwner));

    private static ulong GetTransactionLink(ulong owner) => owner + (ulong)Layout.NextTransactionLockField.Offset;

    private static ulong GetOwnerLock(ulong owner) => owner + (ulong)Layout.LockField.Offset;

    private static TraceHookCall Call(ulong sequence)
        => new()
        {
            FunctionAddress = LockInternal,
            CallId = 3,
            Thread = Thread,
            Position = At(sequence),
            Arguments = new[] { Request, Resource, 0ul, 0ul }
        };

    private static TraceHookCall Release(ulong sequence, ulong owner)
        => new()
        {
            FunctionAddress = RemoveGrantedOwner,
            CallId = 4,
            Thread = Thread,
            Position = At(sequence),
            Arguments = new[] { owner, 0ul }
        };
}
