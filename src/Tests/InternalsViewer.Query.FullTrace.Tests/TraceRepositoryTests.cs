using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Capture;
using InternalsViewer.Query.FullTrace.Memory.History.Capture.StackObjects;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Tests.Memory.History;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests;

[Trait("Category", "Unit")]
public class TraceRepositoryTests
{
    private const ulong Block = 0x1F4_0000_1000;

    private const ulong Instructions = 0x1F4_0000_2000;

    private const ulong StackObject = 0x55_47EF_B300;

    private const ulong Vtable = 0x7FF9_8A1B_0000;

    private const ulong OtherVtable = 0x7FF9_8A1B_0100;

    [Fact]
    public void A_Block_Takes_Its_Vtable_Class_From_The_Map_Over_Its_Constructor_Class()
    {
        var trace = Trace(Heap([(25, Block, [1])]), [Constructed(Block, 5, "TestRowset") with { VtableClassName = "TestWorkTableRowset" }]);

        Assert.Equal("TestWorkTableRowset", trace.Repository.GetBlockClass(GetBlock(trace, Block)));
    }

    [Fact]
    public void A_Block_Without_A_Vtable_Class_In_The_Map_Takes_Its_Constructor_Class()
    {
        var trace = Trace(Heap([(25, Block, BitConverter.GetBytes(Vtable))]), [Constructed(Block, 5, "TestRowset")]);

        Assert.Equal("TestRowset", trace.Repository.GetBlockClass(GetBlock(trace, Block)));
    }

    [Fact]
    public void A_Block_The_Map_Does_Not_Name_Takes_The_Class_Of_Its_Vtable()
    {
        var trace = Trace(Heap([(25, Block, BitConverter.GetBytes(Vtable))]), []);

        Assert.Equal("HeapRowScanner", trace.Repository.GetBlockClass(GetBlock(trace, Block)));
    }

    [Fact]
    public void A_Stack_Object_Is_Named_By_The_Map()
    {
        var trace = Trace(Stack(), [Constructed(StackObject, 6, "TestStackObject")]);

        Assert.Equal("TestStackObject", trace.Repository.GetBlockClass(GetBlock(trace, StackObject)));
    }

    [Fact]
    public void A_Stack_Object_The_Map_Does_Not_Name_Is_Not_Named_By_Its_Vtable()
    {
        var trace = Trace(Stack(), []);

        Assert.Null(trace.Repository.GetBlockClass(GetBlock(trace, StackObject)));
    }

    [Fact]
    public void An_Object_Known_Only_By_Its_Vtable_Declares_The_Types_Of_The_Blocks_It_Points_At()
    {
        var trace = Trace(Program([1]), []) with { VtableClasses = new Dictionary<ulong, string> { [Vtable] = "CEsComp" } };

        Assert.Equal("CXCodeInst", trace.Repository.GetDeclaredType(GetBlock(trace, Instructions)));
    }

    [Fact]
    public void A_Block_Whose_Vtable_Names_A_Class_Keeps_It_Over_The_Type_A_Pointer_Declares()
    {
        var trace = Trace(Program(BitConverter.GetBytes(OtherVtable)), []) with
        {
            VtableClasses = new Dictionary<ulong, string> { [Vtable] = "CEsComp", [OtherVtable] = "CValComp" }
        };

        Assert.Null(trace.Repository.GetDeclaredType(GetBlock(trace, Instructions)));
    }

    private static TraceResult Trace(MemoryHistoryStore store, AddressEntry[] entries)
        => new(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], [])))
        {
            MemoryHistory = store,
            AddressMap = AddressMap.Build(entries, _ => null),
            VtableClasses = new Dictionary<ulong, string> { [Vtable] = "HeapRowScanner" }
        };

    private static MemoryHistoryStore Heap((ulong Sequence, ulong Address, byte[] Bytes)[] writes)
        => MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Block, 0x400, from: 2)], writes);

    private static MemoryHistoryStore Program(byte[] instructions)
    {
        MemoryBlock[] blocks = [MemoryHistoryStoreHelper.Block(Block, 0x80), MemoryHistoryStoreHelper.Block(Instructions, 0x60)];

        return MemoryHistoryStoreHelper.Build(blocks,
                                              [(2, Block, BitConverter.GetBytes(Vtable)),
                                               (2, Block + 0x18, BitConverter.GetBytes(Instructions)),
                                               (2, Instructions, instructions)])
                                       .WithLayout(EngineLayout.Latest);
    }

    private static MemoryHistoryStore Stack()
    {
        var stack = new StackSnapshotResult([new StackObject(StackObject, 8, 9, 6, At(5), At(50))],
                                            [new DataChunk<StackSnapshotRun>([new(0, At(6), 0, 0, 8)], BitConverter.GetBytes(Vtable))],
                                            1);

        return MemoryHistoryStoreHelper.Build([], [], stack: stack);
    }

    private static int GetBlock(TraceResult trace, ulong address) => MemoryHistoryStoreHelper.GetBlock(trace.MemoryHistory, address);

    private static AddressEntry Constructed(ulong address, ulong call, string className)
        => new(address, call, 0, 0, At(call), TracePosition.Unknown, -1, 7, AddressMapOperation.Constructed, className);
}
