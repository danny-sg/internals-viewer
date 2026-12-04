using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Mcp.Tools.Queries;
using InternalsViewer.Query.Export;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using ModelContextProtocol;
using static InternalsViewer.Mcp.Tests.TestRuns;

namespace InternalsViewer.Mcp.Tests.Tools.Queries;

[Trait("Category", "Unit")]
public class MemoryToolsTests
{
    [Fact]
    public async Task Memory_Lists_Each_Thread_And_The_Peak_In_Use()
    {
        var (resolver, _) = CreateResolver(Create());

        var text = await new MemoryTools(resolver).Memory();

        Assert.Contains("Thread  Allocations  Allocated  Freed", text);
        Assert.Contains("100 B", text);
        Assert.Contains("in use: peak 100 B", text);
        Assert.DoesNotContain("memory map", text);
    }

    [Fact]
    public async Task Memory_Needs_A_Full_Trace()
    {
        var (resolver, _) = CreateResolver(Create(withTrace: false));

        await Assert.ThrowsAsync<McpException>(() => new MemoryTools(resolver).Memory());
    }

    [Fact]
    public async Task Memory_Map_Reports_When_There_Is_None()
    {
        var (resolver, _) = CreateResolver(Create());

        Assert.Equal("no memory map in the trace", await new MemoryTools(resolver).AddressMap());
    }

    [Fact]
    public async Task Memory_Map_Groups_By_Class_And_Lists_The_Matching_Entries()
    {
        var (resolver, _) = CreateResolver(WithAddressMap(Create()));

        var text = await new MemoryTools(resolver).AddressMap(grep: "CQScanRowsetNew");

        Assert.Contains("memory map: 2 entries; Allocated 1, Constructed 1", text);
        Assert.Contains("Class or site", text);
        Assert.Contains("CQScanRowsetNew", text);
        Assert.Contains("2 entries matching:", text);
        Assert.Contains("0xA 100 B Allocated CQScanRowsetNew sqlmin!CQScanRowsetNew::GetRow from MEMOBJ_EXECUTE thread 7 "
                        + "16:0 to 1F:0 owner 0x0 in sqlmin!CQScanRowsetNew::GetRow", text);
        Assert.Contains("0xA 100 B Constructed CQScanRowsetNew", text);
    }

    [Fact]
    public async Task Memory_Map_Lists_The_Entries_Of_One_Address_Grouped_By_Operation()
    {
        var (resolver, _) = CreateResolver(WithAddressMap(Create()));

        var text = await new MemoryTools(resolver).AddressMap(address: "0xA", by: "operation");

        Assert.Matches(@"Operation\s+Entries\s+Blocks\s+Bytes", text);
        Assert.Matches(@"Allocated\s+1\s+1\s+100 B", text);
        Assert.Matches(@"Constructed\s+1\s+1\s+100 B", text);
        Assert.Contains("2 entries matching:", text);
    }

    [Fact]
    public async Task Memory_Map_Groups_By_The_Memory_Object_An_Allocation_Came_From()
    {
        var (resolver, _) = CreateResolver(WithAddressMap(Create()));

        var text = await new MemoryTools(resolver).AddressMap(by: "memoryobject", grep: "MEMOBJ_EXECUTE");

        Assert.Matches(@"Memory object\s+Entries\s+Blocks\s+Bytes", text);
        Assert.Matches(@"MEMOBJ_EXECUTE\s+2\s+1\s+200 B", text);
        Assert.Contains("2 entries matching:", text);
    }

    [Fact]
    public async Task Memory_Map_Rejects_An_Unknown_Grouping()
    {
        var (resolver, _) = CreateResolver(WithAddressMap(Create()));

        await Assert.ThrowsAsync<McpException>(() => new MemoryTools(resolver).AddressMap(by: "thread"));
    }

    [Fact]
    public async Task Memory_Includes_The_Memory_Map_Summary_When_There_Is_One()
    {
        var (resolver, _) = CreateResolver(WithAddressMap(Create()));

        var text = await new MemoryTools(resolver).Memory();

        Assert.Contains("in use: peak 100 B", text);
        Assert.Contains("memory map: 2 entries", text);
    }

