using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InternalsViewer.Query.Helpers;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Tree;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.UI.App.Models.Query.Trace.ExecutionTrace;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

public sealed partial class ExecutionTraceViewModel : SnapshotTreeViewModel
{
    private const string TraceTitle = "Execution Trace";

    private const string TabNameSeparator = " - ";

    private const string NoExecution = "No Query Run in This Trace";

    private const string BuildingExecution = "Building Execution Trace";

    private const string QueryPathName = "Query";

    private const string FieldSeparator = ", ";

    private const string OutputSettingKey = "QueryTreeOutput";

    private const string ChangeSettingKey = "ExecutionTraceChanges";

    private const string DataChangeSettingKey = "ExecutionTraceDataChanges";

    private const string CallStackSettingKey = "ExecutionTraceCallStack";

    private const int MaximumFixedLayouts = 8;

    private const string PreviousChangeText = "Previous Change";

    private const string NextChangeText = "Next Change";

    private const string PreviousBreakpointText = "Previous Breakpoint";

    private const string NextBreakpointText = "Next Breakpoint";

    [ObservableProperty]
    private string _pathName = QueryPathName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPath))]
    private long? _pathStart;

    [ObservableProperty]
    private bool _isFocused;

    [ObservableProperty]
    private bool _isOutputVisible = true;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private bool _isChangeVisible = true;

    [ObservableProperty]
    private bool _isDataChangeVisible = true;

    [ObservableProperty]
    private bool _isCallStackVisible;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextBreakpointCommand))]
    [NotifyCanExecuteChangedFor(nameof(PreviousBreakpointCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearBreakpointsCommand))]
    [NotifyPropertyChangedFor(nameof(PreviousToolTip))]
    [NotifyPropertyChangedFor(nameof(NextToolTip))]
    private bool _hasBreakpoints;

    public ExecutionTraceViewModel(MemoryHistoryViewModel history,
                                   ITraceNavigator navigator,
                                   Action<int, ulong, TracePosition> showMemory,
                                   SettingsService? settings = null,
                                   UserLayoutStore? userLayouts = null,
                                   SnapshotTreeTab? scope = null,
                                   ExecutionTraceBreakpointStore? breakpoints = null)
        : base(history, navigator, showMemory, settings, userLayouts, scope)
    {
        IsOpening = scope is null;

        Breakpoints = breakpoints ?? Breakpoints;

        HasBreakpoints = Breakpoints.Count > 0;

        Breakpoints.BreakpointsChanged += OnBreakpointsChanged;

        Breakpoints.HitsChanged += OnHitsChanged;

        _ = LoadOutputSettingAsync();

        _ = LoadChangeSettingAsync();

        _ = LoadCallStackSettingAsync();
    }

    public event EventHandler? BreakpointsChanged;

    public event EventHandler? StepsChanged;

    public override string Title => Scope is { } scope ? $"{TraceTitle}{TabNameSeparator}{scope.Name}" : TraceTitle;

    public TracePoint[] BreakpointPoints => Breakpoints.Points;

    public bool HasPath => PathStart is not null;

    public string PreviousToolTip => HasBreakpoints ? PreviousBreakpointText : PreviousChangeText;

    public string NextToolTip => HasBreakpoints ? NextBreakpointText : NextChangeText;

    public bool IsCommandBarVisible => Scope is null;

    public ObservableCollection<ExecutionTraceStackThread> CallStackThreads { get; } = [];

    internal ExecutionTraceBreakpointStore Breakpoints { get; private set; } = new();

    private protected override string NoTreeText => NoExecution;

    private protected override string LoadingText => BuildingExecution;

    private protected override bool CanOpenTabs => true;

    private protected override bool HasData => true;

    private bool IsOpening { get; set; }

    private Action? PreviousInstructionStep { get; set; }

    private Action? NextInstructionStep { get; set; }

    private IReadOnlyDictionary<long, string> PathFields { get; set; } = new Dictionary<long, string>();

    private List<ExecutionTraceFixedLayout> FixedLayouts { get; } = [];

    private ExecutionTraceFixedWidths? FixedWidths { get; set; }

    private HashSet<TraceTreeWatch> StepWatches { get; set; } = [];

    private HashSet<(ulong Owner, string ClassName)> StepProbes { get; set; } = [];

    private HashSet<TraceTreeRecordWatch> StepRecords { get; set; } = [];

    private HashSet<(ulong Owner, string ClassName)> StepCallReturns { get; set; } = [];

    private TraceMemoryWrites? StepMarks { get; set; }

    public void SetPlaying(bool isPlaying) => IsPlaying = isPlaying;

    public TraceMemoryWrites? GetStepMarks()
    {
        if (StepMarks is not null || Tree is not { } tree || GetRunStage(tree) is not (>= 0 and var run))
        {
            return StepMarks;
        }

        var from = tree.Stages[run].Span.From.Position;

        var steps = tree.GetSteps([.. StepWatches], from, tree.GetEnd(run))
                        .Concat(tree.GetProbeSteps([.. StepProbes], from, tree.GetEnd(run)))
                        .Concat(tree.GetRecordSteps([.. StepRecords], from, tree.GetEnd(run)))
                        .Concat(tree.GetCallReturnSteps([.. StepCallReturns], from, tree.GetEnd(run)))
                        .OrderBy(s => s.Point.Position);

        StepMarks = new TraceMemoryWrites([.. steps.Select(s => new TraceMemoryWrite(s.Point, 0, 0, s.ReplayNodeIndex))]);

        return StepMarks;
    }

    public void SelectPath(long? node)
    {
        PathName = node is { } start ? GetPathName(start) : QueryPathName;

        if (node == PathStart)
        {
            return;
        }

        PathStart = node;

        if (IsFocused)
        {
            Refresh();
        }
    }

    public void Reset()
    {
        IsOpening = Scope is null;

        FixedLayouts.Clear();

        FixedWidths = null;

        PathFields = new Dictionary<long, string>();

        SelectPath(null);

        Breakpoints.Clear();

        Refresh();
    }

    public override void ResetAll()
    {
        IsOutputVisible = true;

        IsChangeVisible = true;

        IsDataChangeVisible = true;

        IsCallStackVisible = false;

        base.ResetAll();
    }

    internal static (TraceTreeSnapshotNode? Previous, TraceTreeSnapshotNode? Next) GetNearestSteps(
        IEnumerable<TraceTreeSnapshotNode> snapshots,
        Func<TracePosition, bool> isAllowed)
    {
        var steppable = snapshots.Where(s => s.IsSteppable).ToList();

        return (steppable.Where(s => s.PreviousStep is { } point && isAllowed(point.Position)).MaxBy(s => s.PreviousStep!.Value.Position),
                steppable.Where(s => s.NextStep is { } point && isAllowed(point.Position)).MinBy(s => s.NextStep!.Value.Position));
    }

    internal static List<TraceTreeWatch> GetVisibleWatches(QueryTreeScene scene)
        => [.. scene.Nodes.Where(n => n is not { IsContainerCollapsed: true, Operator: not null })
                          .SelectMany(n => n.Rows)
                          .SelectMany(r => r.Cells.Select(c => c.Watch).Prepend(r.Watch))
                          .OfType<QueryTreeWatch>()
                          .SelectMany(w => w.Watches)
                          .Distinct()];

    internal static List<(ulong Owner, string ClassName)> GetVisibleProbes(QueryTreeScene scene)
        => [.. scene.Nodes.Where(n => n is not { IsContainerCollapsed: true, Operator: not null })
                          .SelectMany(n => n.Rows)
                          .Select(r => r.Watch?.Frame)
                          .OfType<TraceTreeFrameWatch>()
                          .SelectMany(f => f.ProbeClass is { } probeClass ? f.Owners.Select(o => (o, probeClass)) : [])
                          .Distinct()];

    internal static List<(ulong Owner, string ClassName)> GetVisibleCallReturns(QueryTreeScene scene)
        => [.. scene.Nodes.Where(n => n is not { IsContainerCollapsed: true, Operator: not null })
                          .SelectMany(n => n.Rows)
                          .Select(r => r.Watch?.Frame)
                          .OfType<TraceTreeFrameWatch>()
                          .SelectMany(f => f.CallReturnClass is { } callClass ? f.Owners.Select(o => (o, callClass)) : [])
                          .Distinct()];

    internal static List<TraceTreeRecordWatch> GetVisibleRecords(QueryTreeScene scene)
        => [.. scene.Nodes.Where(n => n is not { IsContainerCollapsed: true, Operator: not null })
                          .SelectMany(n => n.Rows)
                          .Select(r => r.Watch?.Record)
                          .OfType<TraceTreeRecordWatch>()
                          .Distinct()];

    internal static TracePoint? GetFirstStep(TracePoint? change, TracePoint? probe, bool isNext)
        => (change, probe) switch
        {
            ({ } first, { } second) => isNext == (first.Position <= second.Position) ? first : second,
            _ => change ?? probe
        };

    internal static TracePoint? GetRow(IReadOnlyList<TracePoint> rows, TracePosition current, bool isNext)
    {
        if (isNext)
        {
            foreach (var row in rows)
            {
                if (row.Position > current)
                {
                    return row;
                }
            }

            return null;
        }

        for (var index = rows.Count - 1; index >= 0; index--)
        {
            if (rows[index].Position < current)
            {
                return rows[index];
            }
        }

        return null;
    }

    internal static TraceTreeWatchHit? GetFirstHit(TraceTreeWatchHit[] hits, TracePosition after, TracePosition to)
        => SortedSearch.FirstAfter(hits, after, static h => h.Point.Position) is var index
           && index < hits.Length
           && hits[index].Point.Position <= to
            ? hits[index]
            : null;

    internal static TraceTreeWatchHit? GetAdjacentHit(TraceTreeWatchHit[] hits, TracePosition current, bool isNext)
    {
        var index = isNext
            ? SortedSearch.FirstAfter(hits, current, static h => h.Point.Position)
            : SortedSearch.FirstAtOrAfter(hits, current, static h => h.Point.Position) - 1;

        return index >= 0 && index < hits.Length ? hits[index] : null;
    }

    internal static TracePosition? GetFlowsAfter(bool isPlaying, TracePosition? shown, TracePosition at, TracePosition? shownFlowsAfter)
        => !isPlaying || shown is not { } previous || previous > at ? null : previous == at ? shownFlowsAfter : previous;

    internal static (TracePosition After, TracePosition To)? GetChangeRange(bool isPlaying,
                                                                            TracePosition? shown,
                                                                            TracePosition at,
                                                                            TracePosition? flowsAfter)
    {
        if (isPlaying)
        {
            return flowsAfter is { } after ? (after, at) : null;
        }

        if (shown is not { } previous || previous == at)
        {
            return null;
        }

        return previous < at ? (previous, at) : (at, previous);
    }

    private protected override SnapshotTreeRequest CreateRequest()
        => new ExecutionTraceRequest(base.CreateRequest())
        {
            Focus = IsFocused ? PathStart : null,
            IsOutputVisible = IsOutputVisible && Scope is null,
            IsPlaying = IsPlaying,
            IsChangeVisible = IsChangeVisible,
            Breakpoints = Breakpoints.GetBreakpoints(),
            BreakpointPaths = Breakpoints.GetPaths(),
            BreakpointVersion = Breakpoints.Version,
            HitsVersion = Breakpoints.HitsVersion,
            FixedLayouts = [.. FixedLayouts],
            FixedWidths = FixedWidths
        };

    private protected override (int Root, TracePosition Position)? GetRootPosition(TraceTree tree,
                                                                                   int run,
                                                                                   int selected,
                                                                                   TracePosition playhead)
        => run < 0 ? null : (run, playhead);

    private protected override TraceTree? GetTree(IReadOnlyList<TraceTree> trees, TracePosition? playhead)
        => TraceTree.GetRunTree(trees, playhead);

    private protected override TracePosition? GetFlowsAfter(SnapshotTreeRequest request,
                                                            TraceTree tree,
                                                            int root,
                                                            TracePosition position,
                                                            TracePosition? previous)
        => GetFlowsAfter(((ExecutionTraceRequest)request).IsPlaying, previous, tree.Clamp(position, root), request.FlowsAfter);

    private protected override Func<TraceTreeSnapshotNode, string, int, QueryTreeWatch?>? GetWatchFactory(
        SnapshotTreeRequest request,
        TraceTree tree,
        TraceTreeWatchMap watches,
        TracePosition at,
        TracePosition? previous,
        TracePosition? flowsAfter)
    {
        var execution = (ExecutionTraceRequest)request;

        var changes = execution.IsChangeVisible ? GetChangeRange(execution.IsPlaying, previous, at, flowsAfter) : null;

        var watchable = new Dictionary<TraceTreeBreakpoint, bool>();

        return (owner, field, index) =>
        {
            var found = watches.GetWatches(owner, field, index);

            var breakpoint = TraceTreeBreakpoint.Create(owner, field, index);

            var isBreakpoint = execution.Breakpoints.Contains(breakpoint);

            var record = TraceTreeWatchMap.GetPropertyRecord(owner, field, index);

            var frame = TraceTreeWatchMap.GetPropertyFrame(owner, field, index);

            var isBreakable = found.Count > 0 || isBreakpoint || IsWatchable(watches, breakpoint, watchable);

            if (!isBreakable && record is null)
            {
                return null;
            }

            return new QueryTreeWatch(isBreakpoint,
                                      changes is { } range && IsChanged(tree, found, record, frame, range.After, range.To),
                                      () => ToggleBreakpoint(breakpoint, () => GetWatchPaths(tree, watches, breakpoint, at)))
            {
                Watches = record is null ? found : [],
                Frame = frame,
                StepNext = isBreakable ? () => StepNext(tree, GetWatchPaths(tree, watches, breakpoint, at)) : null,
                StepPrevious = isBreakable ? () => StepPrevious(tree, GetWatchPaths(tree, watches, breakpoint, at)) : null,
                IsFlashed = !execution.IsPlaying,
                Record = record,
                IsBreakable = isBreakable
            };
        };
    }

    private protected override Func<TraceTreeSnapshotNode, TraceTreeBreakpointType, QueryTreeWatch?>? GetObjectWatchFactory(
        SnapshotTreeRequest request,
        TraceTree tree,
        TraceTreeWatchMap watches,
        TracePosition at)
    {
        var execution = (ExecutionTraceRequest)request;

        var watchable = new Dictionary<TraceTreeBreakpoint, bool>();

        return (node, breakpointType) =>
        {
            var breakpoint = TraceTreeBreakpoint.Create(node, breakpointType);

            var isBreakpoint = execution.Breakpoints.Contains(breakpoint);

            if (!isBreakpoint && !IsWatchable(watches, breakpoint, watchable))
            {
                return null;
            }

            return new QueryTreeWatch(isBreakpoint,
                                      false,
                                      () => ToggleBreakpoint(breakpoint, () => GetWatchPaths(tree, watches, breakpoint, at)));
        };
    }

    private protected override void OnPlayheadMoved(TracePosition? previous, TracePosition position)
    {
        UpdateCallStack();

        if (!IsPlaying
            || Scope is not null
            || Breakpoints.Hits.Length == 0
            || previous is not { } from
            || Tree is not { } tree
            || GetRunStage(tree) is not (>= 0 and var run))
        {
            return;
        }

        var start = tree.Stages[run].Span.From.Position;

        var after = from < start ? start : from;

        if (GetFirstHit(Breakpoints.Hits, after, position) is { } hit)
        {
            Navigator.SetPlaying(false);

            GoToHit(hit);
        }
    }

    private protected override List<TraceTreeSnapshotNode> Filter(List<TraceTreeSnapshotNode> snapshots, SnapshotTreeRequest request)
    {
        var execution = (ExecutionTraceRequest)request;

        var focused = execution.Focus is { } path ? ExecutionTraceFocus.Apply(snapshots, path) : snapshots;

        return ExecutionTraceOutput.Apply(focused, execution.IsOutputVisible);
    }

    private protected override QueryTreeLineage GetLineage(List<TraceTreeSnapshotNode> snapshots)
        => new(snapshots.Where(n => n.Sources.Count > 0).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Sources),
               snapshots.Where(n => n.Via.Count > 0).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Via))
        {
            Updated = [.. snapshots.Where(n => n.IsUpdated).Select(n => n.Key).Distinct()],
            Fed = [.. snapshots.Where(n => n.IsFed).Select(n => n.Key)],
            HoldingOnlyNodes = [.. snapshots.Where(n => n.IsHoldingOnly).Select(n => n.Key)],
            IdleLinks = [.. snapshots.SelectMany(n => n.IdleFills.Select(t => (n.Key, t)))],
            IdleNodes = [.. snapshots.Where(n => n.IdleRoot is not null).Select(n => n.Key)]
        };

    private protected override bool IsNodePinned(TraceTreeSnapshotNode snapshot) => snapshot.IsDetached;

    private protected override SnapshotTreeLoad CreateLoad(SnapshotTreeRequest request,
                                                           TraceTree tree,
                                                           int root,
                                                           SnapshotTreeViewState state,
                                                           SnapshotTreeParts parts)
    {
        var execution = (ExecutionTraceRequest)request;

        var (previousInstruction, nextInstruction) = GetInstructionSteps(tree, root, parts.NodeSnapshots);

        var load = execution.Focus is null
            ? CreateFixedLoad(execution, tree, root, state, parts)
            : new ExecutionTraceLoad(base.CreateLoad(request, tree, root, state, parts));

        return load with
        {
            Fields = GetPathFields(parts.Snapshots),
            PreviousInstruction = previousInstruction,
            NextInstruction = nextInstruction,
            BreakpointHits = Scope is not null || execution.BreakpointVersion == execution.HitsVersion
                ? null
                : [.. tree.GetHits(execution.BreakpointPaths, tree.Stages[root].Span.From.Position, tree.GetEnd(root))],
            BreakpointVersion = execution.BreakpointVersion
        };
    }

    private protected override void OnLoading(SnapshotTreeLoad load, bool isNewTree)
    {
        if (Breakpoints.Count > 0 && !ReferenceEquals(Breakpoints.HistoryStore, History.Store))
        {
            Breakpoints.Clear();
        }

        var execution = load as ExecutionTraceLoad ?? new ExecutionTraceLoad(load);

        if (execution.BreakpointHits is { } hits)
        {
            Breakpoints.SetHits(hits, execution.BreakpointVersion);
        }

        KeepFixedLayout(execution.FixedLayout, isNewTree);

        FixedWidths = execution.FixedWidths ?? (isNewTree ? null : FixedWidths);

        PathFields = execution.Fields;

        PreviousInstructionStep = execution.PreviousInstruction;

        NextInstructionStep = execution.NextInstruction;
    }

    private protected override void OnLoaded(SnapshotTreeLoad load, bool isNewTree)
    {
        UpdateStepWatches(isNewTree);

        if (!IsOpening || load.Tree is null)
        {
            return;
        }

        IsOpening = false;

        if (GetRunStage(load.Tree) is >= 0 and var run && load.Tree.Stages[run].Span.From is var start && Playhead != start.Position)
        {
            Navigator.MovePlayhead(start);
        }
    }

    private protected override void OnClosed()
    {
        Breakpoints.BreakpointsChanged -= OnBreakpointsChanged;

        Breakpoints.HitsChanged -= OnHitsChanged;
    }

    partial void OnIsFocusedChanged(bool value) => Refresh();

    partial void OnIsOutputVisibleChanged(bool value)
    {
        SaveViewSetting(OutputSettingKey, value);

        Refresh();
    }

    partial void OnIsPlayingChanged(bool value)
    {
        if (!value)
        {
            Refresh();
        }
    }

    partial void OnIsChangeVisibleChanged(bool value)
    {
        SaveViewSetting(ChangeSettingKey, value);

        Refresh();
    }

    partial void OnIsDataChangeVisibleChanged(bool value) => SaveViewSetting(DataChangeSettingKey, value);

    partial void OnIsCallStackVisibleChanged(bool value)
    {
        SaveViewSetting(CallStackSettingKey, value);

        UpdateCallStack();
    }

    [RelayCommand]
    private void Previous() => Move(false);

    [RelayCommand]
    private void Next() => Move(true);

    [RelayCommand]
    private void PreviousRow() => MoveRow(false);

    [RelayCommand]
    private void NextRow() => MoveRow(true);

    [RelayCommand]
    private void PreviousInstruction() => PreviousInstructionStep?.Invoke();

    [RelayCommand]
    private void NextInstruction() => NextInstructionStep?.Invoke();

    [RelayCommand]
    private void Run()
    {
        if (!IsPlaying)
        {
            Navigator.SetPlaying(true);
        }
    }

    [RelayCommand]
    private void Pause()
    {
        if (IsPlaying)
        {
            Navigator.SetPlaying(false);
        }
    }

    [RelayCommand]
    private void TogglePlay() => Navigator.SetPlaying(!IsPlaying);

    [RelayCommand(CanExecute = nameof(HasBreakpoints))]
    private void NextBreakpoint() => MoveBreakpoint(true);

    [RelayCommand(CanExecute = nameof(HasBreakpoints))]
    private void PreviousBreakpoint() => MoveBreakpoint(false);

    [RelayCommand]
    private void ShowCallStack() => Navigator.ShowCallStackBelow(this);

    [RelayCommand(CanExecute = nameof(HasBreakpoints))]
    private void ClearBreakpoints() => Breakpoints.Clear();

    private async Task LoadOutputSettingAsync()
    {
        if (Settings is null)
        {
            return;
        }

        IsOutputVisible = await Settings.ReadSettingAsync<bool?>(OutputSettingKey) ?? true;
    }

    private async Task LoadChangeSettingAsync()
    {
        if (Settings is null)
        {
            return;
        }

        IsChangeVisible = await Settings.ReadSettingAsync<bool?>(ChangeSettingKey) ?? true;

        IsDataChangeVisible = await Settings.ReadSettingAsync<bool?>(DataChangeSettingKey) ?? true;
    }

    private async Task LoadCallStackSettingAsync()
    {
        if (Settings is null)
        {
            return;
        }

        IsCallStackVisible = await Settings.ReadSettingAsync<bool>(CallStackSettingKey);
    }

    private void UpdateCallStack()
    {
        if (!IsCallStackVisible || Playhead is not { } position || History.QueryTimeline is not { } timeline)
        {
            CallStackThreads.Clear();

            return;
        }

        ExecutionTraceCallStack.Apply(CallStackThreads, timeline.GetStack(position, isReturnIncluded: true), GetStackCall);
    }

    private (string Name, Windows.UI.Color Colour)? GetStackCall(int replayNodeIndex)
        => History.GetWriter(replayNodeIndex) is { Symbol.Length: > 0 } node
            ? (node.Symbol, History.GetCategoryColour(replayNodeIndex))
            : null;

    private static List<TraceTreeWatchPath> GetWatchPaths(TraceTree tree,
                                                          TraceTreeWatchMap watches,
                                                          TraceTreeBreakpoint breakpoint,
                                                          TracePosition at)
        => [.. watches.GetWatchChains(breakpoint).Select(c => tree.GetWatchPath(c, at)).OfType<TraceTreeWatchPath>()];

    private static bool IsWatchable(TraceTreeWatchMap watches,
                                    TraceTreeBreakpoint breakpoint,
                                    Dictionary<TraceTreeBreakpoint, bool> watchable)
    {
        if (!watchable.TryGetValue(breakpoint, out var isWatchable))
        {
            isWatchable = watches.GetWatchChains(breakpoint).Count > 0;

            watchable[breakpoint] = isWatchable;
        }

        return isWatchable;
    }

    private static bool IsChanged(TraceTree tree,
                                  List<TraceTreeWatch> watches,
                                  TraceTreeRecordWatch? record,
                                  TraceTreeFrameWatch? frame,
                                  TracePosition after,
                                  TracePosition to)
        => record is not null ? tree.IsRecordChanged(record, after, to)
           : frame is { CallReturnClass: not null } ? tree.IsCallReturned(frame, after, to)
           : watches.Exists(w => tree.IsChanged(w, after, to));

    private void ToggleBreakpoint(TraceTreeBreakpoint breakpoint, Func<List<TraceTreeWatchPath>> getPaths)
        => Breakpoints.Toggle(breakpoint, getPaths, History.Store);

    private void OnBreakpointsChanged(object? sender, EventArgs e)
    {
        HasBreakpoints = Breakpoints.Count > 0;

        BreakpointsChanged?.Invoke(this, EventArgs.Empty);

        Refresh();
    }

    private void OnHitsChanged(object? sender, EventArgs e) => BreakpointsChanged?.Invoke(this, EventArgs.Empty);

    private void UpdateStepWatches(bool isNewTree)
    {
        var watches = GetVisibleWatches(Scene).ToHashSet();

        var probes = GetVisibleProbes(Scene).ToHashSet();

        var records = GetVisibleRecords(Scene).ToHashSet();

        var returns = GetVisibleCallReturns(Scene).ToHashSet();

        if (!isNewTree
            && watches.SetEquals(StepWatches)
            && probes.SetEquals(StepProbes)
            && records.SetEquals(StepRecords)
            && returns.SetEquals(StepCallReturns))
        {
            return;
        }

        StepWatches = watches;

        StepProbes = probes;

        StepRecords = records;

        StepCallReturns = returns;

        StepMarks = null;

        StepsChanged?.Invoke(this, EventArgs.Empty);
    }

    internal TracePoint? Move(bool isNext)
    {
        if (HasBreakpoints)
        {
            return MoveBreakpoint(isNext);
        }

        if (Tree is not { } tree || Playhead is not { } playhead || GetRunStage(tree) is not (>= 0 and var run))
        {
            return null;
        }

        var start = tree.Stages[run].Span.From.Position;

        var current = playhead < start ? start : playhead;

        var watches = GetVisibleWatches(Scene);

        var change = isNext
            ? tree.GetNextChange(watches, current, tree.GetEnd(run))
            : tree.GetPreviousChange(watches, start, current);

        var probes = isNext
            ? tree.GetProbeSteps(GetVisibleProbes(Scene), current, tree.GetEnd(run))
            : tree.GetProbeSteps(GetVisibleProbes(Scene), start, current).FindAll(s => s.Point.Position < current);

        var records = isNext
            ? tree.GetRecordSteps(GetVisibleRecords(Scene), current, tree.GetEnd(run))
            : tree.GetRecordSteps(GetVisibleRecords(Scene), start, current).FindAll(s => s.Point.Position < current);

        TracePoint? probe = probes.Count == 0 ? null : isNext ? probes[0].Point : probes[^1].Point;

        var returns = isNext
            ? tree.GetCallReturnSteps(GetVisibleCallReturns(Scene), current, tree.GetEnd(run))
            : tree.GetCallReturnSteps(GetVisibleCallReturns(Scene), start, current).FindAll(s => s.Point.Position < current);

        TracePoint? record = records.Count == 0 ? null : isNext ? records[0].Point : records[^1].Point;

        TracePoint? returned = returns.Count == 0 ? null : isNext ? returns[0].Point : returns[^1].Point;

        if (GetFirstStep(GetFirstStep(GetFirstStep(change, probe, isNext), record, isNext), returned, isNext) is not { } point)
        {
            return null;
        }

        Navigator.MovePlayhead(point);

        return point;
    }

    internal TracePoint? MoveBreakpoint(bool isNext)
        => Playhead is { } playhead && GetAdjacentHit(Breakpoints.Hits, playhead, isNext) is { } hit ? GoToHit(hit) : null;

    private TracePoint? StepNext(TraceTree tree, List<TraceTreeWatchPath> paths)
    {
        if (Playhead is not { } playhead || GetRunStage(tree) is not (>= 0 and var run))
        {
            return null;
        }

        var start = tree.Stages[run].Span.From.Position;

        var after = playhead < start ? start : playhead;

        var end = tree.GetEnd(run);

        return GetFirstHit([.. tree.GetHits(paths, after, end)], after, end) is { } hit ? GoToHit(hit) : null;
    }

    private TracePoint? StepPrevious(TraceTree tree, List<TraceTreeWatchPath> paths)
    {
        if (Playhead is not { } playhead || GetRunStage(tree) is not (>= 0 and var run))
        {
            return null;
        }

        var start = tree.Stages[run].Span.From.Position;

        if (playhead <= start)
        {
            return null;
        }

        return GetAdjacentHit([.. tree.GetHits(paths, start, playhead)], playhead, false) is { } hit ? GoToHit(hit) : null;
    }

    private TracePoint GoToHit(TraceTreeWatchHit hit)
    {
        Navigator.MovePlayhead(hit.Point);

        Navigator.SelectMemoryWrite(hit.Write);

        return hit.Point;
    }

    internal TracePoint? MoveRow(bool isNext)
    {
        if (Tree is not { } tree || Playhead is not { } playhead || GetRunStage(tree) < 0)
        {
            return null;
        }

        if (GetRow(tree.RowPoints, playhead, isNext) is not { } row)
        {
            return null;
        }

        Navigator.MovePlayhead(row);

        return row;
    }

    private string GetPathName(long start)
    {
        var route = Scene.Lineage.GetRoute(start);

        var fields = PathFields.Where(f => route.Contains(f.Key)).Select(f => f.Value).Distinct().ToList();

        return fields.Count > 0
            ? string.Join(FieldSeparator, fields)
            : Scene.Nodes.SelectMany(n => n.Rows).FirstOrDefault(r => r.Node == start)?.Name
              ?? Scene.Nodes.FirstOrDefault(n => n.Id == start)?.Name
              ?? string.Empty;
    }

    private ExecutionTraceLoad CreateFixedLoad(ExecutionTraceRequest request,
                                               TraceTree tree,
                                               int root,
                                               SnapshotTreeViewState state,
                                               SnapshotTreeParts parts)
    {
        var shape = new QueryTreeShape(parts.Items, parts.Links);

        var key = new ExecutionTraceLayoutKey(tree, root, request.FieldsVersion, request.Activity is not null, request.IsOffsetVisible);

        var widths = new ExecutionTraceFixedWidths(key, state.ToggledLists, state.ToggledSummaries, QueryTreeWidthMap.Empty);

        var fixedWidths = request.FixedWidths is { } kept && kept.IsFor(widths) ? kept : widths;

        fixedWidths.Map.Apply(parts.Items);

        var fixedLayout = request.FixedLayouts.FirstOrDefault(f => f.Key == key
                                                                   && IsSameWidths(f.DraggedWidths, state.DraggedWidths)
                                                                   && f.Shape.Matches(shape));

        var input = fixedLayout?.LayoutInput ?? GetLayoutInput(tree, root, parts);

        var scene = fixedLayout is null
            ? BuildScene(input, parts)
            : QueryTreeLayout.Place(fixedLayout.Scene, parts.Items.Select(i => i.Node), parts.Lineage);

        return new ExecutionTraceLoad(CreateLoad(request, tree, parts, scene, input))
        {
            FixedLayout = fixedLayout ?? new ExecutionTraceFixedLayout(key, state.DraggedWidths, shape, scene, input),
            FixedWidths = fixedWidths with { Map = fixedWidths.Map.With(parts.Items) }
        };
    }

    private void KeepFixedLayout(ExecutionTraceFixedLayout? layout, bool isNewTree)
    {
        if (isNewTree)
        {
            FixedLayouts.Clear();
        }

        if (layout is null)
        {
            return;
        }

        FixedLayouts.Remove(layout);

        FixedLayouts.Insert(0, layout);

        if (FixedLayouts.Count > MaximumFixedLayouts)
        {
            FixedLayouts.RemoveAt(FixedLayouts.Count - 1);
        }
    }

    private static bool IsSameWidths(IReadOnlyDictionary<long, double> first, IReadOnlyDictionary<long, double> second)
        => first.Count == second.Count && first.All(w => second.TryGetValue(w.Key, out var width) && width == w.Value);

    private (Action? Previous, Action? Next) GetInstructionSteps(TraceTree tree,
                                                                 int root,
                                                                 List<TraceTreeSnapshotNode> snapshots)
    {
        var (previous, next) = GetNearestSteps(snapshots, p => IsInRun(tree, p));

        return (previous is null ? null : GetStep(tree, previous, previous.PreviousStep, GetFieldMenu(tree, root, previous)),
                next is null ? null : GetStep(tree, next, next.NextStep, GetFieldMenu(tree, root, next)));
    }

    private static Dictionary<long, string> GetPathFields(List<TraceTreeSnapshotNode> snapshots)
    {
        var detached = snapshots.Where(n => n.IsDetached).Select(n => n.Key).ToHashSet();

        return snapshots.Where(n => detached.Contains(n.Parent)).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Title);
    }

    private Action? GetStep(TraceTree tree, TraceTreeSnapshotNode snapshot, TracePoint? point, QueryTreeFieldMenu? fieldMenu)
        => point is { } found && IsInRun(tree, found.Position)
            ? () => StepTo(found, snapshot.StepTurnsOn, fieldMenu)
            : null;

    private void StepTo(TracePoint point, string? turnsOn, QueryTreeFieldMenu? fieldMenu)
    {
        if (turnsOn is not null && fieldMenu?.GetChoices().FirstOrDefault(c => c.Name == turnsOn) is { IsShown: false })
        {
            fieldMenu.Toggle(turnsOn);
        }

        Navigator.MovePlayhead(point);
    }

    private static bool IsInRun(TraceTree tree, TracePosition position)
        => GetRunStage(tree) is >= 0 and var run && position >= tree.Stages[run].Span.From.Position;

    private sealed record ExecutionTraceRequest : SnapshotTreeRequest
    {
        public ExecutionTraceRequest(SnapshotTreeRequest request)
            : base(request)
        {
        }

        public long? Focus { get; init; }

        public bool IsOutputVisible { get; init; }

        public bool IsPlaying { get; init; }

        public bool IsChangeVisible { get; init; }

        public HashSet<TraceTreeBreakpoint> Breakpoints { get; init; } = [];

        public List<TraceTreeWatchPath> BreakpointPaths { get; init; } = [];

        public int BreakpointVersion { get; init; }

        public int HitsVersion { get; init; }

        public List<ExecutionTraceFixedLayout> FixedLayouts { get; init; } = [];

        public ExecutionTraceFixedWidths? FixedWidths { get; init; }
    }

    private sealed record ExecutionTraceLoad : SnapshotTreeLoad
    {
        public ExecutionTraceLoad(SnapshotTreeLoad load)
            : base(load)
        {
        }

        public IReadOnlyDictionary<long, string> Fields { get; init; } = new Dictionary<long, string>();

        public ExecutionTraceFixedLayout? FixedLayout { get; init; }

        public ExecutionTraceFixedWidths? FixedWidths { get; init; }

        public Action? PreviousInstruction { get; init; }

        public Action? NextInstruction { get; init; }

        public TraceTreeWatchHit[]? BreakpointHits { get; init; }

        public int BreakpointVersion { get; init; }
    }

    private readonly record struct ExecutionTraceLayoutKey(TraceTree Tree,
                                                           int Root,
                                                           int FieldsVersion,
                                                           bool IsActivityVisible,
                                                           bool IsOffsetVisible);

    private sealed record ExecutionTraceFixedLayout(ExecutionTraceLayoutKey Key,
                                                    IReadOnlyDictionary<long, double> DraggedWidths,
                                                    QueryTreeShape Shape,
                                                    QueryTreeScene Scene,
                                                    QueryTreeLayoutInput LayoutInput);

    private sealed record ExecutionTraceFixedWidths(ExecutionTraceLayoutKey Key,
                                                    HashSet<(long Owner, string Field)> ToggledLists,
                                                    HashSet<long> ToggledSummaries,
                                                    QueryTreeWidthMap Map)
    {
        public bool IsFor(ExecutionTraceFixedWidths other)
            => Key == other.Key && ToggledLists.SetEquals(other.ToggledLists) && ToggledSummaries.SetEquals(other.ToggledSummaries);
    }
}
