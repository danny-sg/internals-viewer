using System.Text.RegularExpressions;
using InternalsViewer.Mcp.Tools.Queries;
using InternalsViewer.Query;
using InternalsViewer.Query.Events;
using InternalsViewer.Query.Events.BatchMode;
using InternalsViewer.Query.Events.Latches;
using InternalsViewer.Query.Events.Locks;
using InternalsViewer.Query.Events.Waits;
using InternalsViewer.Query.Export;

namespace InternalsViewer.Mcp.Tests.Tools.Queries;

/// <summary>
/// The collapsers fold each End event into its Begin event and keep it reachable through FoldedFrom. The summary tools
/// must count that pair once.
/// </summary>
[Trait("Category", "Unit")]
public class FoldedEventToolsTests
{
    [Fact]
    public async Task Waits_Count_A_Folded_Wait_Once()
    {
        var end = new WaitEvent { Name = "wait_info", WaitType = WaitType.PAGEIOLATCH_SH, IsEnd = true, TimeUs = 2100, DurationUs = 2000 };

        var begin = new WaitEvent { Name = "wait_info", WaitType = WaitType.PAGEIOLATCH_SH, TimeUs = 100, DurationUs = 2000, FoldedFrom = end };

        var tools = Tools(begin);

        var text = await tools.Waits(list: true);

        var lines = Lines(text);

        Assert.Contains("PAGEIOLATCH_SH 1 2.000 2.000", lines);
        Assert.Single(lines, l => l.EndsWith("PAGEIOLATCH_SH") && l.Contains("+0."));
    }

    [Fact]
    public async Task Waits_Still_List_A_Folded_Wait_Under_Include_Children()
    {
        var end = new WaitEvent { Name = "wait_info", WaitType = WaitType.PAGEIOLATCH_SH, IsEnd = true, TimeUs = 2100, DurationUs = 2000 };

        var begin = new WaitEvent { Name = "wait_info", WaitType = WaitType.PAGEIOLATCH_SH, TimeUs = 100, DurationUs = 2000, FoldedFrom = end };

        var text = await Tools(begin).Events(includeChildren: true);

        Assert.Contains("2 events", text);
    }

    [Fact]
    public async Task Latches_Count_A_Folded_Acquire_And_Release_Once()
    {
        var page = new InternalsViewer.Internals.Engine.Address.PageAddress(1, 336);

        var release = new LatchEvent { Name = "latch_released", LatchMode = LatchMode.SH, PageAddress = page, TimeUs = 160 };

        var acquire = new LatchEvent
        {
            Name = "latch_acquired",
            LatchMode = LatchMode.SH,
            PageAddress = page,
            TimeUs = 150,
            DurationUs = 10,
            FoldedFrom = release
        };

        var text = await Tools(acquire).Latches();

        var lines = Lines(text);

        Assert.Contains(lines, l => l.EndsWith(" SH latch_acquired 1"));
        Assert.DoesNotContain(lines, l => l.Contains("latch_released"));
        Assert.Contains("1:336 1", lines);
    }

    [Fact]
    public async Task Locks_Count_A_Folded_Acquire_And_Release_Once()
    {
        var resource = new LockResource { ResourceType = LockResourceType.Object, Key = 1, ObjectId = 245575913 };

        var release = new LockEvent { Name = "lock_released", LockMode = LockMode.S, Resource = resource, TimeUs = 860 };

        var acquire = new LockEvent
        {
            Name = "Lock",
            LockMode = LockMode.S,
            Resource = resource,
            TimeUs = 60,
            DurationUs = 800,
            FoldedFrom = release
        };

        var text = await Tools(acquire).Locks(list: true);

        var lines = Lines(text);

        Assert.Contains(lines, l => l.StartsWith("Object S Lock") && l.EndsWith(" 1"));
        Assert.DoesNotContain(lines, l => l.Contains("lock_released"));
    }

    [Fact]
    public async Task Columnstore_List_A_Folded_Segment_Scan_Once()
    {
        var finish = new SegmentScanEvent { Name = "column_store_segment_scan_finished", NodeId = 1, ColumnId = 2, TimeUs = 500 };

        var start = new SegmentScanEvent
        {
            Name = "column_store_segment_scan_started",
            IsScanStart = true,
            NodeId = 1,
            ColumnId = 2,
            RowGroupId = 7,
            TimeUs = 100,
            DurationUs = 400,
            FoldedFrom = finish
        };

        var text = await Tools(start).Columnstore();

        var lines = Lines(text);

        var headerIndex = lines.FindIndex(l => l.StartsWith("Id Rowgroup"));

        Assert.True(headerIndex > 0);

        Assert.Single(lines.Skip(headerIndex + 1), l => Regex.IsMatch(l, @"^\d+ "));
    }

    private static EventTools Tools(params EngineEvent[] events)
    {
        var result = new QueryResult
        {
            SessionId = "QueryReplay_0123456789abcdef0123456789abcdef",
            IsSuccess = true,
            EngineEvents = [.. events],
            CropStartUs = 0,
            CropEndUs = 10000
        };

        var run = new QueryExportContent
        {
            ServerName = @".\SQL2025",
            DatabaseName = "Sales",
            SqlText = "SELECT 1",
            Messages = [],
            Result = result,
            Extras = []
        };

        return new EventTools(TestRuns.CreateResolver(run).Resolver);
    }

    private static List<string> Lines(string text)
        => [.. text.Split('\n').Select(l => Regex.Replace(l.Trim(), " {2,}", " "))];
}
