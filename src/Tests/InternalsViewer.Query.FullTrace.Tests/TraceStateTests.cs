using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Search;
using InternalsViewer.Query.FullTrace.Tests.Memory.History;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests;

[Trait("Category", "Unit")]
public class TraceStateTests
{
    private const ulong Address = 0x1000;

    private const ulong ArrayAddress = Address + 0x10;

    private const ulong Scanner = Address + 0x330;

    private const ulong Row = Address + 0x2F0;

    private const ulong Vtable = 0x7FF9_8A1B_0000;

    private const ulong OtherVtable = 0x7FF9_8A1B_0100;

    private const int LargeBlockSize = 0x10000;

    [Fact]
    public void Memory_Is_Read_As_It_Was_At_The_Position()
    {
        var trace = Trace([(2, Address, BitConverter.GetBytes(0x1111UL)), (5, Address, BitConverter.GetBytes(0x2222UL))]);

        Assert.Equal((0x1111UL, 0x2222UL), (Read(trace.Repository.At(At(3))), Read(trace.Repository.At(At(6)))));
    }

    [Fact]
    public void A_Structure_Is_Read_From_The_State_At_Its_Position()
    {
        var trace = Trace([(2, Address, BitConverter.GetBytes(0x3333UL))]);

        Assert.Equal(new Probe(Address, At(4), 0x3333), trace.Repository.At(At(4)).GetStructure<Probe>(Address));
    }

    [Fact]
    public void An_Array_Runs_From_Its_Address_To_The_End_Of_Its_Block()
    {
        var trace = Trace([(2, ArrayAddress, [.. BitConverter.GetBytes(7UL), .. BitConverter.GetBytes(8UL)])]);

        Assert.Equal([7UL, 8UL], trace.Repository.At(At(4)).GetArray(ArrayAddress, 64));
    }

    [Fact]
    public void An_Array_Stops_At_Its_Maximum_Count()
    {
        var trace = Trace([(2, ArrayAddress, [.. BitConverter.GetBytes(7UL), .. BitConverter.GetBytes(8UL)])]);

        Assert.Equal([7UL], trace.Repository.At(At(4)).GetArray(ArrayAddress, 1));
    }

    [Fact]
    public void An_Array_Outside_Every_Block_Is_Not_Read()
    {
        var state = Trace([(2, ArrayAddress, BitConverter.GetBytes(7UL))]).Repository.At(At(4));

        Assert.Null(state.GetArray(0, 64));

        Assert.Null(state.GetArray(Address + 0x1000, 64));
    }

    [Fact]
    public void A_Class_Is_The_Vtable_Class_Over_The_Constructor_Class()
    {
        var map = AddressMap.Build([Constructed(Address, 5, "TestRowset") with { VtableClassName = "TestWorkTableRowset" }], _ => null);

        var trace = Trace(Objects([])) with { AddressMap = map };

        Assert.Equal("TestWorkTableRowset", trace.Repository.At(At(40)).GetClass(Address));
    }

    [Fact]
    public void An_Address_Without_A_Mapped_Class_Is_Named_By_Its_Vtable()
    {
        var trace = Trace(Objects([(25, Address, BitConverter.GetBytes(Vtable))])) with
        {
            VtableClasses = new Dictionary<ulong, string> { [Vtable] = "HeapRowScanner" }
        };

        Assert.Equal("HeapRowScanner", trace.Repository.At(At(40)).GetClass(Address));
    }

    [Fact]
    public void A_Vtable_Names_The_Class_In_Place_At_The_Position()
    {
        var trace = Trace(Objects([(25, Address, BitConverter.GetBytes(Vtable)), (35, Address, BitConverter.GetBytes(OtherVtable))])) with
        {
            VtableClasses = new Dictionary<ulong, string> { [Vtable] = "TestRowset", [OtherVtable] = "TestWorkTableRowset" }
        };

        Assert.Equal(("TestRowset", "TestWorkTableRowset"), (trace.Repository.At(At(30)).GetClass(Address), trace.Repository.At(At(40)).GetClass(Address)));
    }

    [Fact]
    public void An_Address_Without_A_Known_Vtable_Has_No_Class()
    {
        var trace = Trace(Objects([(25, Address, BitConverter.GetBytes(Vtable))]));

        Assert.Null(trace.Repository.At(At(40)).GetClass(Address));
    }

