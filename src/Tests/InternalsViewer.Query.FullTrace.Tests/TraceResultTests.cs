using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Tests.Memory.History;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests;

[Trait("Category", "Unit")]
public class TraceResultTests
{
    private const ulong Block = 0x1000;

    private const ulong Scanner = Block + 0x330;

    private const ulong Row = Block + 0x2F0;

    private const ulong Vtable = 0x7FF9_8A1B_0000;

    [Fact]
    public void An_Object_Inside_A_Block_Is_Not_Named_By_A_Label_Left_At_Its_Address_Before_The_Block_Was_Allocated()
    {
        var map = AddressMap.Build([Constructed(Scanner, 5, "CPvrBitSet"), Constructed(Row, 30, "HeapRowObject")], _ => null);

        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Block, 0x400, from: 20)],
                                                   [(25, Scanner, BitConverter.GetBytes(Vtable))]);

        var trace = new TraceResult(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], [])))
        {
            AddressMap = map,
            MemoryHistory = store,
            VtableClasses = new Dictionary<ulong, string> { [Vtable] = "HeapRowScanner" }
        };

        Assert.Equal(("HeapRowScanner", "HeapRowObject"), (trace.GetObjectClass(Scanner, At(40)), trace.GetObjectClass(Row, At(40))));
    }

    [Fact]
    public void An_Object_With_A_Vtable_Shared_By_Several_Classes_Takes_The_Known_Class_The_Others_Derive_From()
    {
        var layout = EngineLayoutReader.Read("Test",
                                             new StringReader(DefinitionFile.ReadText(DefinitionFile.GetFileName("Layout", "17_0_0_0"))
                                                              + "\nBase|TestWorkTableRowset|TestRowset"
                                                              + "\nTestRowset|Row Count|0x08|4|Number||\n"));

        var store = MemoryHistoryStoreHelper.Build([MemoryHistoryStoreHelper.Block(Block, 0x400, from: 20)],
                                                   [(25, Block, BitConverter.GetBytes(Vtable))])
                                            .WithLayout(layout);

        var trace = new TraceResult(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], [])))
        {
            MemoryHistory = store,
            SharedVtables = new Dictionary<ulong, string[]> { [Vtable] = ["TestRemappedRowset", "TestWorkTableRowset", "TestRowset"] }
        };

        Assert.Equal("TestRowset", trace.GetObjectClass(Block, At(40)));
    }

    private static AddressEntry Constructed(ulong address, ulong call, string className)
        => new(address, call, 0, 0, At(call), TracePosition.Unknown, -1, 7, AddressMapOperation.Constructed, className);
}