    [Fact]
    public async Task Memory_History_Reports_When_There_Is_None()
    {
        var (resolver, _) = CreateResolver(Create());

        Assert.Equal("no memory history in the trace", await new MemoryTools(resolver).MemoryHistory());
    }

    [Fact]
    public async Task Memory_History_Lists_The_Blocks()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create()));

        var text = await new MemoryTools(resolver).MemoryHistory();

        Assert.Contains("memory history: 1 watched blocks, 2 writes", text);
        Assert.Contains("1 blocks selected", text);
        Assert.Contains("#  Address  Size  Type      Iterator  Thread  From  To    Writes  Reads  Allocated in", text);
        Assert.Contains("0  0xA      16    iterator  0x9000    7       16:0  1F:0  2       0      sqlmin!CQScanRowsetNew::GetRow", text);
        Assert.DoesNotContain("block 0", text);
    }

    [Fact]
    public async Task Memory_History_Counts_The_Calls_That_Read_Each_Block()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create(), isRead: true));

        var tools = new MemoryTools(resolver);

        var text = await tools.MemoryHistory();

        Assert.Contains("memory history: 1 watched blocks, 2 writes, 3 reads by call", text);
        Assert.Contains("0  0xA      16    iterator  0x9000    7       16:0  1F:0  2       3      sqlmin!CQScanRowsetNew::GetRow", text);
        Assert.Contains("1 blocks selected", await tools.MemoryHistory(sort: "reads"));

        await Assert.ThrowsAsync<McpException>(() => tools.MemoryHistory(sort: "calls"));
    }

    [Fact]
    public async Task Memory_History_Shows_The_Reads_Of_One_Block()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create(), isRead: true));

        var text = await new MemoryTools(resolver).MemoryHistory(block: 0, reads: true);

        Assert.Contains("block 0 0xA size 16: 2 writes by 1 functions, read in 3 calls by 2 functions", text);
        Assert.Contains("readers (calls): sqlmin!CQScanRowsetNew::GetRow x2, sqlmin!CQueryScan::GetRow x1", text);
        Assert.Contains("most read ranges (offset/length): +0x0/12 x1, +0x8/4 x1, +0x0/8 x1", text);
        Assert.Contains("18:0 +0x0/12 x3 by sqlmin!CQScanRowsetNew::GetRow call", text);
        Assert.Contains("20:0 +0x8/4 x1 by sqlmin!CQScanRowsetNew::GetRow call", text);
        Assert.Contains("28:0 +0x0/8 x2 by sqlmin!CQueryScan::GetRow call", text);
        Assert.DoesNotContain("Initialised", text);
    }

    [Fact]
    public async Task Memory_History_Keeps_The_Reads_Covering_One_Field()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create(), isRead: true));

        var text = await new MemoryTools(resolver).MemoryHistory(block: 0, reads: true, field: "0xA");

        Assert.Contains("18:0 +0x0/12 x3", text);
        Assert.Contains("20:0 +0x8/4 x1", text);
        Assert.DoesNotContain("28:0 +0x0/8", text);
    }

    [Fact]
    public async Task Memory_History_Filters_The_Blocks()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create()));

        var tools = new MemoryTools(resolver);

        Assert.Contains("0 blocks selected", await tools.MemoryHistory(blockType: "inline"));
        Assert.Contains("1 blocks selected", await tools.MemoryHistory(blockType: "iterator", iterator: "0x9000"));
        Assert.Contains("1 blocks selected", await tools.MemoryHistory(address: "0x12"));
        Assert.Contains("0 blocks selected", await tools.MemoryHistory(address: "0x1A"));
        Assert.Contains("1 blocks selected", await tools.MemoryHistory(allocatedIn: "CQScanRowsetNew::"));
        Assert.Contains("0 blocks selected", await tools.MemoryHistory(allocatedIn: "CBpBatch::"));

        await Assert.ThrowsAsync<McpException>(() => tools.MemoryHistory(blockType: "batch"));
    }

    [Fact]
    public async Task Memory_History_Shows_The_Writes_Of_One_Block()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create()));

        var text = await new MemoryTools(resolver).MemoryHistory(block: 0);

        Assert.Contains("block 0 0xA size 16: 2 writes by 1 functions", text);
        Assert.Contains("writers: sqlmin!CQScanRowsetNew::GetRow x2", text);
        Assert.Contains("most written fields (offset/length): +0x0/8 x1, +0x8/4 x1", text);
        Assert.Contains("16:1 +0x0 Initialised 0807060504030201 (= 0x102030405060708) by sqlmin!CQScanRowsetNew::GetRow call -1", text);
        Assert.Contains("17:0 +0x8 Changed 2a000000 (= 0x2A) by sqlmin!CQScanRowsetNew::GetRow call -1", text);
    }

    [Fact]
    public async Task Memory_History_Follows_One_Field()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create()));

        var text = await new MemoryTools(resolver).MemoryHistory(block: 0, field: "0x8");

        Assert.DoesNotContain("Initialised", text);
        Assert.Contains("17:0 +0x8 Changed 2a000000", text);
    }

    [Fact]
    public async Task Memory_History_Rejects_An_Unknown_Block()
    {
        var (resolver, _) = CreateResolver(WithMemoryHistory(Create()));

        await Assert.ThrowsAsync<McpException>(() => new MemoryTools(resolver).MemoryHistory(block: 3));
    }

    private static QueryExportContent WithAddressMap(QueryExportContent run)
        => WithTrace(run, t => t with
        {
            AddressMap = AddressMap.Build(
            [
                new AddressEntry(0xA, 0, 1, 0, At(0x16), At(0x1F), 1, 7, AddressMapOperation.Allocated, "CQScanRowsetNew", 100, "sqlmin!CQScanRowsetNew::GetRow",
                                 "MEMOBJ_EXECUTE"),
                new AddressEntry(0xA, 0, 1, 0, At(0x17), At(0x1F), 1, 7, AddressMapOperation.Constructed, "CQScanRowsetNew")
            ], t.Store.Timeline.GetNode)
        });

    private static QueryExportContent WithMemoryHistory(QueryExportContent run, bool isRead = false)
    {
        var timeline = run.ExtraOf<TraceResult>()!.Store.Timeline;

        MemoryHistoryBlock[] blocks = [new MemoryHistoryBlock(Scan, 0xA, 16, true, false, 7, 1, At(0x16), At(0x1F), 22, 31, 0, 2)];

        MemoryHistoryAccessEntry[] writes =
        [
            new(At(0x16, 1), timeline.GetInnermostSpanId(7, At(0x16, 1)), 0, 8, 1, MemoryHistoryAccessType.Initialised),
            new(At(0x17), timeline.GetInnermostSpanId(7, At(0x17)), 8, 4, 1, MemoryHistoryAccessType.Changed)
        ];

        MemoryHistoryAccessEntry[] reads = isRead
            ?
            [
                new(At(0x18), timeline.GetInnermostSpanId(7, At(0x18)), 0, 12, 3, MemoryHistoryAccessType.Read),
                new(At(0x20), timeline.GetInnermostSpanId(7, At(0x20)), 8, 4, 1, MemoryHistoryAccessType.Read),
                new(At(0x28), timeline.GetInnermostSpanId(7, At(0x28)), 0, 8, 2, MemoryHistoryAccessType.Read)
            ]
            : [];

        byte[] data = [0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01, 0x2A, 0x00, 0x00, 0x00];

        var history = new MemoryHistoryStore(blocks,
                                             MemoryHistoryAccessTable.Build(writes, data, MemoryHistoryStore.WriteCacheSlots),
                                             new Dictionary<int, ulong> { [1] = Scan },
                                             timeline,
                                             MemoryHistoryAccessTable.Build(reads, [], MemoryHistoryStore.ReadCacheSlots),
                                             [0, reads.Length]);

        return WithTrace(run, t => t with { MemoryHistory = history });
    }

    private static QueryExportContent WithTrace(QueryExportContent run, Func<TraceResult, TraceResult> change)
        => run with { Extras = [change(run.ExtraOf<TraceResult>()!)] };
}
