using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.Query.FullTrace.Tree;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.Plans.Model;
using InternalsViewer.UI.App.Controls.Query.Plan;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Helpers.Trace;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

public abstract partial class SnapshotTreeViewModel : ObservableObject
{
    private const string StageSeparator = " › ";

    private const string CallSeparator = " › ";

    private const double CallBoxLightening = 0.85;

    private const string WasPrefix = "Was ";

    private const string ConstructedAtPrefix = "Constructed at ";

    private const string ValuePrefix = "Value: ";

    private const string TypePrefix = "Type: ";

    private const int LoadInterval = 30;

    private const string FieldSettingKey = "QueryTreeObjectFields";

    private const string ActivitySettingKey = "QueryTreeActivityBar";

    private const string OffsetSettingKey = "QueryTreeOffsets";

    private const string CurrentCallSettingKey = "QueryTreeCurrentCall";

    private const string ObjectCurrentCallSettingKey = "QueryTreeObjectCurrentCalls";

    private const string NoScopeText = "Not Present at the Playhead";

    private const string CallsText = "Calls";

    private const string ArgumentsText = "Arguments";

    private const string ReturnText = "Return";

    private const string CurrentCallText = "Current Call";

    [ObservableProperty]
    private QueryTreeScene _scene = QueryTreeScene.Empty;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private string _emptyText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _isLoaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    [NotifyPropertyChangedFor(nameof(BusyText))]
    private bool _isTraceLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BusyText))]
    private string? _traceStatus;

    [ObservableProperty]
    private bool _isActivityVisible;

    [ObservableProperty]
    private bool _isOffsetVisible;

    [ObservableProperty]
    private bool _isCurrentCallVisible;

    [ObservableProperty]
    private double _activityProgress;

    private protected SnapshotTreeViewModel(MemoryHistoryViewModel history,
                                            ITraceNavigator navigator,
                                            Action<int, ulong, TracePosition> showMemory,
                                            SettingsService? settings,
                                            UserLayoutStore? userLayouts,
                                            SnapshotTreeTab? scope = null)
    {
        History = history;

        Scope = scope;

        Settings = settings;

        UserLayouts = userLayouts;

        Navigator = navigator;

        ShowMemory = showMemory;

        Loader = new PlayheadLoader<SnapshotTreeLoad>(TimeSpan.FromMilliseconds(LoadInterval), Apply, b => IsLoading = b);

        Indicator.StepChanged += OnIndicatorStepChanged;

        _ = LoadFieldSettingsAsync();

        _ = LoadViewSettingsAsync();

        _ = LoadTemplateSettingsAsync();
    }

    public event EventHandler<SnapshotTreeTab>? TabRequested;

    public abstract string Title { get; }

    public TraceIndicatorState<QueryTreeIndicatorTarget> Indicator { get; } = new();

    public ILogger LayoutLogger { get; init; } = NullLogger.Instance;

    public TraceTree? Tree { get; private set; }

    public bool IsBusy => IsTraceLoading || (IsLoading && !IsLoaded);

    public string BusyText => IsTraceLoading ? TraceStatus ?? string.Empty : LoadingText;

    public TracePosition? Position { get; private set; }

    private protected MemoryHistoryViewModel History { get; }

    private protected ITraceNavigator Navigator { get; }

    private protected SettingsService? Settings { get; }

    private protected TracePosition? Playhead { get; private set; }

    private protected abstract string NoTreeText { get; }

    private protected abstract string LoadingText { get; }

    private protected SnapshotTreeTab? Scope { get; }

    private protected virtual bool CanOpenTabs => false;

    private protected virtual bool HasData => false;

    private UserLayoutStore? UserLayouts { get; }

    private Dictionary<string, SnapshotTreeFieldSetting> FieldSettings { get; set; } = [];

    private Dictionary<string, bool> CurrentCallSettings { get; set; } = [];

    private SnapshotTreeSessionFields SessionFields { get; } = new();

    private int FieldsVersion { get; set; }

    private Action<int, ulong, TracePosition> ShowMemory { get; }

    private PlayheadLoader<SnapshotTreeLoad> Loader { get; }

    private TracePosition? FlowsAfter { get; set; }

    private IReadOnlyDictionary<long, string> Names { get; set; } = new Dictionary<long, string>();

    private QueryTreeExpander? Expander { get; set; }

    private SnapshotTreeViewState State { get; } = new();

    private ConcurrentDictionary<string, QueryTreeBadge[]> Badges { get; } = new();

    private SnapshotTreeActivityBuilder? ActivityBuilder { get; set; }

    private List<TaskCompletionSource> LoadWaiters { get; } = [];

    private List<SnapshotTreeTab> Tabs { get; } = [];

    private QueryTreeLayoutInput? LayoutInput { get; set; }

    private GraphSearchBuffer LayoutBuffer { get; set; } = new();

    public void SetPlayhead(TracePosition? position)
    {
        if (position is not { } moved || moved == Playhead)
        {
            return;
        }

        var previous = Playhead;

        Playhead = moved;

        OnPlayheadMoved(previous, moved);

        Refresh();
    }

    public void Refresh()
    {
        var request = CreateRequest();

        Loader.Request(() => Load(request));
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
                isChanged |= !State.DraggedWidths.TryGetValue(node, out var current) || current != dragged;

                State.DraggedWidths[node] = dragged;
            }
            else
            {
                isChanged |= State.DraggedWidths.Remove(node);
            }
        }

        if (isChanged)
        {
            Refresh();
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

    public async Task WaitForPlayheadAsync(TracePosition position, TimeSpan timeout)
    {
        var start = Stopwatch.GetTimestamp();

        while (Playhead != position && Stopwatch.GetElapsedTime(start) < timeout)
        {
            await Task.Delay(LoadInterval);
        }

        await WaitForLoadAsync();
    }

    public void Close()
    {
        Indicator.Close(TraceIndicatorClose.Gone);

        Navigator.HighlightMemory(null);

        Loader.Cancel();

        Scene = QueryTreeScene.Empty;

        LayoutInput = null;

        LayoutBuffer = new GraphSearchBuffer();

        CloseConfiguration();

        OnClosed();
    }

    public void SetTraceLoading(bool isLoading, string? status)
    {
        if (isLoading)
        {
            IsLoaded = false;
        }

        IsTraceLoading = isLoading;

        TraceStatus = status;
    }

    public string? GetLayoutText() => LayoutInput?.Graph?.ToJson();

    public virtual void ResetAll()
    {
        if (UserLayouts is { HasEmbeds: true } store)
        {
            store.ClearEmbeds();
        }

        Configuration?.Clear();

        State.Clear();

        SetActivityVisible(false);

        SetOffsetVisible(false);

        AppliedTemplates = TraceTreeTemplateLayer.Empty;

        SaveTemplateSettings();

        IsCurrentCallVisible = false;

        CurrentCallSettings.Clear();

        SaveCurrentCallSettings();

        SessionFields.Clear();

        FieldSettings.Clear();

        SaveFieldSettings();
    }

    public void CloseTab(SnapshotTreeTab tab)
    {
        if (Tabs.Remove(tab))
        {
            Refresh();
        }
    }

    internal static (int Row, long Node) GetTargetRow(TraceTreeSnapshotNode snapshot,
                                                      long target,
                                                      Dictionary<long, long> owners,
                                                      SnapshotTreeRowPlan plan)
    {
        var members = snapshot.LinkMembers.GetValueOrDefault(target) ?? snapshot.Sources;

        var rows = members.Where(s => s != target && owners.TryGetValue(s, out var owner) && owner == target)
                          .Select(s => (Row: plan.EmbeddedRows.GetValueOrDefault(s, -1), Node: s))
                          .Where(r => r.Row >= 0)
                          .DistinctBy(r => r.Row)
                          .ToList();

        return rows.Count == 1 ? rows[0] : (-1, target);
    }

    internal static GraphLink? GetShownLink(GraphLink link, Func<long, int, (long Node, int Row)> getShown)
    {
        var (source, row) = getShown(link.Source, link.Row);

        var (target, targetRow) = getShown(link.Target, link.TargetRow);

        var isSameRow = row < 0 || targetRow < 0 || row == targetRow;

        return source == target && isSameRow ? null : link with { Source = source, Row = row, Target = target, TargetRow = targetRow };
    }

    internal static GraphLink GetLink(TraceTreeSnapshotNode snapshot,
                                      long target,
                                      Dictionary<long, long> owners,
                                      SnapshotTreeRowPlan plan)
    {
        var node = snapshot.IsEmbedded ? owners[snapshot.Key] : snapshot.Key;

        var row = plan.LinkAnchors.TryGetValue((snapshot.Key, target), out var anchor)
            ? anchor
            : plan.EmbeddedRows.GetValueOrDefault(snapshot.Key, -1);

        var from = GetRowNode(plan, node, row) ?? snapshot.Key;

        if (snapshot.LinkTargetFields.TryGetValue(target, out var field) && plan.FieldRows.TryGetValue((target, field), out var fieldRow))
        {
            return new(node, row, plan.Rows.ContainsKey(target) ? target : owners[target], TargetRow: fieldRow, From: from, To: target);
        }

        if (plan.EmbeddedRows.TryGetValue(target, out var embeddedRow) && owners.TryGetValue(target, out var owner))
        {
            return new(node, row, owner, TargetRow: embeddedRow, From: from, To: target);
        }

        var (targetRow, targetNode) = GetTargetRow(snapshot, target, owners, plan);

        return new(node, row, target, TargetRow: targetRow, From: from, To: targetNode);
    }

    internal static HashSet<long> GetSummaries(List<TraceTreeSnapshotNode> snapshots,
                                               Func<string, bool> isSummary,
                                               HashSet<long> toggled)
        => [.. snapshots.Where(n => !n.IsStage && isSummary(n.LayoutClass) != toggled.Contains(n.Key)).Select(n => n.Key)];

    internal static List<QueryTreeRow> GetSummaryRows(long node, List<QueryTreeRow> rows)
        => [.. rows.Where(r => r.CurrentCall is not null && r.Node == node)];

    internal static bool IsContainerRoot(TraceTreeSnapshotNode snapshot)
        => (snapshot.Container ?? snapshot.PanelRoot) == snapshot.Key;

    internal static HashSet<long> GetCollapsedContainers(List<TraceTreeSnapshotNode> snapshots,
                                                         HashSet<long> toggled,
                                                         IEnumerable<long> tabContainers)
    {
        var collapsed = snapshots.Where(n => n.IsContainerCollapsed && IsContainerRoot(n)).Select(n => n.Key).ToHashSet();

        collapsed.SymmetricExceptWith(toggled);

        collapsed.UnionWith(tabContainers);

        return collapsed;
    }

    internal static List<(long Node, long Parent, bool IsRoot)> GetContainerNodes(List<TraceTreeSnapshotNode> snapshots,
                                                                                Dictionary<long, long> owners,
                                                                                Dictionary<long, long> splits,
                                                                                HashSet<long> collapsedContainers)
        => [.. snapshots.Select(n => (n.Key,
                                      owners[n.Key],
                                      IsContainerRoot(n) && !(splits.TryGetValue(n.Key, out var owner) && collapsedContainers.Contains(owner))))];

    internal static Dictionary<long, long> GetSplitContainers(List<TraceTreeSnapshotNode> snapshots,
                                                             Dictionary<long, long> owners,
                                                             Dictionary<long, int> anchors,
                                                             HashSet<long> summaries)
    {
        var containers = new Dictionary<long, long?>();

        foreach (var snapshot in snapshots)
        {
            containers.TryAdd(snapshot.Key, snapshot.Container);
        }

        var splits = new Dictionary<long, long>();

        foreach (var snapshot in snapshots)
        {
            if (snapshot is { NodePosition: TraceTreeNodePosition.Split, IsOwned: false }
                && snapshot.Container == snapshot.Key
                && anchors.GetValueOrDefault(snapshot.Key, -1) >= 0
                && owners.TryGetValue(snapshot.Key, out var owner)
                && !summaries.Contains(owner)
                && containers.GetValueOrDefault(owner) is { } container
                && container != snapshot.Key)
            {
                splits.TryAdd(snapshot.Key, container);
            }
        }

        return splits;
    }

    internal static Dictionary<(long Node, int Row), SnapshotTreeTab> GetTabRows(List<SnapshotTreeTab> tabs,
                                                                                Dictionary<long, int> anchors,
                                                                                Dictionary<long, long> owners)
    {
        var rows = new Dictionary<(long Node, int Row), SnapshotTreeTab>();

        foreach (var tab in tabs.Where(t => !t.IsContainer))
        {
            foreach (var root in tab.Roots)
            {
                if (anchors.TryGetValue(root, out var row) && row >= 0 && owners.TryGetValue(root, out var owner))
                {
                    rows.TryAdd((owner, row), tab);
                }
            }
        }

        return rows;
    }

    internal static Dictionary<long, SnapshotTreeTab> GetObjectTabs(List<SnapshotTreeTab> tabs, List<TraceTreeSnapshotNode> snapshots)
    {
        var embedded = snapshots.Where(n => n.IsEmbedded).Select(n => n.Key).ToHashSet();

        return tabs.Where(t => t is { IsContainer: false, Roots: [var root] } && embedded.Contains(root))
                   .DistinctBy(t => t.Roots[0])
                   .ToDictionary(t => t.Roots[0]);
    }

    internal static List<(QueryTreeRow Row, TraceTreeSnapshotNode Snapshot)> GetObjectRows(
        SnapshotTreeRowPlan plan,
        Dictionary<long, long> owners,
        List<TraceTreeSnapshotNode> snapshots)
    {
        var objectRows = new List<(QueryTreeRow Row, TraceTreeSnapshotNode Snapshot)>();

        foreach (var snapshot in snapshots.Where(n => n.IsEmbedded).DistinctBy(n => n.Key))
        {
            if (plan.EmbeddedRows.TryGetValue(snapshot.Key, out var row)
                && owners.TryGetValue(snapshot.Key, out var owner)
                && plan.Rows.TryGetValue(owner, out var rows)
                && row >= 0
                && row < rows.Count)
            {
                objectRows.Add((rows[row], snapshot));
            }
        }

        return objectRows;
    }

    internal static bool IsObjectLabel(QueryTreeRow row, TraceTreeSnapshotNode snapshot)
        => snapshot.Index < 0 && row.Index.Length == 0 && row.Label.Length > 0;

    internal static bool IsObjectCurrentCallVisible(IReadOnlyDictionary<string, bool> settings,
                                                    string objectPath,
                                                    bool isCallsVisible,
                                                    bool isClassOn,
                                                    bool? templateChoice = null)
        => settings.GetValueOrDefault(objectPath, templateChoice ?? (isCallsVisible && isClassOn));

    private protected virtual SnapshotTreeRequest CreateRequest()
        => new(Playhead,
               Tree,
               Position,
               Names,
               State.Copy(),
               GetFields(),
               FieldsVersion,
               IsActivityVisible ? GetActivityBuilder() : null,
               IsOffsetVisible,
               FlowsAfter)
        {
            Tabs = [.. Tabs],
            IsCurrentCallVisible = IsCurrentCallVisible,
            CurrentCalls = SessionFields.GetCurrentCalls(CurrentCallSettings)
        };

    private protected abstract (int Root, TracePosition Position)? GetRootPosition(TraceTree tree,
                                                                                   int run,
                                                                                   int selected,
                                                                                   TracePosition playhead);

    private protected virtual TraceTree? GetTree(IReadOnlyList<TraceTree> trees, TracePosition? playhead)
    {
        if (playhead is not { } position)
        {
            return trees[0];
        }

        return trees.LastOrDefault(t => t.FromPosition <= position) ?? trees[0];
    }

    private protected virtual TracePosition? GetFlowsAfter(SnapshotTreeRequest request,
                                                           TraceTree tree,
                                                           int root,
                                                           TracePosition position,
                                                           TracePosition? previous)
        => null;

    private protected virtual List<TraceTreeSnapshotNode> Filter(List<TraceTreeSnapshotNode> snapshots, SnapshotTreeRequest request)
        => snapshots;

    private protected virtual QueryTreeLineage GetLineage(List<TraceTreeSnapshotNode> snapshots) => QueryTreeLineage.Empty;

    private protected virtual bool IsNodePinned(TraceTreeSnapshotNode snapshot) => false;

    private protected virtual SnapshotTreeLoad CreateLoad(SnapshotTreeRequest request,
                                                          TraceTree tree,
                                                          int root,
                                                          SnapshotTreeViewState state,
                                                          SnapshotTreeParts parts)
    {
        var input = GetLayoutInput(tree, root, parts);

        return CreateLoad(request, tree, parts, BuildScene(input, parts), input);
    }

    private protected virtual Func<TraceTreeSnapshotNode, string, int, QueryTreeWatch?>? GetWatchFactory(SnapshotTreeRequest request,
                                                                                                        TraceTree tree,
                                                                                                        TraceTreeWatchMap watches,
                                                                                                        TracePosition at,
                                                                                                        TracePosition? previous,
                                                                                                        TracePosition? flowsAfter)
        => null;

    private protected virtual Func<TraceTreeSnapshotNode, TraceTreeBreakpointType, QueryTreeWatch?>? GetObjectWatchFactory(
        SnapshotTreeRequest request,
        TraceTree tree,
        TraceTreeWatchMap watches,
        TracePosition at)
        => null;

    private protected virtual void OnPlayheadMoved(TracePosition? previous, TracePosition position)
    {
    }

    private protected virtual void OnLoading(SnapshotTreeLoad load, bool isNewTree)
    {
    }

    private protected virtual void OnLoaded(SnapshotTreeLoad load, bool isNewTree)
    {
    }

    private protected virtual void OnClosed()
    {
    }

    private protected QueryTreeScene BuildScene(QueryTreeLayoutInput input, SnapshotTreeParts parts)
        => input.HasData
            ? input.Build(LayoutLogger, LayoutBuffer).With(lineage: parts.Lineage)
            : input.Build(LayoutLogger, LayoutBuffer);

    private protected QueryTreeLayoutInput GetLayoutInput(TraceTree tree, int root, SnapshotTreeParts parts)
        => new(parts.Items,
               parts.Unit,
               parts.Links,
               GetDirection(tree, root),
               HasData ? QueryTreeLineage.Empty : parts.Lineage,
               HasData);

    private protected SnapshotTreeLoad CreateLoad(SnapshotTreeRequest request,
                                                  TraceTree tree,
                                                  SnapshotTreeParts parts,
                                                  QueryTreeScene scene,
                                                  QueryTreeLayoutInput layoutInput)
        => new(tree, parts.At, parts.Names, scene, GetStatus(tree, parts.At))
        {
            Progress = request.Activity?.GetProgress(parts.At) ?? 0,
            Expander = parts.Expander,
            Snapshots = parts.Snapshots,
            LayoutInput = layoutInput
        };

    private protected void SaveViewSetting(string key, bool isVisible)
    {
        if (Settings is not null)
        {
            _ = Settings.SaveSettingAsync(key, isVisible);
        }
    }

    private protected QueryTreeFieldMenu? GetFieldMenu(TraceTree tree, int root, TraceTreeSnapshotNode snapshot)
    {
        if (snapshot.LayoutClass.Length == 0)
        {
            return null;
        }

        var hasValue = snapshot.Headings.Count == 0 && (snapshot.IsData || snapshot.Properties.Any(p => p.IsValue));

        return new QueryTreeFieldMenu(() => GetFieldChoices(tree, root, snapshot, hasValue),
                                      field => ToggleField(tree, root, snapshot, hasValue, field),
                                      () => ResetFields(tree, snapshot),
                                      () => ResetSessionFields(tree, snapshot));
    }

    private protected static int GetRunStage(TraceTree tree)
        => Enumerable.Range(0, tree.Stages.Count).FirstOrDefault(i => tree.Stages[i].Role == TraceStageRole.Run, -1);

    partial void OnIsActivityVisibleChanged(bool value) => Refresh();

    partial void OnIsOffsetVisibleChanged(bool value) => Refresh();

    partial void OnIsCurrentCallVisibleChanged(bool value)
    {
        SaveViewSetting(CurrentCallSettingKey, value);

        FieldsVersion++;

        Refresh();
    }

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

        IsCurrentCallVisible = await Settings.ReadSettingAsync<bool>(CurrentCallSettingKey);

        if (await Settings.ReadSettingAsync<Dictionary<string, bool>>(ObjectCurrentCallSettingKey) is { Count: > 0 } saved)
        {
            CurrentCallSettings = saved;

            FieldsVersion++;

            Refresh();
        }
    }

    private SnapshotTreeActivityBuilder GetActivityBuilder()
    {
        var (store, scale) = (History.Store, History.Scale);

        var (from, to, shutdown) = (History.WindowStart, History.WindowEnd, History.ShutdownStart);

        if (ActivityBuilder is { } builder && builder.Matches(store, scale, from, to, shutdown))
        {
            return builder;
        }

        ActivityBuilder = new SnapshotTreeActivityBuilder(store,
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
            || await Settings.ReadSettingAsync<Dictionary<string, SnapshotTreeFieldSetting>>(FieldSettingKey) is not { Count: > 0 } saved)
        {
            return;
        }

        FieldSettings = saved;

        FieldsVersion++;

        Refresh();
    }

    private TraceTreeFields GetFields()
    {
        var settings = SessionFields.GetSettings(FieldSettings);

        return settings.Count == 0 && AppliedTemplates.IsEmpty
            ? TraceTreeFields.Default
            : new TraceTreeFields(new Dictionary<string, IReadOnlySet<string>>(),
                                  new Dictionary<string, IReadOnlySet<string>>(),
                                  settings.ToDictionary(s => s.Key, s => (IReadOnlySet<string>)s.Value.Shown.ToHashSet()),
                                  settings.ToDictionary(s => s.Key, s => (IReadOnlySet<string>)s.Value.Hidden.ToHashSet()),
                                  AppliedTemplates);
    }

    private List<QueryTreeFieldChoice> GetFieldChoices(TraceTree tree,
                                                       int root,
                                                       TraceTreeSnapshotNode snapshot,
                                                       bool hasValue)
    {
        var setting = SessionFields.GetSetting(FieldSettings, snapshot.ObjectPath);

        var template = tree.GetTemplateFields(AppliedTemplates, snapshot.LayoutClass);

        var choices = tree.GetFieldChoices(snapshot.LayoutClass, root)
                          .Select(c => snapshot.UnusedFields.Contains(c.Name) ? c with { IsDefault = false } : c)
                          .Select(c => GetTemplateChoice(template, c))
                          .ToList();

        if ((hasValue || setting?.Hidden.Contains(TraceTreeFields.ValueField) == true)
            && choices.TrueForAll(c => c.Name != TraceTreeFields.ValueField))
        {
            choices.Insert(0, new TraceTreeFieldChoice(TraceTreeFields.ValueField, true));
        }

        List<QueryTreeFieldChoice> fieldChoices = [.. choices.OrderBy(c => c.Name != TraceTreeFields.ValueField)
                                                             .Select(c => GetFieldChoice(snapshot.ObjectPath, setting, c))];

        var hasCurrentCall = tree.GetCallChains(snapshot.LayoutClass, root).Count > 0;

        if (hasCurrentCall)
        {
            var isClassOn = tree.IsCurrentCallOn(snapshot.LayoutClass);

            var templateChoice = AppliedTemplates.GetCurrentCall(tree.GetRuleClasses(snapshot.LayoutClass));

            var isDefault = templateChoice ?? (IsCurrentCallVisible && isClassOn);

            var isSavedVisible = IsObjectCurrentCallVisible(CurrentCallSettings,
                                                            snapshot.ObjectPath,
                                                            IsCurrentCallVisible,
                                                            isClassOn,
                                                            templateChoice);

            var isVisible = IsObjectCurrentCallVisible(SessionFields.GetCurrentCalls(CurrentCallSettings),
                                                       snapshot.ObjectPath,
                                                       IsCurrentCallVisible,
                                                       isClassOn,
                                                       templateChoice);

            var isReturnShown = IsShown(setting, TraceTreeFields.CurrentCallReturnField, false);

            fieldChoices.Add(new QueryTreeFieldChoice(CurrentCallText, isVisible, isDefault)
            {
                Toggle = () => ToggleCurrentCall(snapshot.ObjectPath, isVisible, isDefault, isReturnShown),
                SetSessionVisible = v => SetSessionCurrentCall(snapshot.ObjectPath, v, isSavedVisible),
                IsGroupStart = true
            });

            var isReturnVisible = isVisible && isReturnShown;

            fieldChoices.Add(new QueryTreeFieldChoice(TraceTreeFields.CurrentCallReturnField, isReturnVisible, false)
            {
                Toggle = () => SetCurrentCallReturn(snapshot.ObjectPath, !isReturnVisible, isVisible, isReturnShown, isDefault),
                SetSessionVisible = v => SetSessionField(snapshot.ObjectPath, TraceTreeFields.CurrentCallReturnField, false, v)
            });
        }

        if (GetCallsChoice(tree, snapshot) is { } calls)
        {
            fieldChoices.Add(calls with { IsGroupStart = !hasCurrentCall });
        }

        return fieldChoices;
    }

    private QueryTreeFieldChoice? GetCallsChoice(TraceTree tree, TraceTreeSnapshotNode snapshot)
    {
        var calls = tree.GetCallChoices(snapshot.LayoutClass)
                        .Where(c => c.Arguments.Count > 0 || c.Return is not null)
                        .Select(c => GetCallChoice(tree, snapshot.ObjectPath, c))
                        .ToList();

        return calls.Count > 0 ? new QueryTreeFieldChoice(CallsText, false, false) { Choices = calls } : null;
    }

    private QueryTreeFieldChoice GetCallChoice(TraceTree tree, string ownerPath, TraceTreeCallChoice call)
    {
        var objectPath = TraceTreeFields.GetObjectPath(ownerPath, call.Field);

        var template = tree.GetTemplateFields(AppliedTemplates, call.Function);

        var choices = new List<QueryTreeFieldChoice>();

        if (call.Arguments.Count > 0)
        {
            choices.Add(new QueryTreeFieldChoice(ArgumentsText, false, false)
            {
                Choices = [.. call.Arguments.Select(a => GetPathChoice(objectPath, GetTemplateChoice(template, a), a.Name))]
            });
        }

        if (call.Return is { } returned)
        {
            choices.Add(GetPathChoice(objectPath, GetTemplateChoice(template, returned), ReturnText));
        }

        return new QueryTreeFieldChoice(call.Field, false, false) { Choices = choices };
    }

    private static TraceTreeFieldChoice GetTemplateChoice(TraceTreeTemplateFields template, TraceTreeFieldChoice choice)
        => choice with { IsDefault = template.Shown.Contains(choice.Name) || (choice.IsDefault && !template.Hidden.Contains(choice.Name)) };

    private QueryTreeFieldChoice GetFieldChoice(string objectPath, SnapshotTreeFieldSetting? setting, TraceTreeFieldChoice choice)
        => new(choice.Name, IsShown(setting, choice.Name, choice.IsDefault), choice.IsDefault)
        {
            SetSessionVisible = v => SetSessionField(objectPath, choice.Name, choice.IsDefault, v)
        };

    private QueryTreeFieldChoice GetPathChoice(string objectPath, TraceTreeFieldChoice choice, string text)
        => new(text, IsShown(SessionFields.GetSetting(FieldSettings, objectPath), choice.Name, choice.IsDefault), choice.IsDefault)
        {
            Toggle = () => ToggleField(objectPath, choice.Name, choice.IsDefault),
            SetSessionVisible = v => SetSessionField(objectPath, choice.Name, choice.IsDefault, v)
        };

    private void ToggleCurrentCall(string objectPath, bool isVisible, bool isDefault, bool isReturnShown)
    {
        if (isVisible && isReturnShown)
        {
            ToggleField(objectPath, TraceTreeFields.CurrentCallReturnField, false);
        }

        SetCurrentCallVisible(objectPath, !isVisible, isDefault);
    }

    private void SetCurrentCallReturn(string objectPath, bool isReturnVisible, bool isVisible, bool isReturnShown, bool isDefault)
    {
        if (isReturnShown != isReturnVisible)
        {
            ToggleField(objectPath, TraceTreeFields.CurrentCallReturnField, false);
        }

        if (isReturnVisible && !isVisible)
        {
            SetCurrentCallVisible(objectPath, true, isDefault);
        }
    }

    private void SetCurrentCallVisible(string objectPath, bool isVisible, bool isDefault)
    {
        SessionFields.RemoveCurrentCall(objectPath);

        if (isVisible == isDefault)
        {
            CurrentCallSettings.Remove(objectPath);
        }
        else
        {
            CurrentCallSettings[objectPath] = isVisible;
        }

        FieldsVersion++;

        SaveCurrentCallSettings();

        Refresh();
    }

    private void SaveCurrentCallSettings()
    {
        if (Settings is not null)
        {
            _ = Settings.SaveSettingAsync(ObjectCurrentCallSettingKey, CurrentCallSettings);
        }
    }

    private QueryTreeCurrentCall? GetCurrentCall(SnapshotTreeRequest request,
                                                 TraceTree tree,
                                                 int root,
                                                 TraceTreeSnapshotNode snapshot,
                                                 TracePosition at)
    {
        if (snapshot.LayoutClass.Length == 0
            || !IsObjectCurrentCallVisible(request.CurrentCalls,
                                           snapshot.ObjectPath,
                                           request.IsCurrentCallVisible,
                                           tree.IsCurrentCallOn(snapshot.LayoutClass),
                                           request.Fields.Templates.GetCurrentCall(tree.GetRuleClasses(snapshot.LayoutClass)))
            || tree.GetCallChains(snapshot.LayoutClass, root) is not { Count: > 0 } chains)
        {
            return null;
        }

        var calls = tree.GetCurrentCalls(snapshot.Address, snapshot.LayoutClass, at);

        var call = calls.Count > 0
            ? new QueryTreeCurrentCall(string.Join(CallSeparator, calls.Select(c => c.MethodName)),
                                       History.GetCategoryColour(calls[^1].Span.ReplayNodeIndex))
            : snapshot.IdleRoot is null && tree.GetNearestCall(snapshot.Address, snapshot.LayoutClass, at) is { } nearest
                ? new QueryTreeCurrentCall(string.Empty,
                                           ColourHelpers.Lighten(History.GetCategoryColour(nearest.Span.ReplayNodeIndex).ToColor())
                                                        .ToWindowsColor())
                : new QueryTreeCurrentCall(string.Empty, null);

        return call with { Chains = [.. chains.Select(c => string.Join(CallSeparator, c))], Return = snapshot.CurrentCallReturn };
    }

    private Windows.UI.Color? GetCallColour(TraceTreeSnapshotNode snapshot)
        => snapshot.CallReplayNodeIndex >= 0
            ? ColourHelpers.Lighten(History.GetCategoryColour(snapshot.CallReplayNodeIndex).ToColor(), CallBoxLightening).ToWindowsColor()
            : null;

    private static bool IsShown(SnapshotTreeFieldSetting? setting, string field, bool isDefault)
        => isDefault ? setting?.Hidden.Contains(field) != true : setting?.Shown.Contains(field) == true;

    private void ToggleField(TraceTree tree, int root, TraceTreeSnapshotNode snapshot, bool hasValue, string field)
    {
        if (GetFieldChoices(tree, root, snapshot, hasValue).FirstOrDefault(c => c.Name == field && c.Choices.Count == 0) is { } choice)
        {
            ToggleField(snapshot.ObjectPath, field, choice.IsDefault);
        }
    }

    private void ToggleField(string objectPath, string field, bool isDefault)
    {
        if (SessionFields.RemoveField(objectPath, field) is { } wasVisible
            && IsShown(FieldSettings.GetValueOrDefault(objectPath), field, isDefault) != wasVisible)
        {
            RefreshFields();

            return;
        }

        var setting = FieldSettings.GetValueOrDefault(objectPath) ?? new SnapshotTreeFieldSetting();

        var changes = isDefault ? setting.Hidden : setting.Shown;

        if (!changes.Remove(field))
        {
            changes.Add(field);

            (isDefault ? setting.Shown : setting.Hidden).Remove(field);
        }

        if (setting.Shown.Count + setting.Hidden.Count == 0)
        {
            FieldSettings.Remove(objectPath);
        }
        else
        {
            FieldSettings[objectPath] = setting;
        }

        SaveFieldSettings();
    }

    private void ResetFields(TraceTree tree, TraceTreeSnapshotNode snapshot)
    {
        var isSessionChanged = SessionFields.Remove(GetObjectPaths(tree, snapshot));

        var paths = GetObjectPaths(tree, snapshot).Where(FieldSettings.ContainsKey).ToList();

        var hasCurrentCall = CurrentCallSettings.Remove(snapshot.ObjectPath);

        if (hasCurrentCall)
        {
            SaveCurrentCallSettings();
        }

        if (paths.Count == 0 && !hasCurrentCall)
        {
            if (isSessionChanged)
            {
                RefreshFields();
            }

            return;
        }

        foreach (var path in paths)
        {
            FieldSettings.Remove(path);
        }

        SaveFieldSettings();
    }

    private void ResetSessionFields(TraceTree tree, TraceTreeSnapshotNode snapshot)
    {
        if (SessionFields.Remove(GetObjectPaths(tree, snapshot)))
        {
            RefreshFields();
        }
    }

    private void SetSessionField(string objectPath, string field, bool isDefault, bool isVisible)
    {
        if (IsShown(FieldSettings.GetValueOrDefault(objectPath), field, isDefault) == isVisible)
        {
            SessionFields.RemoveField(objectPath, field);
        }
        else
        {
            SessionFields.SetField(objectPath, field, isVisible);
        }

        RefreshFields();
    }

    private void SetSessionCurrentCall(string objectPath, bool isVisible, bool isSavedVisible)
    {
        if (isVisible == isSavedVisible)
        {
            SessionFields.RemoveCurrentCall(objectPath);
        }
        else
        {
            SessionFields.SetCurrentCall(objectPath, isVisible);
        }

        RefreshFields();
    }

    private static IEnumerable<string> GetObjectPaths(TraceTree tree, TraceTreeSnapshotNode snapshot)
        => tree.GetCallFields(snapshot.LayoutClass)
               .Select(c => TraceTreeFields.GetObjectPath(snapshot.ObjectPath, c.Field))
               .Prepend(snapshot.ObjectPath);

    private void RefreshFields()
    {
        FieldsVersion++;

        Refresh();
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

    private Action? GetEmbed(string className, string field)
        => UserLayouts is { } store && className.Length > 0 && field.Length > 0 && !store.IsEmbedded(className, field)
            ? () => ChangeEmbed(store.Embed, className, field)
            : null;

    private Action? GetClearEmbed(string className, string field)
        => UserLayouts is { } store && store.IsEmbedded(className, field)
            ? () => ChangeEmbed(store.ClearEmbed, className, field)
            : null;

    private void ChangeEmbed(Func<string, string, bool> change, string className, string field)
    {
        if (!change(className, field))
        {
            return;
        }

        FieldsVersion++;

        Refresh();
    }

    private void Toggle<T>(HashSet<T> set, T item)
    {
        if (!set.Remove(item))
        {
            set.Add(item);
        }

        Refresh();
    }

    private void SetStart(long? node)
    {
        if (State.Start == node)
        {
            return;
        }

        State.Start = node;

        Refresh();
    }

    private void SetNodeExpanded(QueryTreeExpander expander, long node, bool isExpanded)
    {
        expander.SetNode(node, isExpanded, State.CollapsedNodes, State.ToggledRows);

        Refresh();
    }

    [RelayCommand]
    private void ExpandAll() => SetAll(e => e.ExpandAll(State.CollapsedNodes, State.ToggledRows, State.ToggledContainers));

    [RelayCommand]
    private void CollapseAll() => SetAll(e => e.CollapseContainers(State.ToggledContainers));

    private void SetAll(Action<QueryTreeExpander> set)
    {
        if (Expander is null)
        {
            return;
        }

        set(Expander);

        Refresh();
    }

    private void Apply(SnapshotTreeLoad load)
    {
        IsLoaded |= !IsTraceLoading;

        var isNewTree = !ReferenceEquals(Tree, load.Tree);

        if (isNewTree && Tree is not null)
        {
            Indicator.Close(TraceIndicatorClose.Gone);

            State.Clear();
        }

        Tree = load.Tree;

        Position = load.Position;

        FlowsAfter = load.FlowsAfter;

        Names = load.Names;

        Expander = load.Expander;

        Snapshots = load.Snapshots;

        OnLoading(load, isNewTree);

        Scene = load.Scene;

        LayoutInput = load.LayoutInput;

        Status = load.Status;

        EmptyText = load.Tree is null ? NoTreeText
            : Scope is not null && load.Scene.Nodes.Count == 0 ? NoScopeText
            : string.Empty;

        ActivityProgress = load.Progress;

        OnLoaded(load, isNewTree);
    }

    private SnapshotTreeLoad Load(SnapshotTreeRequest request)
    {
        var trees = History.GetCompileTrees();

        var tree = trees.Count == 0 ? null : GetTree(trees, request.Playhead);

        var isSameTree = ReferenceEquals(tree, request.Tree);

        var selected = isSameTree ? request.Root : TraceTree.AllStages;

        var shown = tree is null ? null : GetRootPosition(tree, GetRunStage(tree), selected, request.Playhead ?? tree.ToPosition);

        if (tree is null || shown is not var (root, position))
        {
            return SnapshotTreeLoad.Empty;
        }

        var state = isSameTree ? request.State : new SnapshotTreeViewState();

        var previous = isSameTree ? request.Position : null;

        var previousNames = isSameTree ? request.Names : new Dictionary<long, string>();

        var flowsAfter = GetFlowsAfter(request, tree, root, position, previous);

        var parts = BuildParts(tree, root, position, previous, previousNames, state, request, flowsAfter);

        SetDraggedWidths(parts.Items, state.DraggedWidths);

        return CreateLoad(request, tree, root, state, parts) with { FlowsAfter = flowsAfter };
    }

    private static void SetDraggedWidths(List<QueryTreeLayoutItem> items, IReadOnlyDictionary<long, double> draggedWidths)
    {
        foreach (var item in items)
        {
            item.Node.DraggedWidth = draggedWidths.TryGetValue(item.Node.Id, out var width) ? width : null;
        }
    }

    private SnapshotTreeParts BuildParts(TraceTree tree,
                                         int root,
                                         TracePosition position,
                                         TracePosition? previous,
                                         IReadOnlyDictionary<long, string> previousNames,
                                         SnapshotTreeViewState state,
                                         SnapshotTreeRequest request,
                                         TracePosition? flowsAfter)
    {
        var treeSnapshot = tree.GetSnapshot(position, root, request.Fields, History.Labels, flowsAfter);

        var at = treeSnapshot.Position;

        var watches = new TraceTreeWatchMap(treeSnapshot.Nodes);

        var getWatch = GetWatchFactory(request, tree, watches, at, previous, flowsAfter) ?? ((_, _, _) => null);

        var getObjectWatch = GetObjectWatchFactory(request, tree, watches, at) ?? ((_, _) => null);

        var scoped = Scope is { } scope ? SnapshotTreeStart.Apply(treeSnapshot.Nodes, scope) : treeSnapshot.Nodes;

        var started = state.Start is { } startNode ? SnapshotTreeStart.Apply(scoped, startNode) : scoped;

        var objectTabs = GetObjectTabs(request.Tabs, started);

        var closed = objectTabs.Count > 0 ? SnapshotTreeStart.Close(started, [.. objectTabs.Keys]) : started;

        var snapshots = Filter(closed, request);

        var owners = GetOwners(snapshots);

        var nodeSnapshots = snapshots.Where(n => !n.IsEmbedded).ToList();

        var plan = SnapshotTreeRowPlan.Build(snapshots,
                                             (n, depth, index, name) => CreateRow(n,
                                                                                  depth,
                                                                                  index,
                                                                                  name,
                                                                                  at,
                                                                                  previous,
                                                                                  GetFieldMenu(tree, root, n),
                                                                                  getWatch),
                                             GetOperatorName,
                                             state.ToggledLists,
                                             (owner, field) => Toggle(State.ToggledLists, (owner, field)),
                                             a => GetOpen(a, at),
                                             request.IsOffsetVisible,
                                             p => () => Navigator.OpenPage(p),
                                             GetEmbed,
                                             GetClearEmbed,
                                             getWatch,
                                             n => GetCurrentCall(request, tree, root, n, at),
                                             tree.IsCopy,
                                             GetCallColour,
                                             tree.IsRight,
                                             tree.GetOrdinal,
                                             tree.IsLeft);

        var anchored = nodeSnapshots.Where(n => plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                                    .ToLookup(n => (Node: owners[n.Key], Row: plan.Anchors[n.Key]), n => n.Key);

        var collapsedByDefault = nodeSnapshots.Where(n => n.IsCollapsed && plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                                              .Select(n => (owners[n.Key], plan.Anchors[n.Key]))
                                              .ToHashSet();

        var tabRows = GetTabRows(request.Tabs, plan.Anchors, owners);

        var collapsedRows = collapsedByDefault.Concat(state.ToggledRows)
                                              .Where(r => collapsedByDefault.Contains(r) != state.ToggledRows.Contains(r))
                                              .Concat(tabRows.Keys)
                                              .ToHashSet();

        var hidden = nodeSnapshots.Where(n => plan.Anchors.TryGetValue(n.Key, out var row)
                                              && collapsedRows.Contains((owners[n.Key], row)))
                                  .Select(n => n.Key)
                                  .ToHashSet();

        var tabContainers = request.Tabs.Where(t => t.IsContainer).ToDictionary(t => t.Roots[0]);

        var collapsedContainers = GetCollapsedContainers(nodeSnapshots, state.ToggledContainers, tabContainers.Keys);

        var summaries = GetSummaries(nodeSnapshots,
                                     c => tree.IsSummary(c, request.Fields.Templates),
                                     state.ToggledSummaries);

        var splits = GetDirection(tree, root) == GraphDirection.LeftRight
            ? GetSplitContainers(nodeSnapshots, owners, plan.Anchors, summaries)
            : [];

        var containerNodes = GetContainerNodes(nodeSnapshots, owners, splits, collapsedContainers);

        var (inside, moved) = QueryTreeCollapse.GetContainerCollapse(containerNodes, collapsedContainers);

        hidden.UnionWith(inside);

        long GetParent(TraceTreeSnapshotNode snapshot)
            => moved.TryGetValue(snapshot.Key, out var container) ? container : owners[snapshot.Key];

        var collapse = QueryTreeCollapse.Build(nodeSnapshots.Select(n => GetCollapseItem(n, GetParent(n), at, previous)).ToList(),
                                               state.CollapsedNodes,
                                               hidden);

        var allLinks = snapshots.Where(n => n.Links.Count > 0)
                                .SelectMany(n => n.Links.Select(t => GetLink(n, t, owners, plan)))
                                .ToList();

        var linkedRows = GetLinkedRows(anchored, plan, allLinks);

        var expander = new QueryTreeExpander(collapse,
                                             linkedRows.ToLookup(r => r.Node, r => r.Row),
                                             collapsedByDefault,
                                             nodeSnapshots.Where(IsContainerRoot).ToDictionary(n => n.Key, n => n.IsContainerCollapsed));

        var items = new List<QueryTreeLayoutItem>();

        foreach (var snapshot in nodeSnapshots.Where(n => collapse.IsVisible(n.Key)))
        {
            var allRows = plan.Rows.GetValueOrDefault(snapshot.Key) ?? new List<QueryTreeRow>();

            var summaryRows = GetSummaryRows(snapshot.Key, allRows);

            var isSummary = summaries.Contains(snapshot.Key);

            var node = CreateNode(tree,
                                  snapshot,
                                  at,
                                  previous,
                                  previousNames,
                                  collapse,
                                  expander,
                                  isSummary ? summaryRows : allRows,
                                  isSummary,
                                  summaryRows.Count < allRows.Count,
                                  plan.HasEmbeddedExpression(snapshot.Key),
                                  state,
                                  collapsedContainers,
                                  tabContainers,
                                  GetFieldMenu(tree, root, snapshot),
                                  request.Activity is null ? null : GetActivity(request.Activity, snapshot, at),
                                  getObjectWatch);

            var isMoved = moved.ContainsKey(snapshot.Key);

            items.Add(new QueryTreeLayoutItem(node,
                                              GetParent(snapshot),
                                              isMoved || summaries.Contains(GetParent(snapshot))
                                                  ? -1
                                                  : plan.Anchors.GetValueOrDefault(snapshot.Key, -1),
                                              !isMoved && snapshot.IsOwned,
                                              !isMoved && IsHungRight(snapshot),
                                              isMoved ? GraphBoxPosition.Bottom : GetBoxPosition(snapshot)));
        }

        var names = snapshots.Where(n => !n.IsStage).ToDictionary(n => n.Key, n => n.Name);

        var shownSnapshots = nodeSnapshots.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

        MarkLinkedRows(plan, linkedRows, collapsedRows, tabRows, anchored, shownSnapshots);

        MarkObjectRows(GetObjectRows(plan, owners, snapshots), objectTabs, plan.OuterLabels);

        (long Node, int Row) GetShown(long node, int row)
        {
            while (!collapse.IsVisible(node) && shownSnapshots.TryGetValue(node, out var snapshot))
            {
                row = moved.ContainsKey(node) ? -1 : plan.Anchors.GetValueOrDefault(node, -1);

                node = GetParent(snapshot);
            }

            return (node, collapsedContainers.Contains(node) || summaries.Contains(node) ? -1 : row);
        }

        var links = allLinks.Where(l => !collapsedRows.Contains((l.Source, l.Row)))
                            .Concat(snapshots.SelectMany(n => n.Fills.Select(t => GetFillLink(n, t, owners, plan))))
                            .Select(l => GetShownLink(l, GetShown))
                            .OfType<GraphLink>()
                            .ToList();

        return new SnapshotTreeParts(items,
                                     links,
                                     names,
                                     treeSnapshot.Unit,
                                     at,
                                     GetLineage(snapshots),
                                     snapshots,
                                     nodeSnapshots,
                                     expander);
    }

    private static List<(long Node, int Row)> GetLinkedRows(ILookup<(long Node, int Row), long> anchored,
                                                            SnapshotTreeRowPlan plan,
                                                            List<GraphLink> links)
        => anchored.Select(a => a.Key)
                   .Concat(links.Where(l => l.Row >= 0).Select(l => (Node: l.Source, l.Row)))
                   .Distinct()
                   .Where(r => plan.Rows.TryGetValue(r.Node, out var rows) && r.Row < rows.Count)
                   .ToList();

    private void MarkLinkedRows(SnapshotTreeRowPlan plan,
                                List<(long Node, int Row)> linkedRows,
                                HashSet<(long Node, int Row)> collapsedRows,
                                Dictionary<(long Node, int Row), SnapshotTreeTab> tabRows,
                                ILookup<(long Node, int Row), long> anchored,
                                Dictionary<long, TraceTreeSnapshotNode> snapshots)
    {
        foreach (var (node, row) in linkedRows)
        {
            var rows = plan.Rows[node];

            rows[row].IsLinked = true;

            rows[row].IsCollapsed = collapsedRows.Contains((node, row));

            if (tabRows.TryGetValue((node, row), out var tab))
            {
                rows[row].IsInTab = true;

                rows[row].Toggle = () => TabRequested?.Invoke(this, tab);

                continue;
            }

            rows[row].Toggle = () => Toggle(State.ToggledRows, (node, row));

            var roots = anchored[(node, row)].Distinct().ToList();

            var name = roots.Count == 1 && snapshots.TryGetValue(roots[0], out var first) ? first.Title : rows[row].Name;

            rows[row].OpenTab = GetOpenTab(roots, false, name);
        }
    }

    private void MarkObjectRows(List<(QueryTreeRow Row, TraceTreeSnapshotNode Snapshot)> objectRows,
                                Dictionary<long, SnapshotTreeTab> objectTabs,
                                Dictionary<long, QueryTreeOuterLabel> outerLabels)
    {
        foreach (var (row, snapshot) in objectRows)
        {
            if (outerLabels.TryGetValue(snapshot.Key, out var outer))
            {
                outer.OpenTab ??= GetOpenTab([snapshot.Key], false, outer.Text);

                continue;
            }

            var isLabel = IsObjectLabel(row, snapshot);

            var open = GetOpenTab([snapshot.Key], false, isLabel ? row.Label : snapshot.Title);

            if (isLabel)
            {
                row.OpenLabelTab ??= open;
            }

            if (!isLabel || row.IsHeader)
            {
                row.OpenObjectTab ??= open;
            }

            if (objectTabs.TryGetValue(snapshot.Key, out var tab))
            {
                row.IsLinked = true;

                row.IsCollapsed = true;

                row.IsInTab = true;

                row.Toggle = () => TabRequested?.Invoke(this, tab);
            }
        }
    }

    private Action? GetOpenTab(List<long> roots, bool isContainer, string name)
        => CanOpenTabs && roots.Count > 0 && Scope?.Roots.SequenceEqual(roots) != true
            ? () => OpenTab(new SnapshotTreeTab(roots, isContainer, name))
            : null;

    private void OpenTab(SnapshotTreeTab tab)
    {
        var open = Tabs.Find(t => t.IsContainer == tab.IsContainer && t.Roots.SequenceEqual(tab.Roots));

        if (open is null)
        {
            Tabs.Add(tab);

            Refresh();
        }

        TabRequested?.Invoke(this, open ?? tab);
    }

    private Action? GetToggleContainer(TraceTreeSnapshotNode snapshot, SnapshotTreeTab? tab)
    {
        if (!IsContainerRoot(snapshot))
        {
            return null;
        }

        return tab is { } open ? () => TabRequested?.Invoke(this, open) : () => Toggle(State.ToggledContainers, snapshot.Key);
    }

    private static GraphDirection GetDirection(TraceTree tree, int root)
        => tree.GetDirection(root) == TraceTreeDirection.LeftRight ? GraphDirection.LeftRight : GraphDirection.TopDown;

    internal static bool IsHungRight(TraceTreeSnapshotNode snapshot) => snapshot is { IsOwned: true, IsInput: true, IsLeft: false };

    internal static GraphBoxPosition GetBoxPosition(TraceTreeSnapshotNode snapshot)
        => snapshot is { IsLeft: true, IsOwned: false, NodePosition: TraceTreeNodePosition.Bottom }
            ? GraphBoxPosition.Left
            : GetBoxPosition(snapshot.NodePosition);

    private static GraphBoxPosition GetBoxPosition(TraceTreeNodePosition position)
        => position switch
        {
            TraceTreeNodePosition.Left => GraphBoxPosition.Left,
            TraceTreeNodePosition.Right => GraphBoxPosition.Right,
            TraceTreeNodePosition.Split => GraphBoxPosition.Split,
            _ => GraphBoxPosition.Bottom
        };

    private static Dictionary<long, long> GetOwners(IReadOnlyList<TraceTreeSnapshotNode> snapshots)
    {
        var owners = new Dictionary<long, long>();

        var embedded = snapshots.Where(n => n.IsEmbedded).Select(n => n.Key).ToHashSet();

        foreach (var snapshot in snapshots)
        {
            owners[snapshot.Key] = embedded.Contains(snapshot.Parent) && owners.TryGetValue(snapshot.Parent, out var owner)
                ? owner
                : snapshot.Parent;
        }

        return owners;
    }

    private static long? GetRowNode(SnapshotTreeRowPlan plan, long node, int row)
        => row >= 0 && plan.Rows.TryGetValue(node, out var rows) && row < rows.Count ? rows[row].Node : null;

    internal static GraphLink GetFillLink(TraceTreeSnapshotNode snapshot,
                                          long target,
                                          Dictionary<long, long> owners,
                                          SnapshotTreeRowPlan plan)
    {
        var row = snapshot.IsEmbedded ? plan.EmbeddedRows.GetValueOrDefault(snapshot.Key, -1) : -1;

        var node = row >= 0 ? owners[snapshot.Key] : snapshot.Key;

        return new(node, row, target, true, snapshot.FillLabels.GetValueOrDefault(target), From: snapshot.Key, To: target);
    }

    private static QueryTreeCollapseItem GetCollapseItem(TraceTreeSnapshotNode snapshot,
                                                         long parent,
                                                         TracePosition at,
                                                         TracePosition? previous)
        => new(snapshot.Key, parent, !snapshot.IsStage && IsNew(snapshot.FromPosition, at, previous));

    private static bool IsLive(TraceTree tree, int stage, TracePosition at)
        => tree.Stages[stage].Span.From.Position <= at && at < tree.Stages[stage].Span.To.Position;

    private Action? GetOpen(ulong address, TracePosition at)
        => History.Store.GetBlock(address, at) is >= 0 and var block ? () => ShowMemory(block, address, at) : null;

    private QueryTreeRow CreateRow(TraceTreeSnapshotNode snapshot,
                                   int depth,
                                   string? index,
                                   string? name,
                                   TracePosition at,
                                   TracePosition? previous,
                                   QueryTreeFieldMenu? fieldMenu,
                                   Func<TraceTreeSnapshotNode, string, int, QueryTreeWatch?> getWatch)
    {
        var block = History.Store.GetBlock(snapshot.Address, at);

        var detail = name is null ? snapshot.Detail : snapshot.Value ?? snapshot.Title;

        return new QueryTreeRow
        {
            Index = index ?? string.Empty,
            Name = name ?? snapshot.Title,
            Detail = detail,
            MaximumNameLength = name is null ? snapshot.MaximumTitleLength : 0,
            MaximumDetailLength = detail == snapshot.Detail ? snapshot.MaximumDetailLength
                : detail == snapshot.Title ? snapshot.MaximumTitleLength
                : 0,
            ValueName = detail == snapshot.Value ? snapshot.ValueName : null,
            Cells = [.. snapshot.Cells.Select(c => new QueryTreeCell(c.Value,
                                                                     c.Address is not null,
                                                                     c.Address is > 0 and var address ? GetOpen(address, at) : null,
                                                                     c.IsId)
                                                   {
                                                       MaximumLength = c.MaximumLength,
                                                       MinimumWidth = SnapshotTreeRowPlan.GetMinimumValueWidth(c.ValueType),
                                                       Watch = getWatch(snapshot, c.Name, c.Index)
                                                   })],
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

    private string? GetOperatorName(TraceTreeSnapshotNode snapshot)
        => snapshot.Type == TraceTreeNodeType.Iterator && History.GetPlanNode(snapshot.Address) is { } plan
            ? GetOperatorName(plan)
            : null;

    private static string GetOperatorName(PlanNode plan) => $"{plan.PhysicalOperator} (Node {plan.NodeId})";

    private PlanNode? GetProfiledOperator(ulong address)
        => History.GetIteratorBlock(address) is >= 0 and var block
           && History.GetIteratorTarget(block) is { Type: IteratorTargetType.ProfilingIterator }
            ? History.GetPlanNode(address)
            : null;

    private QueryTreeNode CreateNode(TraceTree tree,
                                     TraceTreeSnapshotNode snapshot,
                                     TracePosition at,
                                     TracePosition? previous,
                                     IReadOnlyDictionary<long, string> previousNames,
                                     QueryTreeCollapse collapse,
                                     QueryTreeExpander expander,
                                     IReadOnlyList<QueryTreeRow> rows,
                                     bool isSummary,
                                     bool hasDetail,
                                     bool hasExpression,
                                     SnapshotTreeViewState state,
                                     HashSet<long> collapsedContainers,
                                     Dictionary<long, SnapshotTreeTab> tabContainers,
                                     QueryTreeFieldMenu? fieldMenu,
                                     QueryTreeActivity? activity,
                                     Func<TraceTreeSnapshotNode, TraceTreeBreakpointType, QueryTreeWatch?> getObjectWatch)
    {
        Action? setStart = snapshot.Key == state.Start ? null : () => SetStart(snapshot.Key);

        Action? clearStart = state.Start is null ? null : () => SetStart(null);

        if (snapshot.IsStage)
        {
            var stage = tree.Stages[snapshot.Stage];

            return new QueryTreeNode
            {
                Id = snapshot.Key,
                Name = snapshot.Title,
                Detail = snapshot.Detail,
                MaximumNameLength = snapshot.MaximumTitleLength,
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

        var operatorName = plan is not null
            ? GetOperatorName(plan)
            : snapshot.PanelRoot == snapshot.Key ? snapshot.Panel : snapshot.ContainerTitle;

        var containerTab = tabContainers.GetValueOrDefault(snapshot.Key);

        var container = snapshot.Container ?? (plan is null ? null : snapshot.Key);

        return new QueryTreeNode
        {
            Id = snapshot.Key,
            Name = snapshot.Title,
            Detail = snapshot.Detail,
            MaximumNameLength = snapshot.MaximumTitleLength,
            Operator = operatorName,
            OperatorIcon = plan is not null ? PlanIconResolver.GetAssetName(plan) : snapshot.ContainerIcon,
            Rows = rows,
            Activity = activity,
            Panel = snapshot.PanelRoot,
            Container = container,
            ContainerColour = ColourHelpers.FromHex(snapshot.ContainerColour),
            ContainerBadge = snapshot.ContainerBadge is { } containerBadge ? GetBadge(containerBadge) : null,
            Align = snapshot.Align,
            Badges = GetBadges(tree, snapshot.Name),
            Watch = getObjectWatch(snapshot, TraceTreeBreakpointType.Object),
            ContainerWatch = container == snapshot.Key ? getObjectWatch(snapshot, TraceTreeBreakpointType.Container) : null,
            ToolTip = string.Join(Environment.NewLine, GetToolTipLines(snapshot, wasName).Where(l => l.Length > 0)),
            IsNew = isNew,
            IsCollapsed = isCollapsed,
            IsPinned = IsNodePinned(snapshot),
            IsIdle = snapshot.IdleRoot == snapshot.Key,
            IsEmpty = snapshot.IsEmpty,
            IsObjectLink = snapshot.IsObjectLink,
            IsBottomRight = snapshot.IsBottomRight,
            IsData = SnapshotTreeRowPlan.IsData(snapshot),
            IsHeld = SnapshotTreeRowPlan.IsHeld(snapshot),
            Open = block >= 0 ? () => ShowMemory(block, snapshot.Address, at) : null,
            Toggle = collapse.HasChildren(snapshot.Key) ? () => Toggle(State.CollapsedNodes, snapshot.Key) : null,
            ExpandAll = expander.HasToggles(snapshot.Key) ? () => SetNodeExpanded(expander, snapshot.Key, true) : null,
            CollapseAll = expander.HasToggles(snapshot.Key) ? () => SetNodeExpanded(expander, snapshot.Key, false) : null,
            ToggleContainer = GetToggleContainer(snapshot, containerTab),
            OpenContainerTab = IsContainerRoot(snapshot) && containerTab is null
                ? GetOpenTab([snapshot.Key], true, operatorName ?? snapshot.Title)
                : null,
            SetStart = setStart,
            ClearStart = clearStart,
            IsContainerCollapsed = collapsedContainers.Contains(snapshot.Key),
            IsContainerInTab = containerTab is not null,
            IsSummary = isSummary,
            HasExpression = hasExpression,
            ToggleSummary = hasDetail ? () => Toggle(State.ToggledSummaries, snapshot.Key) : null,
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null,
            FieldMenu = fieldMenu
        };
    }

    private static QueryTreeActivity? GetActivity(SnapshotTreeActivityBuilder builder, TraceTreeSnapshotNode snapshot, TracePosition at)
        => snapshot.IsStage
            ? null
            : builder.GetActivity(snapshot.Address, snapshot.ObjectSize, snapshot.FieldAddress, at);

    private static string[] GetToolTipLines(TraceTreeSnapshotNode snapshot, string? wasName)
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

    private static QueryTreeBadge GetBadge(ObjectBadge badge)
        => new(badge.Name, ObjectBadgeBrush.GetColour(badge.Stage, badge.Index, badge.Count));

    private QueryTreeBadge[] GetBadges(TraceTree tree, string className)
    {
        var badges = Badges.GetOrAdd(className, c => [.. ObjectCategoryTable.Default.GetBadges(c).Select(GetBadge)]);

        return Array.Exists(badges, b => tree.IsBadgeHidden(b.Name)) ? [.. badges.Where(b => !tree.IsBadgeHidden(b.Name))] : badges;
    }

    private static string GetStatus(TraceTree tree, TracePosition at)
    {
        var path = new List<string>();

        for (var stage = tree.GetStage(at); stage >= 0; stage = tree.GetStageParent(stage))
        {
            path.Insert(0, tree.Stages[stage].Name);
        }

        return string.Join(StageSeparator, path);
    }

    private static bool IsNew(TracePosition position, TracePosition at, TracePosition? previous)
        => previous is { } from && from < at && position.IsKnown && from < position && position <= at;

    private static string GetAddressText(ulong address) => $"0x{address:X16}";

    private protected record SnapshotTreeRequest(TracePosition? Playhead,
                                                 TraceTree? Tree,
                                                 TracePosition? Position,
                                                 IReadOnlyDictionary<long, string> Names,
                                                 SnapshotTreeViewState State,
                                                 TraceTreeFields Fields,
                                                 int FieldsVersion,
                                                 SnapshotTreeActivityBuilder? Activity,
                                                 bool IsOffsetVisible,
                                                 TracePosition? FlowsAfter)
    {
        public int Root { get; init; } = TraceTree.AllStages;

        public List<SnapshotTreeTab> Tabs { get; init; } = [];

        public bool IsCurrentCallVisible { get; init; }

        public IReadOnlyDictionary<string, bool> CurrentCalls { get; init; } = new Dictionary<string, bool>();
    }

    private protected record SnapshotTreeLoad(TraceTree? Tree,
                                              TracePosition? Position,
                                              IReadOnlyDictionary<long, string> Names,
                                              QueryTreeScene Scene,
                                              string Status)
    {
        public static SnapshotTreeLoad Empty { get; } = new(null, null, new Dictionary<long, string>(), QueryTreeScene.Empty, string.Empty);

        public double Progress { get; init; }

        public TracePosition? FlowsAfter { get; init; }

        public QueryTreeExpander? Expander { get; init; }

        public List<TraceTreeSnapshotNode> Snapshots { get; init; } = [];

        public QueryTreeLayoutInput? LayoutInput { get; init; }
    }

    private protected sealed record SnapshotTreeParts(List<QueryTreeLayoutItem> Items,
                                                      List<GraphLink> Links,
                                                      Dictionary<long, string> Names,
                                                      int Unit,
                                                      TracePosition At,
                                                      QueryTreeLineage Lineage,
                                                      List<TraceTreeSnapshotNode> Snapshots,
                                                      List<TraceTreeSnapshotNode> NodeSnapshots,
                                                      QueryTreeExpander Expander);
}