    [Fact]
    public void An_Object_Inside_A_Block_Is_Not_Named_By_A_Label_Left_At_Its_Address_Before_The_Block_Was_Allocated()
    {
        var map = AddressMap.Build([Constructed(Scanner, 5, "CPvrBitSet"), Constructed(Row, 30, "HeapRowObject")], _ => null);

        var trace = Trace(Objects([(25, Scanner, BitConverter.GetBytes(Vtable))])) with
        {
            AddressMap = map,
            VtableClasses = new Dictionary<ulong, string> { [Vtable] = "HeapRowScanner" }
        };

        var state = trace.Repository.At(At(40));

        Assert.Equal(("HeapRowScanner", "HeapRowObject"), (state.GetClass(Scanner), state.GetClass(Row)));
    }

    [Fact]
    public void An_Object_With_A_Vtable_Shared_By_Several_Classes_Takes_The_Known_Class_The_Others_Derive_From()
    {
        var layout = EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nBase|TestWorkTableRowset|TestRowset"
                                                              + "\nTestRowset|Row Count|0x08|4|Number||\n"));

        var trace = Trace(Objects([(25, Address, BitConverter.GetBytes(Vtable))]).WithLayout(layout)) with
        {
            SharedVtables = new Dictionary<ulong, string[]> { [Vtable] = ["TestRemappedRowset", "TestWorkTableRowset", "TestRowset"] }
        };

        Assert.Equal("TestRowset", trace.Repository.At(At(40)).GetClass(Address));
    }

    [Fact]
    public void An_Interface_Is_Named_By_The_Vtable_In_Place_At_The_Position()
    {
        var trace = WithInterfaces(Objects([(25, Address, BitConverter.GetBytes(Vtable)),
                                            (35, Address, BitConverter.GetBytes(OtherVtable))]));

        Assert.Equal((null, "IRowset", "IAccessor", null),
                     (trace.Repository.At(At(22)).GetInterfaceName(Address),
                      trace.Repository.At(At(30)).GetInterfaceName(Address),
                      trace.Repository.At(At(40)).GetInterfaceName(Address),
                      trace.Repository.At(At(40)).GetInterfaceName(Address + 8)));
    }

    [Fact]
    public void Naming_The_Interfaces_Of_A_Block_Reads_The_Block_Once()
    {
        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Address, LargeBlockSize)],
                                                   [(25, Address, BitConverter.GetBytes(Vtable))]);

        var state = WithInterfaces(store).Repository.At(At(40));

        Assert.True(AllocationHelper.GetAllocatedBytes(() => state.GetInterfaceName(Address)) < LargeBlockSize);
    }

    private static TraceResult WithInterfaces(MemoryHistoryStore store)
    {
        var symbols = new SymbolTable.Builder();

        symbols.Add(0x100, false, "TestRowset::`vftable'", string.Empty, "??_7TestRowset@@6BIRowset@@@");

        symbols.Add(0x200, false, "TestRowset::`vftable'", string.Empty, "??_7TestRowset@@6BIAccessor@@@");

        return Trace(store) with { ModuleSymbols = new ModuleSymbolIndex([("sqlmin", Vtable - 0x100, symbols.Build())]) };
    }

    private static TraceResult Trace((ulong Sequence, ulong Address, byte[] Bytes)[] writes)
        => Trace(MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Address, 0x20)], writes));

    private static TraceResult Trace(MemoryHistoryStore store)
        => new(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], []))) { MemoryHistory = store };

    private static MemoryHistoryStore Objects((ulong Sequence, ulong Address, byte[] Bytes)[] writes)
        => MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Address, 0x400, from: 20)], writes);

    private static AddressEntry Constructed(ulong address, ulong call, string className)
        => new(address, call, 0, 0, At(call), TracePosition.Unknown, -1, 7, AddressMapOperation.Constructed, className);

    private static ulong Read(TraceState state)
    {
        Assert.True(state.TryRead(Address, out ulong value));

        return value;
    }

    private sealed record Probe(ulong Address, TracePosition Position, ulong Value) : ITraceStructure<Probe>
    {
        public static Probe? Read(TraceState state, ulong address)
            => state.TryRead(address, out ulong value) ? new Probe(address, state.Position, value) : null;
    }
}
