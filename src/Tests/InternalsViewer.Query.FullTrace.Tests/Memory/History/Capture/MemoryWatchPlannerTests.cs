using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Capture;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Replay.Native;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.History.Capture;

[Trait("Category", "Unit")]
public class MemoryWatchPlannerTests
{
    private const ulong HandOut = 0x7FFD_51B0_14E0;

    private const ulong Allocator = 0x7FFD_4DC0_1000;

    private const ulong InnerAllocator = 0x7FFD_4DC0_2000;

    private const ulong Owner = 0x2A7_3270_C7C0;

    private const ulong OtherOwner = 0x2A7_3270_C780;

    private const ulong OwnerSize = 0x40;

    private const uint Thread = 9;

    private const string LockOwner = "LockOwner";

    [Fact]
    public void A_Block_Handed_Out_From_A_Pool_Is_Watched_From_The_Call_At_The_Size_Of_Its_Type()
    {
        var store = Build([Call(10, Owner)]);

        var block = Assert.Single(MemoryWatchPlanner.GetAllocations(store, [], pools: GetPools(store))).Block;

        Assert.Equal((Owner, OwnerSize, At(10), TracePosition.Unknown),
                     (block.Address, block.Size, block.FromPosition, block.ToPosition));
    }

    [Fact]
    public void A_Pool_Block_Ends_Where_The_Pool_Hands_It_Out_Again()
    {
        var store = Build([Call(10, Owner), Call(20, OtherOwner), Call(30, Owner)]);

        var allocations = MemoryWatchPlanner.GetAllocations(store, [], pools: GetPools(store));

        Assert.Equal([(Owner, At(10), At(30)),
                      (OtherOwner, At(20), TracePosition.Unknown),
                      (Owner, At(30), TracePosition.Unknown)],
                     allocations.Select(a => (a.Block.Address, a.Block.FromPosition, a.Block.ToPosition)));
    }

    [Fact]
    public void A_Pool_Block_Released_Before_It_Is_Handed_Out_Again_Ends_At_Its_Release()
    {
        var store = Build([Call(10, Owner)]);

        List<MemoryBlock> pools = [new(Owner, OwnerSize, Thread, At(10), At(15)),
                                   new(Owner, OwnerSize, Thread, At(30), TracePosition.Unknown)];

        var allocations = MemoryWatchPlanner.GetAllocations(store, [], pools: pools);

        Assert.Equal([(At(10), At(15)), (At(30), TracePosition.Unknown)],
                     allocations.Select(a => (a.Block.FromPosition, a.Block.ToPosition)));
    }

    [Fact]
    public void A_Released_Pool_Block_The_Trace_Allocated_Keeps_Its_Allocation()
    {
        var store = Build([Call(10, Owner)], [Call(4, Owner, node: 1, size: OwnerSize)]);

        var function = new AllocationFunction(Allocator, AllocationOperation.AllocateArray, 0, -1, 1);

        List<MemoryBlock> pools = [new(Owner, OwnerSize, Thread, At(10), At(15))];

        var allocation = Assert.Single(MemoryWatchPlanner.GetAllocations(store, [function], pools: pools));

        Assert.Equal((At(6), TracePosition.Unknown), (allocation.Block.FromPosition, allocation.Block.ToPosition));
    }

    [Fact]
    public void A_Pool_Block_The_Trace_Allocated_Keeps_Its_Allocation()
    {
        var store = Build([Call(10, Owner)], [Call(4, Owner, node: 1, size: OwnerSize)]);

        var function = new AllocationFunction(Allocator, AllocationOperation.AllocateArray, 0, -1, 1);

        var allocation = Assert.Single(MemoryWatchPlanner.GetAllocations(store, [function], pools: GetPools(store)));

        Assert.Equal((Owner, At(6), true), (allocation.Block.Address, allocation.Block.FromPosition, allocation.IsArray));
    }

