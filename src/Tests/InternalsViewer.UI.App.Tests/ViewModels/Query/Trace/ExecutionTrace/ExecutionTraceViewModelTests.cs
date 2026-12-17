using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.ExecutionTrace;

[Collection(SnapshotTreeConfigurationCollection.CollectionName)]
public class ExecutionTraceViewModelTests
{
    [Fact]
    public void Next_And_Previous_Row_Step_From_The_Playhead()
    {
        TracePoint[] rows = [Row(10), Row(20), Row(30)];

        Assert.Equal((Row(30), Row(10), Row(20), Row(10)),
                     (ExecutionTraceViewModel.GetRow(rows, At(20), true),
                      ExecutionTraceViewModel.GetRow(rows, At(20), false),
                      ExecutionTraceViewModel.GetRow(rows, At(15), true),
                      ExecutionTraceViewModel.GetRow(rows, At(15), false)));
    }

    [Fact]
    public void Next_And_Previous_Breakpoint_Go_To_The_Nearest_Hit()
    {
        TraceTreeWatchHit[] hits = [Hit(10), Hit(20), Hit(30)];

        Assert.Equal((Hit(30), Hit(10), Hit(20), Hit(10), (TraceTreeWatchHit?)null),
                     (ExecutionTraceViewModel.GetAdjacentHit(hits, At(20), true),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(20), false),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(15), true),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(15), false),
                      ExecutionTraceViewModel.GetAdjacentHit(hits, At(30), true)));
    }

    [Fact]
    public async Task Next_And_Previous_Go_To_The_Nearest_Breakpoint_Hit_When_Breakpoints_Are_Set()
    {
        var navigator = new Navigator();

        var history = new MemoryHistoryViewModel((_, _) => { });

        var trace = new ExecutionTraceViewModel(history, navigator, (_, _, _) => { });

        try
        {
            trace.Breakpoints.Toggle(new TraceTreeBreakpoint("Scanner > Buffer", -1, "Page", -1), () => [], history.Store);

            trace.SetPlayhead(At(20));

            await trace.WaitForLoadAsync();

            trace.Breakpoints.SetHits([Hit(10), Hit(20), Hit(30)], trace.Breakpoints.Version);

            trace.NextCommand.Execute(null);

            trace.PreviousCommand.Execute(null);

            Assert.Equal([Row(30), Row(10)], navigator.Moves);
        }
        finally
        {
            trace.Close();
        }
    }

    [Fact]
    public void Next_And_Previous_Watch_The_Rows_And_Cells_Drawn_In_The_Tree()
    {
        QueryTreeWatch GetWatch(int block) => new(false, false, () => { }) { Watches = [new TraceTreeWatch(block, 0, 1)] };

        var shown = new QueryTreeNode
        {
            Id = 1,
            Name = "Scan",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Count", Watch = GetWatch(1), Cells = [new QueryTreeCell("1") { Watch = GetWatch(2) }] },
                    new QueryTreeRow { Name = "Name" }]
        };

        var folded = new QueryTreeNode
        {
            Id = 2,
            Name = "Join",
            Detail = string.Empty,
            Operator = "Merge Join",
            IsContainerCollapsed = true,
            Rows = [new QueryTreeRow { Name = "Key", Watch = GetWatch(3) }]
        };

        var scene = new QueryTreeScene([shown, folded], [], [], [], 0, 0, -1);

        Assert.Equal([1, 2], ExecutionTraceViewModel.GetVisibleWatches(scene).Select(w => w.Block));
    }

    [Fact]
    public void Next_And_Previous_Step_Through_The_Probes_Of_The_Rows_Drawn_In_The_Tree()
    {
        QueryTreeWatch GetWatch(TraceTreeFrameWatch frame) => new(false, false, () => { }) { Frame = frame };

        TraceTreeFrameWatch GetProbe(params List<ulong> owners) => new("Probe", owners) { ProbeClass = "BTreeMgr" };

        var shown = new QueryTreeNode
        {
            Id = 1,
            Name = "BTreeMgr",
            Detail = string.Empty,
            Rows = [new QueryTreeRow { Name = "Probe", Watch = GetWatch(GetProbe(0x10, 0x20)) },
                    new QueryTreeRow { Name = "Seek", Watch = GetWatch(new TraceTreeFrameWatch("Seek", [0x10])) }]
        };

        var folded = new QueryTreeNode
        {
            Id = 2,
            Name = "Scan",
            Detail = string.Empty,
            Operator = "Index Seek",
            IsContainerCollapsed = true,
            Rows = [new QueryTreeRow { Name = "Probe", Watch = GetWatch(GetProbe(0x30)) }]
        };

        var scene = new QueryTreeScene([shown, folded], [], [], [], 0, 0, -1);

        Assert.Equal([(0x10UL, "BTreeMgr"), (0x20UL, "BTreeMgr")], ExecutionTraceViewModel.GetVisibleProbes(scene));
    }

    [Fact]
    public void Next_And_Previous_Step_Through_The_Current_Call_Returns_Drawn_In_The_Tree()
    {
        QueryTreeRow GetRow(TraceTreeFrameWatch frame)
            => new()
            {
                Name = string.Empty,
                CurrentCall = new QueryTreeCurrentCall("SearchPage", null) { Return = "84" },
                Watch = new QueryTreeWatch(false, false, () => { }) { Frame = frame }
            };

        TraceTreeFrameWatch GetReturn(params List<ulong> owners)
            => new(TraceTreeFields.CurrentCallReturnField, owners) { CallReturnClass = "PageRef" };

        var shown = new QueryTreeNode
        {
            Id = 1,
            Name = "PageRef",
            Detail = string.Empty,
            Rows = [GetRow(GetReturn(0x10, 0x20)), GetRow(new TraceTreeFrameWatch("Probe", [0x10]) { ProbeClass = "PageRef" })]
        };

        var folded = new QueryTreeNode
        {
            Id = 2,
            Name = "Scan",
            Detail = string.Empty,
            Operator = "Index Seek",
            IsContainerCollapsed = true,
            Rows = [GetRow(GetReturn(0x30))]
        };

        var scene = new QueryTreeScene([shown, folded], [], [], [], 0, 0, -1);

        Assert.Equal([(0x10UL, "PageRef"), (0x20UL, "PageRef")], ExecutionTraceViewModel.GetVisibleCallReturns(scene));
    }

    [Fact]
    public void Next_And_Previous_Step_Through_The_Records_Of_The_Rows_Drawn_In_The_Tree()
    {
        TraceTreeRecordWatch GetRecord(ulong holder) => new(holder, 0, new MemoryField("Record", 0x10, 8), null, []);

        QueryTreeRow GetRow(TraceTreeRecordWatch? record)
            => new() { Name = "Record", IsData = true, Watch = new QueryTreeWatch(false, false, () => { }) { Record = record } };

        var shown = new QueryTreeNode
        {
            Id = 1,
            Name = "BTreeRow",
            Detail = string.Empty,
            Rows = [GetRow(GetRecord(0x10)), GetRow(null)]
        };

        var folded = new QueryTreeNode
        {
            Id = 2,
            Name = "Scan",
            Detail = string.Empty,
            Operator = "Index Scan",
            IsContainerCollapsed = true,
            Rows = [GetRow(GetRecord(0x30))]
        };

        var scene = new QueryTreeScene([shown, folded], [], [], [], 0, 0, -1);

        Assert.Equal([0x10UL], ExecutionTraceViewModel.GetVisibleRecords(scene).Select(r => r.Holder));
    }

    [Theory]
    [InlineData(true, 20, 30, 20)]
    [InlineData(true, 30, 20, 20)]
    [InlineData(false, 20, 30, 30)]
    [InlineData(false, 30, 20, 30)]
    [InlineData(true, 0, 30, 30)]
    [InlineData(false, 20, 0, 20)]
    public void A_Step_Goes_To_Whichever_Of_The_Next_Change_And_The_Next_Probe_Comes_First(bool isNext,
                                                                                         ulong change,
                                                                                         ulong probe,
                                                                                         ulong expected)
    {
        TracePoint? GetPoint(ulong position) => position == 0 ? null : new TracePoint(At(position), 0);

        Assert.Equal(At(expected), ExecutionTraceViewModel.GetFirstStep(GetPoint(change), GetPoint(probe), isNext)?.Position);
    }

    [Fact]
    public void Play_Stops_At_The_First_Hit_After_The_Previous_Playhead()
    {
        TraceTreeWatchHit[] hits = [Hit(10), Hit(20), Hit(30)];

        Assert.Equal((Hit(20), Hit(20), (TraceTreeWatchHit?)null),
                     (ExecutionTraceViewModel.GetFirstHit(hits, At(10), At(25)),
                      ExecutionTraceViewModel.GetFirstHit(hits, At(15), At(20)),
                      ExecutionTraceViewModel.GetFirstHit(hits, At(20), At(29))));
    }

    [Fact]
    public void An_Instruction_Step_Goes_To_The_Nearest_Step_Of_Any_Executor()
    {
        TraceTreeSnapshotNode Executor(long key, ulong previous, ulong next)
            => Node(key, 0, TraceTreeNodeType.LinkedObject, "CEsExec") with
            {
                IsSteppable = true,
                PreviousStep = Row(previous),
                NextStep = Row(next)
            };

        TraceTreeSnapshotNode[] nodes =
        [
            Executor(1, 12, 40),
            Executor(2, 18, 25),
            Executor(3, 5, 22),
            Node(4, 0, TraceTreeNodeType.LinkedObject, "CEsComp")
        ];

        var (previous, next) = ExecutionTraceViewModel.GetNearestSteps(nodes, p => p != At(18));

        Assert.Equal((1L, 3L), (previous?.Key, next?.Key));
    }

    [Fact]
    public void There_Is_No_Row_Past_The_First_Or_Last()
    {
        TracePoint[] rows = [Row(10), Row(20)];

        Assert.Equal(((TracePoint?)null, (TracePoint?)null),
                     (ExecutionTraceViewModel.GetRow(rows, At(20), true), ExecutionTraceViewModel.GetRow(rows, At(10), false)));
    }

    [Fact]
    public void Flows_Start_After_The_Shown_Position_And_Are_Kept_When_The_Tree_Reloads_In_Place()
    {
        Assert.Equal((At(10), At(5), (TracePosition?)null, (TracePosition?)null),
                     (ExecutionTraceViewModel.GetFlowsAfter(true, At(10), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(true, At(20), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(true, At(30), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(true, null, At(20), At(5))));
    }

    [Fact]
    public void Nothing_Flows_While_The_Timeline_Is_Stopped()
    {
        Assert.Equal(((TracePosition?)null, (TracePosition?)null),
                     (ExecutionTraceViewModel.GetFlowsAfter(false, At(10), At(20), At(5)),
                      ExecutionTraceViewModel.GetFlowsAfter(false, At(20), At(20), At(5))));
    }

    [Fact]
    public void A_Step_Changes_The_Values_Written_Between_The_Shown_Position_And_The_New_One_In_Either_Direction()
    {
        Assert.Equal((((TracePosition, TracePosition)?)(At(10), At(20)), ((TracePosition, TracePosition)?)(At(20), At(30))),
                     (ExecutionTraceViewModel.GetChangeRange(false, At(10), At(20), null),
                      ExecutionTraceViewModel.GetChangeRange(false, At(30), At(20), null)));
    }

    [Fact]
    public void Nothing_Changes_When_The_Tree_Opens_Or_Reloads_In_Place_While_Stopped()
    {
        Assert.Equal((((TracePosition, TracePosition)?)null, ((TracePosition, TracePosition)?)null),
                     (ExecutionTraceViewModel.GetChangeRange(false, null, At(20), null),
                      ExecutionTraceViewModel.GetChangeRange(false, At(20), At(20), At(5))));
    }

    [Fact]
    public void Changes_While_Playing_Follow_The_Flows()
    {
        Assert.Equal((((TracePosition, TracePosition)?)(At(5), At(20)), ((TracePosition, TracePosition)?)null),
                     (ExecutionTraceViewModel.GetChangeRange(true, At(10), At(20), At(5)),
                      ExecutionTraceViewModel.GetChangeRange(true, At(10), At(20), null)));
    }

    [Fact]
    public void A_New_Run_Clears_The_Breakpoints_And_The_Path_Of_The_Last_One()
    {
        var trace = new ExecutionTraceViewModel(new MemoryHistoryViewModel((_, _) => { }), new Navigator(), (_, _, _) => { });

        trace.Breakpoints.Toggle(new TraceTreeBreakpoint("Scanner > Buffer", -1, "Page", -1), () => [], null);

        trace.SelectPath(5);

        trace.Reset();

        Assert.Equal((false, 0, (long?)null), (trace.HasBreakpoints, trace.Breakpoints.Count, trace.PathStart));
    }

    [Fact]
    public async Task A_Trace_Opens_With_Saved_Fields()
    {
        var folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            var settings = new SettingsService(NullLogger<SettingsService>.Instance,
                                               Options.Create(new SettingsOptions { ApplicationDataFolder = folder }));

            await settings.SaveSettingAsync("QueryTreeObjectFields",
                                            new Dictionary<string, SnapshotTreeFieldSetting> { ["CXStmtSelect"] = new() });

            var trace = new ExecutionTraceViewModel(new MemoryHistoryViewModel((_, _) => { }),
                                                    new Navigator(),
                                                    (_, _, _) => { },
                                                    settings);

            Assert.True(SpinWait.SpinUntil(() => trace.EmptyText.Length > 0, TimeSpan.FromSeconds(10)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public async Task The_Tree_Is_Blanked_With_The_Shared_Message_While_The_Trace_Loads_Then_Its_Own_Until_It_First_Loads()
    {
        var trace = new ExecutionTraceViewModel(new MemoryHistoryViewModel((_, _) => { }), new Navigator(), (_, _, _) => { });

        try
        {
            trace.SetTraceLoading(true, "Opening Full Trace");

            var traceLoading = (trace.IsBusy, trace.BusyText);

            trace.Refresh();

            await trace.WaitForLoadAsync();

            var isLoadedWhileTraceLoads = trace.IsLoaded;

            trace.SetTraceLoading(false, null);

            var treeLoading = trace.BusyText;

            trace.Refresh();

            await trace.WaitForLoadAsync();

            Assert.Equal(((true, "Opening Full Trace"), false, "Building Execution Trace", (false, true)),
                         (traceLoading, isLoadedWhileTraceLoads, treeLoading, (trace.IsBusy, trace.IsLoaded)));
        }
        finally
        {
            trace.Close();
        }
    }

    [Fact]
    public void Reset_All_Clears_The_Local_Definition_File_And_Puts_The_View_Options_Back()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;

        var store = new TreeDefinitionStore(folder);

        var trace = new ExecutionTraceViewModel(new MemoryHistoryViewModel((_, _) => { }), new Navigator(), (_, _, _) => { });

        try
        {
            var configuration = new SnapshotTreeConfigurationViewModel(store, null);

            trace.SetConfiguration(configuration);

            Assert.True(store.Change(_ => ["Version|All", "Shared|ResetTestClass"]));

            trace.SetActivityVisible(true);

            trace.SetOffsetVisible(true);

            trace.IsCurrentCallVisible = true;

            trace.IsOutputVisible = false;

            trace.IsChangeVisible = false;

            trace.IsDataChangeVisible = false;

            trace.ResetAll();

            Assert.Equal((false, false, false, true, true, true, 0),
                         (trace.IsActivityVisible,
                          trace.IsOffsetVisible,
                          trace.IsCurrentCallVisible,
                          trace.IsOutputVisible,
                          trace.IsChangeVisible,
                          trace.IsDataChangeVisible,
                          configuration.LocalLines.Count));
        }
        finally
        {
            trace.Close();

            LocalTreeFile.Load(Path.Combine(folder, "None"));

            Directory.Delete(folder, true);
        }
    }

    private static TracePosition At(ulong sequence) => new(sequence, 0);

    private static TracePoint Row(ulong sequence) => new(At(sequence), sequence);

    private static TraceTreeWatchHit Hit(ulong sequence) => new(Row(sequence), (int)sequence);

    private static TraceTreeSnapshotNode Node(long key,
                                              long parent,
                                              TraceTreeNodeType type,
                                              string title,
                                              string? field = null,
                                              int index = -1)
        => new(key, parent, type, title, 0, default) { Title = title, Field = field, Index = index };

    private sealed class Navigator : ITraceNavigator
    {
        public List<TracePoint> Moves { get; } = [];

        public void MovePlayhead(TracePoint point) => Moves.Add(point);

        public void SelectMemoryWrite(int write) { }

        public void SetPlaying(bool isPlaying) { }

        public void ZoomToCall(CallTreeNode node, int callIndex) { }

        public void ShowCallStackBelow(SnapshotTreeViewModel tree) { }

        public void ShowCallStack(TracePoint point) { }

        public void FindInCallTree(CallTreeNode node, int callIndex) { }

        public void FindReferences(ulong value) { }

        public void Search(string text) { }

        public void OpenBufferPage(TraceBufferReference reference) { }

        public void OpenPage(PageAddress pageAddress) { }

        public void OpenMemory(int block, ulong address, TracePosition position, int length = 1) { }

        public void OpenHashTable(ulong group, TraceHashPart? part) { }

        public void OpenSortTable(ulong iterator, TraceSortPart? part) { }

        public void HighlightMemory(int? block) { }
    }
}
