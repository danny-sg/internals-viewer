using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.Plans.Model;
using InternalsViewer.UI.App.Controls.Query.Plan;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Helpers.Trace;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

public sealed partial class QueryTreeViewModel : ObservableObject
{
    private const string NoCompilation = "No Compilation in This Trace";

    private const string NoExecution = "No Query Run in This Trace";

    private const string AllStagesName = "Compilation (All)";

    private const string CompilationHeading = "Compilation";

    private const string ExecutionHeading = "Execution Trace";

    private const string FieldSeparator = ", ";

    private const string StageSeparator = " › ";

    private const string WasPrefix = "Was ";

    private const string ConstructedAtPrefix = "Constructed at ";

    private const string ValuePrefix = "Value: ";

    private const string TypePrefix = "Type: ";

    private const int LoadInterval = 30;

    private const int MaximumFixedLayouts = 8;

    private const string FieldSettingKey = "QueryTreeFields";

    private const string ActivitySettingKey = "QueryTreeActivityBar";

    private const string OffsetSettingKey = "QueryTreeOffsets";

    [ObservableProperty]
    private QueryTreeScene _scene = QueryTreeScene.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    private string _status = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    private string _pathName = "Query";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPath))]
    private long? _pathStart;

    [ObservableProperty]
    private bool _isFocused;

    [ObservableProperty]
    private string _emptyText = string.Empty;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _changeText = string.Empty;

    [ObservableProperty]
    private Windows.UI.Color _changeColour;

    [ObservableProperty]
    private IReadOnlyList<QueryTreeStage> _stages = [];

    [ObservableProperty]
    private List<QueryTreeRoot> _roots = [];

    [ObservableProperty]
    private QueryTreeRoot? _selectedRoot;

    [ObservableProperty]
    private bool _isActivityVisible;

    [ObservableProperty]
    private bool _isOffsetVisible;

    [ObservableProperty]
    private double _activityProgress;

    public QueryTreeViewModel(MemoryHistoryViewModel history,
                              ITraceNavigator navigator,
                              Action<int, ulong, TracePosition> showMemory,
                              QueryTreeMode mode,
                              SettingsService? settings = null)
    {
        History = history;

        Settings = settings;

        Mode = mode;

        Navigator = navigator;

        ShowMemory = showMemory;

        Loader = new PlayheadLoader<QueryTreeLoad>(TimeSpan.FromMilliseconds(LoadInterval), Apply, b => IsLoading = b);

        Indicator.StepChanged += OnIndicatorStepChanged;

        _ = LoadFieldSettingsAsync();

        _ = LoadViewSettingsAsync();
    }

    public event EventHandler? ChangesChanged;

    public QueryTreeMode Mode { get; }

    public string Title => Mode.GetDescription();

    public string Heading => IsExecution ? ExecutionHeading : CompilationHeading;

    public string Subtitle => IsExecution ? PathName : Status;

    public bool HasPath => PathStart is not null;

    public bool IsExecution => Mode == QueryTreeMode.Execution;

    public bool IsCompilation => Mode == QueryTreeMode.Compilation;

    public IReadOnlyList<TraceCompileChange> Changes => ShownTree?.Changes ?? [];

    public TraceIndicatorState<QueryTreeIndicatorTarget> Indicator { get; } = new();

    public TraceCompileTree? Tree => ShownTree;

    public TracePosition? Position => ShownPosition;

    private MemoryHistoryViewModel History { get; }

    private SettingsService? Settings { get; }

    private Dictionary<string, QueryTreeFieldSetting> FieldSettings { get; set; } = [];

    private int FieldsVersion { get; set; }

    private ITraceNavigator Navigator { get; }

    private Action<int, ulong, TracePosition> ShowMemory { get; }

    private PlayheadLoader<QueryTreeLoad> Loader { get; }

    private TracePosition? Playhead { get; set; }

    private bool IsOpening { get; set; } = true;

    private TraceCompileTree? ShownTree { get; set; }

    private Action? PreviousInstructionStep { get; set; }

    private Action? NextInstructionStep { get; set; }

    private TracePosition? ShownPosition { get; set; }

    private TracePosition? ShownFlowsAfter { get; set; }

    private bool IsPlaying { get; set; }

    private IReadOnlyDictionary<long, string> ShownNames { get; set; } = new Dictionary<long, string>();

    private List<QueryTreeFixedLayout> FixedLayouts { get; } = [];

    private Dictionary<long, double> DraggedWidths { get; } = [];

    private IReadOnlyDictionary<long, string> ShownFields { get; set; } = new Dictionary<long, string>();

    private HashSet<long> CollapsedNodes { get; } = [];

    private HashSet<(long Node, int Row)> ToggledRows { get; } = [];

    private HashSet<(long Owner, string Field)> ToggledLists { get; } = [];

    private HashSet<long> CollapsedContainers { get; } = [];

    private long? StartNode { get; set; }

    private ConcurrentDictionary<string, QueryTreeBadge[]> Badges { get; } = new();

    private QueryTreeActivityBuilder? ActivityBuilder { get; set; }

    private List<TaskCompletionSource> LoadWaiters { get; } = [];

    public void SetPlayhead(TracePosition? position)
    {
        if (position is null || position == Playhead)
        {
            return;
        }

        Playhead = position;

        Refresh();
    }

    public void Refresh()
    {
        var request = new QueryTreeRequest(Playhead,
                                           ShownTree,
                                           ShownPosition,
                                           ShownNames,
                                           [.. CollapsedNodes],
                                           [.. ToggledRows],
                                           [.. ToggledLists],
                                           [.. CollapsedContainers],
                                           SelectedRoot?.Stage ?? TraceCompileTree.AllStages,
                                           [.. FixedLayouts],
                                           StartNode,
                                           IsFocused ? PathStart : null,
                                           GetFields(),
                                           FieldsVersion,
                                           new Dictionary<long, double>(DraggedWidths),
                                           IsActivityVisible ? GetActivityBuilder() : null,
                                           IsOffsetVisible,
                                           ShownFlowsAfter,
                                           IsPlaying);

        Loader.Request(() => Load(request));
    }

    public void SetPlaying(bool isPlaying)
    {
        if (IsPlaying == isPlaying)
        {
            return;
        }

        IsPlaying = isPlaying;

        if (!isPlaying && IsExecution)
        {
            Refresh();
        }
    }

    public void SetActivityVisible(bool isVisible)
    {
        if (IsActivityVisible == isVisible)
        {
            return;
        }

        IsActivityVisible = isVisible;

        SaveViewSetting(ActivitySettingKey, isVisible);
    }

    public void SetOffsetVisible(bool isVisible)
    {
        if (IsOffsetVisible == isVisible)
        {
            return;
        }

        IsOffsetVisible = isVisible;

        SaveViewSetting(OffsetSettingKey, isVisible);
    }

    public void SetNodeWidths(IReadOnlyDictionary<long, double?> widths)
    {
        var isChanged = false;

        foreach (var (node, width) in widths)
        {
            if (width is { } dragged)
            {
                isChanged |= !DraggedWidths.TryGetValue(node, out var current) || current != dragged;

                DraggedWidths[node] = dragged;
            }
            else
            {
                isChanged |= DraggedWidths.Remove(node);
            }
        }

        if (isChanged)
        {
            Refresh();
        }
    }

    public void SelectRoot(QueryTreeRoot root)
    {
        SelectedRoot = root;

        if (Stages.FirstOrDefault(s => s.Stage == root.Stage) is { } stage)
        {
            Navigator.MovePlayhead(stage.Point);
        }
    }

    public Task WaitForLoadAsync()
    {
        if (!IsLoading)
        {
            return Task.CompletedTask;
        }

        var waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        LoadWaiters.Add(waiter);

        return waiter.Task;
    }

    public void Close()
    {
        Indicator.Close(TraceIndicatorClose.Gone);

        Navigator.HighlightMemory(null);

        Loader.Cancel();

        Scene = QueryTreeScene.Empty;
    }

    internal static (TraceCompileSnapshotNode? Previous, TraceCompileSnapshotNode? Next) GetNearestSteps(
        IEnumerable<TraceCompileSnapshotNode> snapshots,
        Func<TracePosition, bool> isAllowed)
    {
        var steppable = snapshots.Where(s => s.IsSteppable).ToList();

        return (steppable.Where(s => s.PreviousStep is { } point && isAllowed(point.Position)).MaxBy(s => s.PreviousStep!.Value.Position),
                steppable.Where(s => s.NextStep is { } point && isAllowed(point.Position)).MinBy(s => s.NextStep!.Value.Position));
    }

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

    internal static TracePosition? GetFlowsAfter(bool isPlaying, TracePosition? shown, TracePosition at, TracePosition? shownFlowsAfter)
        => !isPlaying || shown is not { } previous || previous > at ? null : previous == at ? shownFlowsAfter : previous;

    public void SelectPath(long? node)
    {
        PathName = node is { } start ? GetPathName(start) : "Query";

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

    partial void OnSelectedRootChanged(QueryTreeRoot? value) => Refresh();

    partial void OnIsFocusedChanged(bool value) => Refresh();

    partial void OnIsActivityVisibleChanged(bool value) => Refresh();

    partial void OnIsOffsetVisibleChanged(bool value) => Refresh();

    partial void OnIsLoadingChanged(bool value)
    {
        if (value)
        {
            return;
        }

        foreach (var waiter in LoadWaiters)
        {
            waiter.TrySetResult();
        }

        LoadWaiters.Clear();
    }

    private void OnIndicatorStepChanged(object? sender, TraceIndicatorStep<QueryTreeIndicatorTarget> step)
    {
        if (step.Playhead is { } point)
        {
            Navigator.MovePlayhead(point);
        }
    }

    private async Task LoadViewSettingsAsync()
    {
        if (Settings is null)
        {
            return;
        }

        IsActivityVisible = await Settings.ReadSettingAsync<bool>(ActivitySettingKey);

        IsOffsetVisible = await Settings.ReadSettingAsync<bool>(OffsetSettingKey);
    }

    private void SaveViewSetting(string key, bool isVisible)
    {
        if (Settings is not null)
        {
            _ = Settings.SaveSettingAsync(key, isVisible);
        }
    }

    private QueryTreeActivityBuilder GetActivityBuilder()
    {
        var (store, scale) = (History.Store, History.Scale);

        var (from, to, shutdown) = (History.WindowStart, History.WindowEnd, History.ShutdownStart);

        if (ActivityBuilder is { } builder && builder.Matches(store, scale, from, to, shutdown))
        {
            return builder;
        }

        ActivityBuilder = new QueryTreeActivityBuilder(store,
                                                       History.BufferPool,
                                                       scale,
                                                       from,
                                                       to,
                                                       shutdown,
                                                       History.GetAllocationColour,
                                                       History.GetCategoryColour);

        return ActivityBuilder;
    }

    private async Task LoadFieldSettingsAsync()
    {
        if (Settings is null
            || await Settings.ReadSettingAsync<Dictionary<string, QueryTreeFieldSetting>>(FieldSettingKey) is not { Count: > 0 } saved)
        {
            return;
        }

        FieldSettings = saved;

        FieldsVersion++;

        Refresh();
    }

    private TraceCompileFields GetFields()
        => FieldSettings.Count == 0
            ? TraceCompileFields.Default
            : new TraceCompileFields(FieldSettings.ToDictionary(s => s.Key, s => (IReadOnlySet<string>)s.Value.Shown.ToHashSet()),
                                     FieldSettings.ToDictionary(s => s.Key, s => (IReadOnlySet<string>)s.Value.Hidden.ToHashSet()));

    private QueryTreeFieldMenu? GetFieldMenu(TraceCompileTree tree, int root, TraceCompileSnapshotNode snapshot)
    {
        if (snapshot.LayoutClass.Length == 0)
        {
            return null;
        }

        var hasValue = snapshot.Headings.Count == 0 && (snapshot.IsData || snapshot.Properties.Any(p => p.IsValue));

        return new QueryTreeFieldMenu(() => GetFieldChoices(tree, root, snapshot, hasValue),
                                      field => ToggleField(tree, root, snapshot, hasValue, field),
                                      () => ResetFields(snapshot.LayoutClass));
    }

    private List<QueryTreeFieldChoice> GetFieldChoices(TraceCompileTree tree,
                                                       int root,
                                                       TraceCompileSnapshotNode snapshot,
                                                       bool hasValue)
    {
        var layoutClass = snapshot.LayoutClass;

        var setting = FieldSettings.GetValueOrDefault(layoutClass);

        var choices = tree.GetFieldChoices(layoutClass, root)
                          .Select(c => snapshot.UnusedFields.Contains(c.Name) ? c with { IsDefault = false } : c)
                          .ToList();

        if ((hasValue || setting?.Hidden.Contains(TraceCompileFields.ValueField) == true)
            && choices.TrueForAll(c => c.Name != TraceCompileFields.ValueField))
        {
            choices.Insert(0, new TraceCompileFieldChoice(TraceCompileFields.ValueField, true));
        }

        return [.. choices.OrderBy(c => c.Name != TraceCompileFields.ValueField)
                          .Select(c => new QueryTreeFieldChoice(c.Name,
                                                                c.IsDefault
                                                                    ? setting?.Hidden.Contains(c.Name) != true
                                                                    : setting?.Shown.Contains(c.Name) == true,
                                                                c.IsDefault))];
    }

    private void ToggleField(TraceCompileTree tree, int root, TraceCompileSnapshotNode snapshot, bool hasValue, string field)
    {
        if (GetFieldChoices(tree, root, snapshot, hasValue).FirstOrDefault(c => c.Name == field) is not { } choice)
        {
            return;
        }

        var layoutClass = snapshot.LayoutClass;

        var setting = FieldSettings.GetValueOrDefault(layoutClass) ?? new QueryTreeFieldSetting();

        var changes = choice.IsDefault ? setting.Hidden : setting.Shown;

        if (!changes.Remove(field))
        {
            changes.Add(field);

            (choice.IsDefault ? setting.Shown : setting.Hidden).Remove(field);
        }

        if (setting.Shown.Count + setting.Hidden.Count == 0)
        {
            FieldSettings.Remove(layoutClass);
        }
        else
        {
            FieldSettings[layoutClass] = setting;
        }

        SaveFieldSettings();
    }

    private void ResetFields(string layoutClass)
    {
        if (FieldSettings.Remove(layoutClass))
        {
            SaveFieldSettings();
        }
    }

    public void ResetAllFields()
    {
        if (FieldSettings.Count == 0)
        {
            return;
        }

        FieldSettings.Clear();

        SaveFieldSettings();
    }

    private void SaveFieldSettings()
    {
        FieldsVersion++;

        if (Settings is not null)
        {
            _ = Settings.SaveSettingAsync(FieldSettingKey, FieldSettings);
        }

        Refresh();
    }

    private string GetPathName(long start)
    {
        var route = Scene.Lineage.GetRoute(start);

        var fields = ShownFields.Where(f => route.Contains(f.Key)).Select(f => f.Value).Distinct().ToList();

        return fields.Count > 0
            ? string.Join(FieldSeparator, fields)
            : Scene.Nodes.SelectMany(n => n.Rows).FirstOrDefault(r => r.Node == start)?.Name
              ?? Scene.Nodes.FirstOrDefault(n => n.Id == start)?.Name
              ?? string.Empty;
    }

    [RelayCommand]
    private void PreviousRow() => MoveRow(false);

    [RelayCommand]
    private void NextRow() => MoveRow(true);

    [RelayCommand]
    private void PreviousInstruction() => PreviousInstructionStep?.Invoke();

    [RelayCommand]
    private void NextInstruction() => NextInstructionStep?.Invoke();

    private void MoveRow(bool isNext)
    {
        if (ShownTree is not { } tree || Playhead is not { } playhead || GetRunStage(tree) is not (>= 0 and var run))
        {
            return;
        }

        var current = playhead < tree.Stages[run].Span.From.Position && tree.RunPoint is { } first ? first.Position : playhead;

        if (GetRow(tree.RowPoints, current, isNext) is { } row)
        {
            Navigator.MovePlayhead(row);
        }
    }

    private void MoveToFirstRow(QueryTreeLoad load)
    {
        if (!IsOpening || load.Tree is null)
        {
            return;
        }

        IsOpening = false;

        if (IsExecution && load.Tree.RunPoint is { } first && Playhead != first.Position)
        {
            Navigator.MovePlayhead(first);
        }
    }

    private void ToggleNode(long node)
    {
        if (!CollapsedNodes.Remove(node))
        {
            CollapsedNodes.Add(node);
        }

        Refresh();
    }

    private void SetStart(long? node)
    {
        if (StartNode == node)
        {
            return;
        }

        StartNode = node;

        Refresh();
    }

    private void ToggleContainer(long container)
    {
        if (!CollapsedContainers.Remove(container))
        {
            CollapsedContainers.Add(container);
        }

        Refresh();
    }

    private void ToggleList(long owner, string field)
    {
        if (!ToggledLists.Remove((owner, field)))
        {
            ToggledLists.Add((owner, field));
        }

        Refresh();
    }

    private void ToggleRow(long node, int row)
    {
        if (!ToggledRows.Remove((node, row)))
        {
            ToggledRows.Add((node, row));
        }

        Refresh();
    }

    private void SetNodeExpanded(QueryTreeExpander expander, long node, bool isExpanded)
    {
        expander.SetNode(node, isExpanded, CollapsedNodes, ToggledRows);

        Refresh();
    }

    private void SetRowExpanded(QueryTreeExpander expander, long node, int row, bool isExpanded)
    {
        expander.SetRow(node, row, isExpanded, CollapsedNodes, ToggledRows);

        Refresh();
    }

    private void Apply(QueryTreeLoad load)
    {
        if (ShownTree is not null && !ReferenceEquals(ShownTree, load.Tree))
        {
            Indicator.Close(TraceIndicatorClose.Gone);

            CollapsedNodes.Clear();

            ToggledRows.Clear();

            ToggledLists.Clear();

            CollapsedContainers.Clear();

            DraggedWidths.Clear();

            StartNode = null;
        }

        var isNewTree = !ReferenceEquals(ShownTree, load.Tree);

        ShownTree = load.Tree;

        ShownPosition = load.Position;

        ShownFlowsAfter = load.FlowsAfter;

        ShownNames = load.Names;

        KeepFixedLayout(load.Fixed, isNewTree);

        ShownFields = load.Fields;

        PreviousInstructionStep = load.PreviousInstruction;

        NextInstructionStep = load.NextInstruction;

        Scene = load.Scene;

        Status = load.Status;

        EmptyText = load.Tree is not null ? string.Empty : Mode == QueryTreeMode.Execution ? NoExecution : NoCompilation;

        ChangeText = load.Change?.Text ?? string.Empty;

        ChangeColour = load.Change?.Colour ?? default;

        ActivityProgress = load.Progress;

        if (isNewTree)
        {
            Stages = GetStages(load.Tree);

            Roots = GetRoots(load.Tree, Stages);

            SelectedRoot = GetDefaultRoot(load.Tree, Roots);
        }

        if (isNewTree && load.Tree is not null)
        {
            ChangesChanged?.Invoke(this, EventArgs.Empty);
        }

        MoveToFirstRow(load);
    }

    private QueryTreeLoad Load(QueryTreeRequest request)
    {
        var trees = History.GetCompileTrees();

        var tree = trees.Count == 0 ? null : GetTree(trees, request.Playhead);

        var run = tree is null ? -1 : GetRunStage(tree);

        if (tree is null || Mode == QueryTreeMode.Execution && run < 0)
        {
            return new QueryTreeLoad(null,
                                     null,
                                     new Dictionary<long, string>(),
                                     QueryTreeScene.Empty,
                                     string.Empty,
                                     null,
                                     null,
                                     new Dictionary<long, string>());
        }

        var isSameTree = ReferenceEquals(tree, request.Tree);

        var root = Mode == QueryTreeMode.Execution ? run : isSameTree ? request.Root : TraceCompileTree.AllStages;

        var collapsedNodes = isSameTree ? request.CollapsedNodes : [];

        var toggledRows = isSameTree ? request.ToggledRows : [];

        var toggledLists = isSameTree ? request.ToggledLists : [];

        var collapsedContainers = isSameTree ? request.CollapsedContainers : [];

        var start = isSameTree ? request.Start : null;

        var draggedWidths = isSameTree ? request.DraggedWidths : new Dictionary<long, double>();

        var previous = isSameTree ? request.Position : null;

        var previousNames = isSameTree ? request.Names : new Dictionary<long, string>();

        var position = request.Playhead ?? tree.ToPosition;

        if (Mode == QueryTreeMode.Execution && position < tree.Stages[run].Span.From.Position)
        {
            position = tree.RunPoint?.Position ?? tree.Stages[run].Span.From.Position;
        }

        if (Mode == QueryTreeMode.Compilation && run >= 0 && GetCompilationEnd(tree, run) is var end && position > end)
        {
            position = end;
        }

        var flowsAfter = IsExecution ? GetFlowsAfter(request.IsPlaying, previous, tree.Clamp(position, root), request.FlowsAfter) : null;

        var parts = BuildParts(tree,
                               root,
                               position,
                               previous,
                               previousNames,
                               collapsedNodes,
                               toggledRows,
                               toggledLists,
                               collapsedContainers,
                               request.Fields,
                               request.Activity,
                               request.IsOffsetVisible,
                               start,
                               request.Focus,
                               flowsAfter);

        SetDraggedWidths(parts.Items, draggedWidths);

        var fixedLayout = Mode == QueryTreeMode.Execution && request.Focus is null
            ? GetFixedLayout(tree,
                             root,
                             parts.At,
                             request.Fixed,
                             collapsedNodes,
                             toggledRows,
                             toggledLists,
                             collapsedContainers,
                             request.Fields,
                             request.FieldsVersion,
                             draggedWidths,
                             request.Activity,
                             request.IsOffsetVisible,
                             start)
            : null;

        var scene = fixedLayout is null
            ? QueryTreeLayout.Build(parts.Items, parts.Unit, parts.Links, tree.GetDirection(root), parts.Lineage)
            : QueryTreeLayout.Place(fixedLayout.Scene, parts.Items.Select(i => i.Node), parts.Lineage);

        if (Mode == QueryTreeMode.Compilation)
        {
            scene = WithoutValues(scene);
        }

        return new QueryTreeLoad(tree,
                                 parts.At,
                                 parts.Names,
                                 scene,
                                 GetStatus(tree, parts.At),
                                 IsCompilation ? GetChange(tree, parts.At) : null,
                                 fixedLayout,
                                 parts.Fields)
        {
            PreviousInstruction = parts.PreviousInstruction,
            NextInstruction = parts.NextInstruction,
            Progress = request.Activity?.GetProgress(parts.At) ?? 0,
            FlowsAfter = flowsAfter
        };
    }

    private void KeepFixedLayout(QueryTreeFixedLayout? layout, bool isNewTree)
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

    private QueryTreeFixedLayout? GetFixedLayout(TraceCompileTree tree,
                                                 int root,
                                                 TracePosition at,
                                                 IReadOnlyList<QueryTreeFixedLayout> known,
                                                 HashSet<long> collapsedNodes,
                                                 HashSet<(long Node, int Row)> toggledRows,
                                                 HashSet<(long Owner, string Field)> toggledLists,
                                                 HashSet<long> collapsedContainers,
                                                 TraceCompileFields fields,
                                                 int fieldsVersion,
                                                 IReadOnlyDictionary<long, double> draggedWidths,
                                                 QueryTreeActivityBuilder? activity,
                                                 bool isOffsetVisible,
                                                 long? start)
    {
        if (tree.Stages.FirstOrDefault(s => s.Role == TraceStageRole.Run) is not { } run || at < run.Span.From.Position)
        {
            return null;
        }

        var position = tree.GetLayoutPoint(at)?.Position ?? run.Span.From.Position;

        var isActivityVisible = activity is not null;

        if (known.FirstOrDefault(f => f.FieldsVersion == fieldsVersion
                                      && IsSameWidths(f.DraggedWidths, draggedWidths)
                                      && f.Position == position
                                      && f.IsActivityVisible == isActivityVisible
                                      && f.IsOffsetVisible == isOffsetVisible
                                      && f.Start == start
                                      && f.Matches(tree, root, collapsedNodes, toggledRows, toggledLists, collapsedContainers)) is { } found)
        {
            return found;
        }

        var parts = BuildParts(tree,
                               root,
                               position,
                               null,
                               new Dictionary<long, string>(),
                               collapsedNodes,
                               toggledRows,
                               toggledLists,
                               collapsedContainers,
                               fields,
                               activity,
                               isOffsetVisible,
                               start);

        SetDraggedWidths(parts.Items, draggedWidths);

        var scene = QueryTreeLayout.Build(parts.Items, parts.Unit, parts.Links, tree.GetDirection(root), parts.Lineage);

        return new QueryTreeFixedLayout(tree, root, collapsedNodes, toggledRows, toggledLists, collapsedContainers, scene)
        {
            FieldsVersion = fieldsVersion,
            DraggedWidths = draggedWidths,
            Position = position,
            IsActivityVisible = isActivityVisible,
            IsOffsetVisible = isOffsetVisible,
            Start = start
        };
    }

    private static void SetDraggedWidths(List<QueryTreeLayoutItem> items, IReadOnlyDictionary<long, double> draggedWidths)
    {
        foreach (var item in items)
        {
            item.Node.DraggedWidth = draggedWidths.TryGetValue(item.Node.Id, out var width) ? width : null;
        }
    }

    private static bool IsSameWidths(IReadOnlyDictionary<long, double> first, IReadOnlyDictionary<long, double> second)
        => first.Count == second.Count && first.All(w => second.TryGetValue(w.Key, out var width) && width == w.Value);

    private QueryTreeParts BuildParts(TraceCompileTree tree,
                                      int root,
                                      TracePosition position,
                                      TracePosition? previous,
                                      IReadOnlyDictionary<long, string> previousNames,
                                      HashSet<long> collapsedNodes,
                                      HashSet<(long Node, int Row)> toggledRows,
                                      HashSet<(long Owner, string Field)> toggledLists,
                                      HashSet<long> collapsedContainers,
                                      TraceCompileFields fields,
                                      QueryTreeActivityBuilder? activity,
                                      bool isOffsetVisible,
                                      long? start,
                                      long? focus = null,
                                      TracePosition? flowsAfter = null)
    {
        var treeSnapshot = tree.GetSnapshot(position, root, fields, History.Labels, flowsAfter);

        var at = treeSnapshot.Position;

        var started = start is { } startNode ? QueryTreeStart.Apply(treeSnapshot.Nodes, startNode) : treeSnapshot.Nodes;

        var snapshots = focus is { } path ? QueryTreeFocus.Apply(started, path) : started;

        var owners = GetOwners(snapshots);

        var nodeSnapshots = snapshots.Where(n => !IsEmbedded(n)).ToList();

        var plan = QueryTreeRowPlan.Build(snapshots,
                                          (n, depth, index, name) => CreateRow(n,
                                                                               depth,
                                                                               index,
                                                                               name,
                                                                               at,
                                                                               previous,
                                                                               GetFieldMenu(tree, root, n)),
                                          GetOperatorName,
                                          toggledLists,
                                          ToggleList,
                                          a => GetOpen(a, at),
                                          isOffsetVisible);

        var anchored = nodeSnapshots.Where(n => plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                                    .ToLookup(n => (Node: owners[n.Key].Node, Row: plan.Anchors[n.Key]), n => n.Key);

        var collapsedByDefault = nodeSnapshots.Where(n => n.IsCollapsed && plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                                              .Select(n => (owners[n.Key].Node, plan.Anchors[n.Key]))
                                              .ToHashSet();

        var collapsedRows = collapsedByDefault.Concat(toggledRows)
                                              .Where(r => collapsedByDefault.Contains(r) != toggledRows.Contains(r))
                                              .ToHashSet();

        var hidden = nodeSnapshots.Where(n => plan.Anchors.TryGetValue(n.Key, out var row)
                                              && collapsedRows.Contains((owners[n.Key].Node, row)))
                                  .Select(n => n.Key)
                                  .ToHashSet();

        var containerNodes = nodeSnapshots.Select(n => (n.Key, owners[n.Key].Node, IsContainerRoot(n))).ToList();

        var (inside, moved) = QueryTreeCollapse.GetContainerCollapse(containerNodes, collapsedContainers);

        hidden.UnionWith(inside);

        long GetParent(TraceCompileSnapshotNode snapshot)
            => moved.TryGetValue(snapshot.Key, out var container) ? container : owners[snapshot.Key].Node;

        var collapse = QueryTreeCollapse.Build(nodeSnapshots.Select(n => GetCollapseItem(n, GetParent(n), at, previous)).ToList(),
                                               collapsedNodes,
                                               hidden);

        var allLinks = snapshots.Where(n => n.Links.Count > 0)
                                .SelectMany(n => n.Links.Select(t => GetLink(n, t, owners, plan)))
                                .ToList();

        var linkedRows = GetLinkedRows(anchored, plan, allLinks);

        var expander = new QueryTreeExpander(collapse, linkedRows.ToLookup(r => r.Node, r => r.Row), anchored, collapsedByDefault);

        var items = new List<QueryTreeLayoutItem>();

        foreach (var snapshot in nodeSnapshots.Where(n => collapse.IsVisible(n.Key)))
        {
            var nodeRows = plan.Rows.GetValueOrDefault(snapshot.Key) ?? new List<QueryTreeRow>();

            var node = CreateNode(tree,
                                  snapshot,
                                  at,
                                  previous,
                                  previousNames,
                                  collapse,
                                  expander,
                                  nodeRows,
                                  collapsedContainers,
                                  GetFieldMenu(tree, root, snapshot),
                                  activity is null ? null : GetActivity(activity, snapshot, at),
                                  start);

            var isMoved = moved.ContainsKey(snapshot.Key);

            items.Add(new QueryTreeLayoutItem(node,
                                              GetParent(snapshot),
                                              false,
                                              isMoved ? -1 : plan.Anchors.GetValueOrDefault(snapshot.Key, -1),
                                              !isMoved && snapshot.IsOwned,
                                              !isMoved && snapshot.IsOwned && snapshot.IsInput));
        }

        var names = snapshots.Where(n => !n.IsStage).ToDictionary(n => n.Key, n => n.Name);

        MarkLinkedRows(plan, linkedRows, collapsedRows, expander);

        var shownSnapshots = nodeSnapshots.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

        (long Node, int Row) GetShown(long node, int row)
        {
            while (!collapse.IsVisible(node) && shownSnapshots.TryGetValue(node, out var snapshot))
            {
                row = moved.ContainsKey(node) ? -1 : plan.Anchors.GetValueOrDefault(node, -1);

                node = GetParent(snapshot);
            }

            return (node, collapsedContainers.Contains(node) ? -1 : row);
        }

        var links = allLinks.Where(l => !collapsedRows.Contains((l.Source, l.Row)))
                            .Concat(snapshots.SelectMany(n => n.Fills.Select(t => GetFillLink(n, t))))
                            .Select(l => GetShownLink(l, GetShown))
                            .OfType<QueryTreeLink>()
                            .ToList();

        var lineage = new QueryTreeLineage(snapshots.Where(n => n.Sources.Count > 0)
                                                    .DistinctBy(n => n.Key)
                                                    .ToDictionary(n => n.Key, n => n.Sources),
                                           snapshots.Where(n => n.Via.Count > 0)
                                                    .DistinctBy(n => n.Key)
                                                    .ToDictionary(n => n.Key, n => n.Via))
        {
            Updated = [.. snapshots.Where(n => n.IsUpdated).Select(n => n.Key).Distinct()],
            Fed = [.. snapshots.Where(n => n.IsFed).Select(n => n.Key)],
            IdleLinks = [.. snapshots.SelectMany(n => n.IdleFills.Select(t => (n.Key, t)))],
            IdleNodes = [.. snapshots.Where(n => n.IdleRoot is not null).Select(n => n.Key)]
        };

        var (previousInstruction, nextInstruction) = GetInstructionSteps(tree, root, nodeSnapshots);

        return new QueryTreeParts(items, links, names, treeSnapshot.Unit, at, lineage, GetFields(snapshots))
        {
            PreviousInstruction = previousInstruction,
            NextInstruction = nextInstruction
        };
    }

    private (Action? Previous, Action? Next) GetInstructionSteps(TraceCompileTree tree,
                                                                 int root,
                                                                 List<TraceCompileSnapshotNode> snapshots)
    {
        var (previous, next) = GetNearestSteps(snapshots, p => IsInRun(tree, p));

        return (previous is null ? null : GetStep(tree, previous, previous.PreviousStep, GetFieldMenu(tree, root, previous)),
                next is null ? null : GetStep(tree, next, next.NextStep, GetFieldMenu(tree, root, next)));
    }

    private static Dictionary<long, string> GetFields(IReadOnlyList<TraceCompileSnapshotNode> snapshots)
    {
        var detached = snapshots.Where(n => n.IsDetached).Select(n => n.Key).ToHashSet();

        return snapshots.Where(n => detached.Contains(n.Parent)).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Title);
    }

    private static bool IsContainerRoot(TraceCompileSnapshotNode snapshot)
        => (snapshot.Container ?? snapshot.PanelRoot) == snapshot.Key;

    private static List<(long Node, int Row)> GetLinkedRows(ILookup<(long Node, int Row), long> anchored,
                                                            QueryTreeRowPlan plan,
                                                            List<QueryTreeLink> links)
        => anchored.Select(a => a.Key)
                   .Concat(links.Where(l => l.Row >= 0).Select(l => (Node: l.Source, l.Row)))
                   .Distinct()
                   .Where(r => plan.Rows.TryGetValue(r.Node, out var rows) && r.Row < rows.Count)
                   .ToList();

    private void MarkLinkedRows(QueryTreeRowPlan plan,
                                List<(long Node, int Row)> linkedRows,
                                HashSet<(long Node, int Row)> collapsedRows,
                                QueryTreeExpander expander)
    {
        foreach (var (node, row) in linkedRows)
        {
            var rows = plan.Rows[node];

            rows[row].IsLinked = true;

            rows[row].IsCollapsed = collapsedRows.Contains((node, row));

            rows[row].Toggle = () => ToggleRow(node, row);

            rows[row].ExpandAll = () => SetRowExpanded(expander, node, row, true);

            rows[row].CollapseAll = () => SetRowExpanded(expander, node, row, false);
        }
    }

    private static TraceCompileTree GetTree(IReadOnlyList<TraceCompileTree> trees, TracePosition? playhead)
    {
        if (playhead is not { } position)
        {
            return trees[0];
        }

        return trees.LastOrDefault(t => t.FromPosition <= position) ?? trees[0];
    }

    private static Dictionary<long, (long Node, int Depth)> GetOwners(IReadOnlyList<TraceCompileSnapshotNode> snapshots)
    {
        var owners = new Dictionary<long, (long Node, int Depth)>();

        var embedded = snapshots.Where(IsEmbedded).Select(n => n.Key).ToHashSet();

        foreach (var snapshot in snapshots)
        {
            if (!embedded.Contains(snapshot.Parent) || !owners.TryGetValue(snapshot.Parent, out var parent))
            {
                owners[snapshot.Key] = (snapshot.Parent, 0);
            }
            else
            {
                owners[snapshot.Key] = (parent.Node, IsEmbedded(snapshot) ? parent.Depth + 1 : 0);
            }
        }

        return owners;
    }

    private static bool IsEmbedded(TraceCompileSnapshotNode snapshot) => snapshot.Type == TraceCompileNodeType.EmbeddedObject;

    private static QueryTreeLink GetLink(TraceCompileSnapshotNode snapshot,
                                         long target,
                                         Dictionary<long, (long Node, int Depth)> owners,
                                         QueryTreeRowPlan plan)
    {
        var node = IsEmbedded(snapshot) ? owners[snapshot.Key].Node : snapshot.Key;

        var row = plan.LinkAnchors.TryGetValue((snapshot.Key, target), out var anchor)
            ? anchor
            : plan.EmbeddedRows.GetValueOrDefault(snapshot.Key, -1);

        var (targetRow, targetNode) = GetTargetRow(snapshot, target, owners, plan);

        return new(node, row, target, TargetRow: targetRow, From: GetRowNode(plan, node, row) ?? snapshot.Key, To: targetNode);
    }

    internal static (int Row, long Node) GetTargetRow(TraceCompileSnapshotNode snapshot,
                                                      long target,
                                                      Dictionary<long, (long Node, int Depth)> owners,
                                                      QueryTreeRowPlan plan)
    {
        var rows = snapshot.Sources.Where(s => s != target && owners.TryGetValue(s, out var owner) && owner.Node == target)
                                   .Select(s => (Row: plan.EmbeddedRows.GetValueOrDefault(s, -1), Node: s))
                                   .Where(r => r.Row >= 0)
                                   .DistinctBy(r => r.Row)
                                   .ToList();

        return rows.Count == 1 ? rows[0] : (-1, target);
    }

    private static long? GetRowNode(QueryTreeRowPlan plan, long node, int row)
        => row >= 0 && plan.Rows.TryGetValue(node, out var rows) && row < rows.Count ? rows[row].Node : null;

    internal static QueryTreeLink? GetShownLink(QueryTreeLink link, Func<long, int, (long Node, int Row)> getShown)
    {
        var (source, row) = getShown(link.Source, link.Row);

        var (target, targetRow) = getShown(link.Target, link.TargetRow);

        return source == target ? null : link with { Source = source, Row = row, Target = target, TargetRow = targetRow };
    }

    private static QueryTreeLink GetFillLink(TraceCompileSnapshotNode snapshot, long target)
        => new(snapshot.Key, -1, target, true, snapshot.FillLabels.GetValueOrDefault(target), From: snapshot.Key, To: target);

    private static QueryTreeCollapseItem GetCollapseItem(TraceCompileSnapshotNode snapshot,
                                                         long parent,
                                                         TracePosition at,
                                                         TracePosition? previous)
        => new(snapshot.Key, parent, !snapshot.IsStage && IsNew(snapshot.FromPosition, at, previous));

    private static IReadOnlyList<QueryTreeStage> GetStages(TraceCompileTree? tree)
        => tree is null
            ? new List<QueryTreeStage>()
            : tree.Stages
                  .Select((s, i) => (Stage: s, Index: i))
                  .Where(s => s.Stage.Role != TraceStageRole.Compilation)
                  .Select(s => new QueryTreeStage(s.Stage.Name, tree.GetResultPoint(s.Index), s.Index))
                  .ToList();

    private static QueryTreeRoot? GetDefaultRoot(TraceCompileTree? tree, IReadOnlyList<QueryTreeRoot> roots)
        => roots.FirstOrDefault(r => tree is not null && r.Stage >= 0 && tree.Stages[r.Stage].Role == TraceStageRole.Run)
           ?? roots.FirstOrDefault();

    private List<QueryTreeRoot> GetRoots(TraceCompileTree? tree, IReadOnlyList<QueryTreeStage> stages)
    {
        if (tree is null || stages.Count == 0)
        {
            return [];
        }

        var run = GetRunStage(tree);

        if (Mode == QueryTreeMode.Execution)
        {
            return [.. stages.Where(s => s.Stage == run).Select(s => new QueryTreeRoot(s.Name, s.Stage))];
        }

        var runStart = run >= 0 ? tree.Stages[run].Span.From.Position : (TracePosition?)null;

        return
        [
            new QueryTreeRoot(AllStagesName, TraceCompileTree.AllStages),
            .. stages.Where(s => runStart is not { } start || tree.Stages[s.Stage].Span.From.Position < start)
                     .Select(s => new QueryTreeRoot(s.Name, s.Stage))
        ];
    }

    private static int GetRunStage(TraceCompileTree tree)
        => Enumerable.Range(0, tree.Stages.Count).FirstOrDefault(i => tree.Stages[i].Role == TraceStageRole.Run, -1);

    private static TracePosition GetCompilationEnd(TraceCompileTree tree, int run)
    {
        var start = tree.Stages[run].Span.From.Position;

        var ends = tree.Stages.Select(s => s.Span.To.Position).Where(p => p <= start).ToList();

        return ends.Count > 0 ? ends.Max() : start;
    }

    private static QueryTreeScene WithoutValues(QueryTreeScene scene)
        => new(scene.Nodes, scene.Lines, scene.Connections, scene.Hops, scene.Width, scene.Height, scene.Focus)
        {
            Containers = scene.Containers,
            Labels = scene.Labels,
            ValuesHidden = scene.Nodes.Select(n => n.Id).ToHashSet(),
            Branches = scene.Branches,
            Links = scene.Links
        };

    private static bool IsLive(TraceCompileTree tree, int stage, TracePosition at)
        => tree.Stages[stage].Span.From.Position <= at && at < tree.Stages[stage].Span.To.Position;

    private Action? GetOpen(ulong address, TracePosition at)
        => History.Store.GetBlock(address, at) is >= 0 and var block ? () => ShowMemory(block, address, at) : null;

    private QueryTreeRow CreateRow(TraceCompileSnapshotNode snapshot,
                                   int depth,
                                   string? index,
                                   string? name,
                                   TracePosition at,
                                   TracePosition? previous,
                                   QueryTreeFieldMenu? fieldMenu)
    {
        var block = History.Store.GetBlock(snapshot.Address, at);

        var detail = name is null ? snapshot.Detail : snapshot.Value ?? snapshot.Title;

        return new QueryTreeRow
        {
            Index = index ?? string.Empty,
            Name = name ?? snapshot.Title,
            Detail = detail,
            ValueName = detail == snapshot.Value ? snapshot.ValueName : null,
            Cells = [.. snapshot.Cells.Select(c => new QueryTreeCell(c.Value,
                                                                     c.Address is not null,
                                                                     c.Address is > 0 and var address ? GetOpen(address, at) : null,
                                                                     c.IsId))],
            Depth = depth,
            IsData = snapshot.IsData && detail == snapshot.Value,
            IsHeld = snapshot.IsHeld && (!snapshot.IsData || detail == snapshot.Value),
            Node = snapshot.Key,
            ToolTip = string.Join(Environment.NewLine, GetToolTipLines(snapshot, null).Where(l => l.Length > 0)),
            IsNew = IsNew(snapshot.FromPosition, at, previous),
            IsCurrent = snapshot.IsCurrent,
            IsOutput = snapshot.IsOutput,
            Open = block >= 0 ? () => ShowMemory(block, snapshot.Address, at) : null,
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null,
            FieldMenu = fieldMenu
        };
    }

    private string? GetOperatorName(TraceCompileSnapshotNode snapshot)
        => snapshot.Type == TraceCompileNodeType.Iterator && History.GetPlanNode(snapshot.Address) is { } plan
            ? GetOperatorName(plan)
            : null;

    private static string GetOperatorName(PlanNode plan) => $"{plan.PhysicalOperator} (Node {plan.NodeId})";

    private PlanNode? GetProfiledOperator(ulong address)
        => History.GetIteratorBlock(address) is >= 0 and var block
           && History.GetIteratorTarget(block) is { Type: IteratorTargetType.ProfilingIterator }
            ? History.GetPlanNode(address)
            : null;

    private QueryTreeNode CreateNode(TraceCompileTree tree,
                                     TraceCompileSnapshotNode snapshot,
                                     TracePosition at,
                                     TracePosition? previous,
                                     IReadOnlyDictionary<long, string> previousNames,
                                     QueryTreeCollapse collapse,
                                     QueryTreeExpander expander,
                                     IReadOnlyList<QueryTreeRow> rows,
                                     HashSet<long> collapsedContainers,
                                     QueryTreeFieldMenu? fieldMenu,
                                     QueryTreeActivity? activity,
                                     long? start)
    {
        Action? setStart = snapshot.Key == start ? null : () => SetStart(snapshot.Key);

        Action? clearStart = start is null ? null : () => SetStart(null);

        if (snapshot.IsStage)
        {
            var stage = tree.Stages[snapshot.Stage];

            return new QueryTreeNode
            {
                Id = snapshot.Key,
                Name = snapshot.Title,
                Detail = snapshot.Detail,
                ToolTip = string.Join(Environment.NewLine, snapshot.Title, stage.Node.Symbol),
                IsStage = true,
                IsActive = IsLive(tree, snapshot.Stage, at),
                Open = () => Navigator.ZoomToCall(stage.Node, stage.Span.CallIndex),
                SetStart = setStart,
                ClearStart = clearStart
            };
        }

        var block = History.Store.GetBlock(snapshot.Address, at);

        var isCollapsed = collapse.IsCollapsed(snapshot.Key);

        var wasName = previousNames.TryGetValue(snapshot.Key, out var name) && name != snapshot.Name ? name : null;

        var isNew = IsNew(snapshot.FromPosition, at, previous)
                    || wasName is not null
                    || rows.Any(r => r.IsNew)
                    || (isCollapsed && collapse.HasNewInside(snapshot.Key));

        var plan = GetProfiledOperator(snapshot.Address);

        return new QueryTreeNode
        {
            Id = snapshot.Key,
            Name = snapshot.Title,
            Detail = snapshot.Detail,
            Operator = plan is not null ? GetOperatorName(plan) : snapshot.PanelRoot == snapshot.Key ? snapshot.Panel : null,
            OperatorIcon = plan is null ? null : PlanIconResolver.GetAssetName(plan),
            Rows = rows,
            Activity = activity,
            Panel = snapshot.PanelRoot,
            Container = snapshot.Container ?? (plan is null ? null : snapshot.Key),
            Align = snapshot.Align,
            Badges = GetBadges(snapshot.Name),
            ToolTip = string.Join(Environment.NewLine, GetToolTipLines(snapshot, wasName).Where(l => l.Length > 0)),
            IsNew = isNew,
            IsCollapsed = isCollapsed,
            IsOutside = snapshot.IsOutside,
            IsIdle = snapshot.IdleRoot == snapshot.Key,
            IsObjectLink = snapshot.IsObjectLink,
            IsBottomRight = snapshot.IsBottomRight,
            IsData = QueryTreeRowPlan.IsData(snapshot),
            IsHeld = QueryTreeRowPlan.IsHeld(snapshot),
            Open = block >= 0 ? () => ShowMemory(block, snapshot.Address, at) : null,
            Toggle = collapse.HasChildren(snapshot.Key) ? () => ToggleNode(snapshot.Key) : null,
            ExpandAll = expander.HasToggles(snapshot.Key) ? () => SetNodeExpanded(expander, snapshot.Key, true) : null,
            CollapseAll = expander.HasToggles(snapshot.Key) ? () => SetNodeExpanded(expander, snapshot.Key, false) : null,
            ToggleContainer = IsContainerRoot(snapshot) ? () => ToggleContainer(snapshot.Key) : null,
            SetStart = setStart,
            ClearStart = clearStart,
            IsContainerCollapsed = collapsedContainers.Contains(snapshot.Key),
            IsSteppable = IsExecution && snapshot.IsSteppable,
            StepBack = GetStep(tree, snapshot, snapshot.PreviousStep, fieldMenu),
            Step = GetStep(tree, snapshot, snapshot.NextStep, fieldMenu),
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null,
            FieldMenu = fieldMenu
        };
    }

    private static QueryTreeActivity? GetActivity(QueryTreeActivityBuilder builder, TraceCompileSnapshotNode snapshot, TracePosition at)
        => snapshot.IsStage || snapshot.IsOutside
            ? null
            : builder.GetActivity(snapshot.Address, snapshot.ObjectSize, snapshot.FieldAddress, at);

    private Action? GetStep(TraceCompileTree tree, TraceCompileSnapshotNode snapshot, TracePoint? point, QueryTreeFieldMenu? fieldMenu)
        => IsExecution && point is { } found && IsInRun(tree, found.Position)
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

    private static bool IsInRun(TraceCompileTree tree, TracePosition position)
        => GetRunStage(tree) is >= 0 and var run && position >= tree.Stages[run].Span.From.Position;

    private static string[] GetToolTipLines(TraceCompileSnapshotNode snapshot, string? wasName)
        =>
        [
            snapshot.Title,
            snapshot.ObjectClass != snapshot.Name ? snapshot.ObjectClass : string.Empty,
            snapshot.Value is { } value ? ValuePrefix + value : string.Empty,
            snapshot.ValueType is { } valueType ? TypePrefix + valueType : string.Empty,
            wasName is null ? string.Empty : WasPrefix + wasName,
            snapshot.Address == 0 ? string.Empty : GetAddressText(snapshot.Address),
            snapshot.FromPosition.IsKnown ? ConstructedAtPrefix + snapshot.FromPosition : string.Empty
        ];

    private QueryTreeBadge[] GetBadges(string className)
        => Badges.GetOrAdd(className,
                           c => [.. ObjectCategoryTable.Default
                                                       .GetBadges(c)
                                                       .Select(b => new QueryTreeBadge(b.Name,
                                                                                       ObjectBadgeBrush.GetColour(b.Stage,
                                                                                                                  b.Index,
                                                                                                                  b.Count)))]);

    private static string GetStatus(TraceCompileTree tree, TracePosition at)
    {
        var path = new List<string>();

        for (var stage = tree.GetStage(at); stage >= 0; stage = tree.GetStageParent(stage))
        {
            path.Insert(0, tree.Stages[stage].Name);
        }

        return string.Join(StageSeparator, path);
    }

    private QueryTreeChange? GetChange(TraceCompileTree tree, TracePosition at)
        => tree.GetLatestChange(at) is { } change
            ? new QueryTreeChange(History.GetWriterLabel(change.ReplayNodeIndex), History.GetCategoryColour(change.ReplayNodeIndex))
            : null;

    private static bool IsNew(TracePosition position, TracePosition at, TracePosition? previous)
        => previous is { } from && from < at && position.IsKnown && from < position && position <= at;

    private static string GetAddressText(ulong address) => $"0x{address:X16}";

    private sealed record QueryTreeRequest(TracePosition? Playhead,
                                           TraceCompileTree? Tree,
                                           TracePosition? Position,
                                           IReadOnlyDictionary<long, string> Names,
                                           HashSet<long> CollapsedNodes,
                                           HashSet<(long Node, int Row)> ToggledRows,
                                           HashSet<(long Owner, string Field)> ToggledLists,
                                           HashSet<long> CollapsedContainers,
                                           int Root,
                                           List<QueryTreeFixedLayout> Fixed,
                                           long? Start,
                                           long? Focus,
                                           TraceCompileFields Fields,
                                           int FieldsVersion,
                                           IReadOnlyDictionary<long, double> DraggedWidths,
                                           QueryTreeActivityBuilder? Activity,
                                           bool IsOffsetVisible,
                                           TracePosition? FlowsAfter,
                                           bool IsPlaying);

    private sealed record QueryTreeLoad(TraceCompileTree? Tree,
                                        TracePosition? Position,
                                        IReadOnlyDictionary<long, string> Names,
                                        QueryTreeScene Scene,
                                        string Status,
                                        QueryTreeChange? Change,
                                        QueryTreeFixedLayout? Fixed,
                                        IReadOnlyDictionary<long, string> Fields)
    {
        public Action? PreviousInstruction { get; init; }

        public Action? NextInstruction { get; init; }

        public double Progress { get; init; }

        public TracePosition? FlowsAfter { get; init; }
    }

    private sealed record QueryTreeParts(List<QueryTreeLayoutItem> Items,
                                         List<QueryTreeLink> Links,
                                         Dictionary<long, string> Names,
                                         int Unit,
                                         TracePosition At,
                                         QueryTreeLineage Lineage,
                                         Dictionary<long, string> Fields)
    {
        public Action? PreviousInstruction { get; init; }

        public Action? NextInstruction { get; init; }
    }

    private sealed record QueryTreeFixedLayout(TraceCompileTree Tree,
                                               int Root,
                                               HashSet<long> CollapsedNodes,
                                               HashSet<(long Node, int Row)> ToggledRows,
                                               HashSet<(long Owner, string Field)> ToggledLists,
                                               HashSet<long> CollapsedContainers,
                                               QueryTreeScene Scene)
    {
        public int FieldsVersion { get; init; }

        public IReadOnlyDictionary<long, double> DraggedWidths { get; init; } = new Dictionary<long, double>();

        public TracePosition Position { get; init; }

        public bool IsActivityVisible { get; init; }

        public bool IsOffsetVisible { get; init; }

        public long? Start { get; init; }

        public bool Matches(TraceCompileTree tree,
                            int root,
                            HashSet<long> collapsedNodes,
                            HashSet<(long Node, int Row)> toggledRows,
                            HashSet<(long Owner, string Field)> toggledLists,
                            HashSet<long> collapsedContainers)
            => ReferenceEquals(Tree, tree)
               && Root == root
               && CollapsedNodes.SetEquals(collapsedNodes)
               && ToggledRows.SetEquals(toggledRows)
               && ToggledLists.SetEquals(toggledLists)
               && CollapsedContainers.SetEquals(collapsedContainers);
    }

    private sealed record QueryTreeChange(string Text, Windows.UI.Color Colour);
}