    [Fact]
    public void A_Block_An_Inner_Allocator_Returned_First_Is_An_Array_When_Operator_New_Array_Returns_It()
    {
        var tree = new CallTree();

        var outer = tree.AddCall(tree.Root, Resolved(Allocator, null, "operator new[]"), 1);

        var inner = tree.AddCall(outer, Resolved(InnerAllocator, "CMemThread<CMemObj>", "Alloc"), 1);

        var builder = new ReplayCallLog();

        builder.AddChunk(Allocator, 0, TraceCallRowHelper.Chunk(Allocation(4, 8, node: 0)), 1);

        builder.AddChunk(InnerAllocator, 0, TraceCallRowHelper.Chunk(Allocation(5, 7, node: 1)), 1);

        AllocationFunction[] functions = [new(Allocator, AllocationOperation.AllocateArray, 0, -1, 1),
                                          new(InnerAllocator, AllocationOperation.Allocate, 0, -1, 1)];

        var allocation = Assert.Single(MemoryWatchPlanner.GetAllocations(builder.Build([outer, inner]), functions));

        Assert.Equal((At(7), true), (allocation.Block.FromPosition, allocation.IsArray));
    }

    [Fact]
    public void A_Pool_Type_Without_A_Size_Is_Reported_And_Its_Blocks_Are_Not_Watched()
    {
        var store = Build([Call(10, Owner)]);

        var (handouts, typesWithoutSize) = MemoryWatchPlanner.GetPoolHandouts(store, Functions(), _ => 0);

        Assert.Empty(handouts);
        Assert.Equal([LockOwner], typesWithoutSize);
    }

    [Fact]
    public void Only_The_Functions_The_Pool_Table_Names_Hand_Out_Blocks()
    {
        var store = Build([Call(10, Owner)], [Call(4, OtherOwner, node: 1, size: OwnerSize)]);

        var handout = Assert.Single(MemoryWatchPlanner.GetPoolHandouts(store, Functions(), _ => (int)OwnerSize).Handouts);

        Assert.Equal((Owner, OwnerSize, Thread, At(10)), (handout.Address, handout.Size, handout.Thread, handout.FromPosition));
    }

    [Fact]
    public void A_Function_Handing_Out_Blocks_Into_A_Transaction_Lock_List_Is_Not_Read_From_Its_Return_Value()
    {
        var store = Build([Call(10, Owner)]);

        var (handouts, _) = MemoryWatchPlanner.GetPoolHandouts(store,
                                                               Functions(PoolAddressSource.TransactionLock),
                                                               _ => (int)OwnerSize);

        Assert.Empty(handouts);
    }

    private static List<MemoryBlock> GetPools(TraceCallStore store)
        => MemoryWatchPlanner.GetPoolHandouts(store, Functions(), _ => (int)OwnerSize).Handouts;

    private static AddressTable<PoolFunction> Functions(PoolAddressSource source = PoolAddressSource.Return)
        => new(new Dictionary<ulong, PoolFunction> { [HandOut] = new("LockManager::GetLockOwnerBlocks", LockOwner, source) });

    private static TraceCallStore Build(ulong[][] handOuts, ulong[][]? allocations = null)
    {
        var tree = new CallTree();

        var handOut = tree.AddCall(tree.Root, Resolved(HandOut, "LockManager", "GetLockOwnerBlocks"), handOuts.Length);

        var allocator = tree.AddCall(tree.Root, Resolved(Allocator, null, "operator new[]"), 1);

        var builder = new ReplayCallLog();

        builder.AddChunk(HandOut, 0, TraceCallRowHelper.Chunk(handOuts), handOuts.Length);

        if (allocations is not null)
        {
            builder.AddChunk(Allocator, 0, TraceCallRowHelper.Chunk(allocations), allocations.Length);
        }

        return builder.Build([handOut, allocator]);
    }

    private static ulong[] Call(ulong sequence, ulong returned, int node = 0, ulong size = 0)
        => TraceCallRowHelper.Row(sequence,
                                  flags: TraceCallColumnSet.ReturnedFlag | Thread,
                                  rcx: size,
                                  returnValue: returned,
                                  replayNodeIndex: node,
                                  endSequence: sequence + 2);

    private static ulong[] Allocation(ulong sequence, ulong endSequence, int node)
        => TraceCallRowHelper.Row(sequence,
                                  flags: TraceCallColumnSet.ReturnedFlag | Thread,
                                  rcx: OwnerSize,
                                  returnValue: Owner,
                                  replayNodeIndex: node,
                                  endSequence: endSequence);

    private static CallTreeFrame Resolved(ulong address, string? className, string methodName)
        => new()
        {
            Module = new("sqlmin"),
            Rva = (uint)address,
            Address = address,
            Function = new FrameFunction { ClassName = className, MethodName = methodName }
        };
}
