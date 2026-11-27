using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Timeline.Enums;
using InternalsViewer.Query.Plans.Model;
using InternalsViewer.UI.App.Controls.Query.Plan;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation.Enums;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

public sealed partial class CompilationTreeViewModel : ObservableObject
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

    private const string FieldSettingKey = "CompilationTreeFields";

    [ObservableProperty]
    private CompilationTreeScene _scene = CompilationTreeScene.Empty;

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
    private IReadOnlyList<CompilationTreeStage> _stages = [];

    [ObservableProperty]
    private IReadOnlyList<CompilationTreeRoot> _roots = [];

    [ObservableProperty]
    private CompilationTreeRoot? _selectedRoot;

    public CompilationTreeViewModel(MemoryHistoryViewModel history,
                                    ITraceNavigator navigator,
                                    Action<int, ulong, TracePosition> showMemory,
                                    CompilationTreeKind kind,
                                    SettingsService? settings = null)
    {
        History = history;

        Settings = settings;

        Kind = kind;

        Navigator = navigator;

        ShowMemory = showMemory;

        Loader = new PlayheadLoader<CompilationTreeLoad>(TimeSpan.FromMilliseconds(LoadInterval), Apply, b => IsLoading = b);

        _ = LoadFieldSettingsAsync();
    }

    public event EventHandler? ChangesChanged;

    public CompilationTreeKind Kind { get; }

    public string Title => Kind.GetDescription();

    public string Heading => IsExecution ? ExecutionHeading : CompilationHeading;

    public string Subtitle => IsExecution ? PathName : Status;

    public bool HasPath => PathStart is not null;

    public bool IsExecution => Kind == CompilationTreeKind.Execution;

    public bool IsCompilation => Kind == CompilationTreeKind.Compilation;

    public IReadOnlyList<TraceCompileChange> Changes => ShownTree?.Changes ?? [];

    private MemoryHistoryViewModel History { get; }

    private SettingsService? Settings { get; }

    private Dictionary<string, CompilationTreeFieldSetting> FieldSettings { get; set; } = [];

    private int FieldsVersion { get; set; }

    private ITraceNavigator Navigator { get; }

    private Action<int, ulong, TracePosition> ShowMemory { get; }

    private PlayheadLoader<CompilationTreeLoad> Loader { get; }

    private TracePosition? Playhead { get; set; }

    private bool IsOpening { get; set; } = true;

    private TraceCompileTree? ShownTree { get; set; }

    private TracePosition? ShownPosition { get; set; }

    private IReadOnlyDictionary<long, string> ShownNames { get; set; } = new Dictionary<long, string>();

    private List<CompilationTreeFixedLayout> FixedLayouts { get; } = [];

    private IReadOnlyDictionary<long, string> ShownFields { get; set; } = new Dictionary<long, string>();

    private HashSet<long> CollapsedNodes { get; } = [];

    private HashSet<(long Node, int Row)> ToggledRows { get; } = [];

    private HashSet<(long Owner, string Field)> ToggledLists { get; } = [];

    private HashSet<long> CollapsedContainers { get; } = [];

    private ConcurrentDictionary<string, CompilationTreeBadge[]> Badges { get; } = new();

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
        var request = new CompilationTreeRequest(Playhead,
                                                 ShownTree,
                                                 ShownPosition,
                                                 ShownNames,
                                                 [.. CollapsedNodes],
                                                 [.. ToggledRows],
                                                 [.. ToggledLists],
                                                 [.. CollapsedContainers],
                                                 SelectedRoot?.Stage ?? TraceCompileTree.AllStages,
                                                 [.. FixedLayouts],
                                                 IsFocused ? PathStart : null,
                                                 GetFields(),
                                                 FieldsVersion);

        Loader.Request(() => Load(request));
    }

    public void SelectRoot(CompilationTreeRoot root)
    {
        SelectedRoot = root;

        if (Stages.FirstOrDefault(s => s.Stage == root.Stage) is { } stage)
        {
            Navigator.MovePlayhead(stage.Point);
        }
    }

    public void Close()
    {
        Navigator.HighlightMemory(null);

        Loader.Cancel();

        Scene = CompilationTreeScene.Empty;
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

    partial void OnSelectedRootChanged(CompilationTreeRoot? value) => Refresh();

    partial void OnIsFocusedChanged(bool value) => Refresh();

    private async Task LoadFieldSettingsAsync()
    {
        if (Settings is null
            || await Settings.ReadSettingAsync<Dictionary<string, CompilationTreeFieldSetting>>(FieldSettingKey) is not { Count: > 0 } saved)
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

    private CompilationTreeFieldMenu? GetFieldMenu(TraceCompileTree tree, int root, TraceCompileSnapshotNode node)
    {
        if (node.LayoutClass.Length == 0)
        {
            return null;
        }

        var hasValue = node.Headings.Count == 0 && (node.IsData || node.Properties.Any(p => p.IsValue));

        return new CompilationTreeFieldMenu(() => GetFieldChoices(tree, root, node.LayoutClass, hasValue),
                                            field => ToggleField(tree, root, node.LayoutClass, hasValue, field),
                                            () => ResetFields(node.LayoutClass));
    }

    private List<CompilationTreeFieldChoice> GetFieldChoices(TraceCompileTree tree, int root, string layoutClass, bool hasValue)
    {
        var setting = FieldSettings.GetValueOrDefault(layoutClass);

        var choices = tree.GetFieldChoices(layoutClass, root).ToList();

        if ((hasValue || setting?.Hidden.Contains(TraceCompileFields.ValueField) == true)
            && choices.TrueForAll(c => c.Name != TraceCompileFields.ValueField))
        {
            choices.Insert(0, new TraceCompileFieldChoice(TraceCompileFields.ValueField, true));
        }

        return [.. choices.OrderBy(c => c.Name != TraceCompileFields.ValueField)
                          .Select(c => new CompilationTreeFieldChoice(c.Name,
                                                                      c.IsDefault
                                                                          ? setting?.Hidden.Contains(c.Name) != true
                                                                          : setting?.Shown.Contains(c.Name) == true,
                                                                      c.IsDefault))];
    }

    private void ToggleField(TraceCompileTree tree, int root, string layoutClass, bool hasValue, string field)
    {
        if (GetFieldChoices(tree, root, layoutClass, hasValue).FirstOrDefault(c => c.Name == field) is not { } choice)
        {
            return;
        }

        var setting = FieldSettings.GetValueOrDefault(layoutClass) ?? new CompilationTreeFieldSetting();

        var changes = choice.IsDefault ? setting.Hidden : setting.Shown;

        if (!changes.Remove(field))
        {
            changes.Add(field);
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
            : Scene.Boxes.SelectMany(b => b.Rows).FirstOrDefault(r => r.Node == start)?.Name
              ?? Scene.Boxes.FirstOrDefault(b => b.Node == start)?.Name
              ?? string.Empty;
    }

    [RelayCommand]
    private void PreviousRow() => MoveRow(false);

    [RelayCommand]
    private void NextRow() => MoveRow(true);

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

    private void MoveToFirstRow(CompilationTreeLoad load)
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

    private void SetNodeExpanded(CompilationTreeExpander expander, long node, bool isExpanded)
    {
        expander.SetNode(node, isExpanded, CollapsedNodes, ToggledRows);

        Refresh();
    }

    private void SetRowExpanded(CompilationTreeExpander expander, long node, int row, bool isExpanded)
    {
        expander.SetRow(node, row, isExpanded, CollapsedNodes, ToggledRows);

        Refresh();
    }

    private void Apply(CompilationTreeLoad load)
    {
        if (ShownTree is not null && !ReferenceEquals(ShownTree, load.Tree))
        {
            CollapsedNodes.Clear();

            ToggledRows.Clear();

            ToggledLists.Clear();

            CollapsedContainers.Clear();
        }

        var isNewTree = !ReferenceEquals(ShownTree, load.Tree);

        ShownTree = load.Tree;

        ShownPosition = load.Position;

        ShownNames = load.Names;

        KeepFixedLayout(load.Fixed, isNewTree);

        ShownFields = load.Fields;

        Scene = load.Scene;

        Status = load.Status;

        EmptyText = load.Tree is not null ? string.Empty : Kind == CompilationTreeKind.Execution ? NoExecution : NoCompilation;

        ChangeText = load.Change?.Text ?? string.Empty;

        ChangeColour = load.Change?.Colour ?? default;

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

    private CompilationTreeLoad Load(CompilationTreeRequest request)
    {
        var trees = History.GetCompileTrees();

        var tree = trees.Count == 0 ? null : GetTree(trees, request.Playhead);

        var run = tree is null ? -1 : GetRunStage(tree);

        if (tree is null || Kind == CompilationTreeKind.Execution && run < 0)
        {
            return new CompilationTreeLoad(null,
                                           null,
                                           new Dictionary<long, string>(),
                                           CompilationTreeScene.Empty,
                                           string.Empty,
                                           null,
                                           null,
                                           new Dictionary<long, string>());
        }

        var isSameTree = ReferenceEquals(tree, request.Tree);

        var root = Kind == CompilationTreeKind.Execution ? run : isSameTree ? request.Root : TraceCompileTree.AllStages;

        var collapsedNodes = isSameTree ? request.CollapsedNodes : [];

        var toggledRows = isSameTree ? request.ToggledRows : [];

        var toggledLists = isSameTree ? request.ToggledLists : [];

        var collapsedContainers = isSameTree ? request.CollapsedContainers : [];

        var previous = isSameTree ? request.Position : null;

        var previousNames = isSameTree ? request.Names : new Dictionary<long, string>();

        var position = request.Playhead ?? tree.ToPosition;

        if (Kind == CompilationTreeKind.Execution && position < tree.Stages[run].Span.From.Position)
        {
            position = tree.RunPoint?.Position ?? tree.Stages[run].Span.From.Position;
        }

        if (Kind == CompilationTreeKind.Compilation && run >= 0 && GetCompilationEnd(tree, run) is var end && position > end)
        {
            position = end;
        }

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
                               request.Focus);

        var fixedLayout = Kind == CompilationTreeKind.Execution && request.Focus is null
            ? GetFixedLayout(tree,
                             root,
                             parts.At,
                             request.Fixed,
                             collapsedNodes,
                             toggledRows,
                             toggledLists,
                             collapsedContainers,
                             request.Fields,
                             request.FieldsVersion)
            : null;

        var scene = fixedLayout is null
            ? CompilationTreeLayout.Build(parts.Items, parts.Unit, parts.Links, tree.GetDirection(root), parts.Lineage)
            : CompilationTreeLayout.Place(fixedLayout.Scene, parts.Items.Select(i => i.Box), parts.Lineage);

        if (Kind == CompilationTreeKind.Compilation)
        {
            scene = WithoutValues(scene);
        }

        return new CompilationTreeLoad(tree,
                                       parts.At,
                                       parts.Names,
                                       scene,
                                       GetStatus(tree, parts.At),
                                       IsCompilation ? GetChange(tree, parts.At) : null,
                                       fixedLayout,
                                       parts.Fields);
    }

    private void KeepFixedLayout(CompilationTreeFixedLayout? layout, bool isNewTree)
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

    private CompilationTreeFixedLayout? GetFixedLayout(TraceCompileTree tree,
                                                       int root,
                                                       TracePosition at,
                                                       IReadOnlyList<CompilationTreeFixedLayout> known,
                                                       HashSet<long> collapsedNodes,
                                                       HashSet<(long Node, int Row)> toggledRows,
                                                       HashSet<(long Owner, string Field)> toggledLists,
                                                       HashSet<long> collapsedContainers,
                                                       TraceCompileFields fields,
                                                       int fieldsVersion)
    {
        if (tree.Stages.FirstOrDefault(s => s.Role == TraceStageRole.Run) is not { } run || at < run.Span.From.Position)
        {
            return null;
        }

        if (known.FirstOrDefault(f => f.FieldsVersion == fieldsVersion
                                      && f.Matches(tree, root, collapsedNodes, toggledRows, toggledLists, collapsedContainers)) is { } found)
        {
            return found;
        }

        var parts = BuildParts(tree,
                               root,
                               tree.RunPoint?.Position ?? run.Span.From.Position,
                               null,
                               new Dictionary<long, string>(),
                               collapsedNodes,
                               toggledRows,
                               toggledLists,
                               collapsedContainers,
                               fields);

        var scene = CompilationTreeLayout.Build(parts.Items, parts.Unit, parts.Links, tree.GetDirection(root), parts.Lineage);

        return new CompilationTreeFixedLayout(tree, root, collapsedNodes, toggledRows, toggledLists, collapsedContainers, scene)
        {
            FieldsVersion = fieldsVersion
        };
    }

    private CompilationTreeParts BuildParts(TraceCompileTree tree,
                                            int root,
                                            TracePosition position,
                                            TracePosition? previous,
                                            IReadOnlyDictionary<long, string> previousNames,
                                            HashSet<long> collapsedNodes,
                                            HashSet<(long Node, int Row)> toggledRows,
                                            HashSet<(long Owner, string Field)> toggledLists,
                                            HashSet<long> collapsedContainers,
                                            TraceCompileFields fields,
                                            long? focus = null)
    {
        var snapshot = tree.GetSnapshot(position, root, fields);

        var at = snapshot.Position;

        var nodes = focus is { } start ? CompilationTreeFocus.Apply(snapshot.Nodes, start) : snapshot.Nodes;

        var owners = GetOwners(nodes);

        var boxes = nodes.Where(n => !IsEmbedded(n)).ToList();

        var plan = CompilationTreeRowPlan.Build(nodes,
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
                                                a => GetOpen(a, at));

        var anchored = boxes.Where(n => plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                            .ToLookup(n => (Node: owners[n.Key].Box, Row: plan.Anchors[n.Key]), n => n.Key);

        var collapsedByDefault = boxes.Where(n => n.IsCollapsed && plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                          .Select(n => (owners[n.Key].Box, plan.Anchors[n.Key]))
                          .ToHashSet();

        var collapsedRows = collapsedByDefault.Concat(toggledRows)
                                              .Where(r => collapsedByDefault.Contains(r) != toggledRows.Contains(r))
                                              .ToHashSet();

        var hidden = boxes.Where(n => plan.Anchors.TryGetValue(n.Key, out var row) && collapsedRows.Contains((owners[n.Key].Box, row)))
                          .Select(n => n.Key)
                          .ToHashSet();

        var containerBoxes = boxes.Select(n => (n.Key, owners[n.Key].Box, IsContainerRoot(n))).ToList();

        var (inside, moved) = CompilationTreeCollapse.GetContainerCollapse(containerBoxes, collapsedContainers);

        hidden.UnionWith(inside);

        long GetParent(TraceCompileSnapshotNode node) => moved.TryGetValue(node.Key, out var container) ? container : owners[node.Key].Box;

        var collapse = CompilationTreeCollapse.Build(boxes.Select(n => GetCollapseItem(n, GetParent(n), at, previous)).ToList(),
                                                   collapsedNodes,
                                                   hidden);

        var allLinks = nodes.Where(n => n.Links.Count > 0)
                            .SelectMany(n => n.Links.Select(t => GetLink(n, t, owners, plan)))
                            .ToList();

        var linkedRows = GetLinkedRows(anchored, plan, allLinks);

        var expander = new CompilationTreeExpander(collapse, linkedRows.ToLookup(r => r.Node, r => r.Row), anchored, collapsedByDefault);

        var items = new List<CompilationTreeLayoutItem>();

        foreach (var node in boxes.Where(n => collapse.IsVisible(n.Key)))
        {
            var nodeRows = plan.Rows.GetValueOrDefault(node.Key) ?? new List<CompilationTreeRow>();

            var box = CreateBox(tree,
                                node,
                                at,
                                previous,
                                previousNames,
                                collapse,
                                expander,
                                nodeRows,
                                collapsedContainers,
                                GetFieldMenu(tree, root, node));

            var isMoved = moved.ContainsKey(node.Key);

            items.Add(new CompilationTreeLayoutItem(box,
                                                    GetParent(node),
                                                    false,
                                                    isMoved ? -1 : plan.Anchors.GetValueOrDefault(node.Key, -1),
                                                    !isMoved && node.IsOwned,
                                                    !isMoved && node.IsWrapped,
                                                    !isMoved && node.IsOwned && node.IsInput));
        }

        var names = nodes.Where(n => !n.IsStage).ToDictionary(n => n.Key, n => n.Name);

        MarkLinkedRows(plan, linkedRows, collapsedRows, expander);

        var shownBoxes = boxes.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

        (long Box, int Row) GetShown(long box, int row)
        {
            while (!collapse.IsVisible(box) && shownBoxes.TryGetValue(box, out var node))
            {
                row = moved.ContainsKey(box) ? -1 : plan.Anchors.GetValueOrDefault(box, -1);

                box = GetParent(node);
            }

            return (box, row);
        }

        var links = allLinks.Where(l => !collapsedRows.Contains((l.Source, l.Row)))
                            .Concat(nodes.SelectMany(n => n.Fills.Select(t => GetFillLink(n, t))))
                            .Select(l => GetShownLink(l, GetShown))
                            .OfType<CompilationTreeLink>()
                            .ToList();

        var lineage = new CompilationTreeLineage(nodes.Where(n => n.Sources.Count > 0)
                                                      .DistinctBy(n => n.Key)
                                                      .ToDictionary(n => n.Key, n => n.Sources),
                                                 nodes.Where(n => n.Via.Count > 0)
                                                      .DistinctBy(n => n.Key)
                                                      .ToDictionary(n => n.Key, n => n.Via));

        return new CompilationTreeParts(items, links, names, snapshot.Unit, at, lineage, GetFields(nodes));
    }

    private static Dictionary<long, string> GetFields(IReadOnlyList<TraceCompileSnapshotNode> nodes)
    {
        var detached = nodes.Where(n => n.IsDetached).Select(n => n.Key).ToHashSet();

        return nodes.Where(n => detached.Contains(n.Parent)).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Title);
    }

    private static bool IsContainerRoot(TraceCompileSnapshotNode node) => node.Container == node.Key;

    private static List<(long Node, int Row)> GetLinkedRows(ILookup<(long Node, int Row), long> anchored,
                                                           CompilationTreeRowPlan plan,
                                                           List<CompilationTreeLink> links)
        => anchored.Select(a => a.Key)
                   .Concat(links.Where(l => l.Row >= 0).Select(l => (Node: l.Source, l.Row)))
                   .Distinct()
                   .Where(r => plan.Rows.TryGetValue(r.Node, out var rows) && r.Row < rows.Count)
                   .ToList();

    private void MarkLinkedRows(CompilationTreeRowPlan plan,
                                List<(long Node, int Row)> linkedRows,
                                HashSet<(long Node, int Row)> collapsedRows,
                                CompilationTreeExpander expander)
    {
        foreach (var (box, row) in linkedRows)
        {
            var rows = plan.Rows[box];

            rows[row].IsLinked = true;

            rows[row].IsCollapsed = collapsedRows.Contains((box, row));

            rows[row].Toggle = () => ToggleRow(box, row);

            rows[row].ExpandAll = () => SetRowExpanded(expander, box, row, true);

            rows[row].CollapseAll = () => SetRowExpanded(expander, box, row, false);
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

    private static Dictionary<long, (long Box, int Depth)> GetOwners(IReadOnlyList<TraceCompileSnapshotNode> nodes)
    {
        var owners = new Dictionary<long, (long Box, int Depth)>();

        var embedded = nodes.Where(IsEmbedded).Select(n => n.Key).ToHashSet();

        foreach (var node in nodes)
        {
            if (!embedded.Contains(node.Parent) || !owners.TryGetValue(node.Parent, out var parent))
            {
                owners[node.Key] = (node.Parent, 0);
            }
            else
            {
                owners[node.Key] = (parent.Box, IsEmbedded(node) ? parent.Depth + 1 : 0);
            }
        }

        return owners;
    }

    private static bool IsEmbedded(TraceCompileSnapshotNode node) => node.Type == TraceCompileNodeType.EmbeddedObject;

    private static CompilationTreeLink GetLink(TraceCompileSnapshotNode node,
                                               long target,
                                               Dictionary<long, (long Box, int Depth)> owners,
                                               CompilationTreeRowPlan plan)
    {
        var box = IsEmbedded(node) ? owners[node.Key].Box : node.Key;

        var row = plan.LinkAnchors.TryGetValue((node.Key, target), out var anchor)
            ? anchor
            : plan.EmbeddedRows.GetValueOrDefault(node.Key, -1);

        var (targetRow, targetNode) = GetTargetRow(node, target, owners, plan);

        return new(box, row, target, TargetRow: targetRow, From: GetRowNode(plan, box, row) ?? node.Key, To: targetNode);
    }

    internal static (int Row, long Node) GetTargetRow(TraceCompileSnapshotNode node,
                                                      long target,
                                                      Dictionary<long, (long Box, int Depth)> owners,
                                                      CompilationTreeRowPlan plan)
    {
        var rows = node.Sources.Where(s => s != target && owners.TryGetValue(s, out var owner) && owner.Box == target)
                               .Select(s => (Row: plan.EmbeddedRows.GetValueOrDefault(s, -1), Node: s))
                               .Where(r => r.Row >= 0)
                               .DistinctBy(r => r.Row)
                               .ToList();

        return rows.Count == 1 ? rows[0] : (-1, target);
    }

    private static long? GetRowNode(CompilationTreeRowPlan plan, long box, int row)
        => row >= 0 && plan.Rows.TryGetValue(box, out var rows) && row < rows.Count ? rows[row].Node : null;

    internal static CompilationTreeLink? GetShownLink(CompilationTreeLink link, Func<long, int, (long Box, int Row)> getShown)
    {
        var (source, row) = getShown(link.Source, link.Row);

        var (target, targetRow) = getShown(link.Target, link.TargetRow);

        return source == target ? null : link with { Source = source, Row = row, Target = target, TargetRow = targetRow };
    }

    private static CompilationTreeLink GetFillLink(TraceCompileSnapshotNode node, long target)
        => new(node.Key, -1, target, true, node.FillLabels.GetValueOrDefault(target), From: node.Key, To: target);

    private static CompilationTreeCollapseItem GetCollapseItem(TraceCompileSnapshotNode node,
                                                       long parent,
                                                       TracePosition at,
                                                       TracePosition? previous)
        => new(node.Key, parent, !node.IsStage && IsNew(node.FromPosition, at, previous));

    private static IReadOnlyList<CompilationTreeStage> GetStages(TraceCompileTree? tree)
        => tree is null
            ? new List<CompilationTreeStage>()
            : tree.Stages
                  .Select((s, i) => (Stage: s, Index: i))
                  .Where(s => s.Stage.Role != TraceStageRole.Compilation)
                  .Select(s => new CompilationTreeStage(s.Stage.Name, tree.GetResultPoint(s.Index), s.Index))
                  .ToList();

    private static CompilationTreeRoot? GetDefaultRoot(TraceCompileTree? tree, IReadOnlyList<CompilationTreeRoot> roots)
        => roots.FirstOrDefault(r => tree is not null && r.Stage >= 0 && tree.Stages[r.Stage].Role == TraceStageRole.Run)
           ?? roots.FirstOrDefault();

    private IReadOnlyList<CompilationTreeRoot> GetRoots(TraceCompileTree? tree, IReadOnlyList<CompilationTreeStage> stages)
    {
        if (tree is null || stages.Count == 0)
        {
            return [];
        }

        var run = GetRunStage(tree);

        if (Kind == CompilationTreeKind.Execution)
        {
            return [.. stages.Where(s => s.Stage == run).Select(s => new CompilationTreeRoot(s.Name, s.Stage))];
        }

        var runStart = run >= 0 ? tree.Stages[run].Span.From.Position : (TracePosition?)null;

        return
        [
            new CompilationTreeRoot(AllStagesName, TraceCompileTree.AllStages),
            .. stages.Where(s => runStart is not { } start || tree.Stages[s.Stage].Span.From.Position < start)
                     .Select(s => new CompilationTreeRoot(s.Name, s.Stage))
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

    private static CompilationTreeScene WithoutValues(CompilationTreeScene scene)
        => new(scene.Boxes, scene.Lines, scene.Connections, scene.Hops, scene.Width, scene.Height, scene.Focus)
        {
            Panels = scene.Panels,
            Containers = scene.Containers,
            Labels = scene.Labels,
            ValuesHidden = scene.Boxes.Select(b => b.Node).ToHashSet()
        };

    private static bool IsLive(TraceCompileTree tree, int stage, TracePosition at)
        => tree.Stages[stage].Span.From.Position <= at && at < tree.Stages[stage].Span.To.Position;

    private Action? GetOpen(ulong address, TracePosition at)
        => History.Store.GetBlock(address, at) is >= 0 and var block ? () => ShowMemory(block, address, at) : null;

    private CompilationTreeRow CreateRow(TraceCompileSnapshotNode node,
                                         int depth,
                                         string? index,
                                         string? name,
                                         TracePosition at,
                                         TracePosition? previous,
                                         CompilationTreeFieldMenu? fieldMenu)
    {
        var block = History.Store.GetBlock(node.Address, at);

        var detail = name is null ? node.Detail : node.Value ?? node.Title;

        return new CompilationTreeRow
        {
            Index = index ?? string.Empty,
            Name = name ?? node.Title,
            Detail = detail,
            Cells = [.. node.Cells.Select(c => new CompilationTreeCell(c.Value,
                                                                      c.Address is not null,
                                                                      c.Address is > 0 and var address ? GetOpen(address, at) : null))],
            Depth = depth,
            IsData = node.IsData && detail == node.Value,
            IsHeld = node.IsHeld && (!node.IsData || detail == node.Value),
            Node = node.Key,
            ToolTip = string.Join(Environment.NewLine, GetToolTipLines(node, null).Where(l => l.Length > 0)),
            IsNew = IsNew(node.FromPosition, at, previous),
            IsCurrent = node.IsCurrent,
            IsOutput = node.IsOutput,
            Open = block >= 0 ? () => ShowMemory(block, node.Address, at) : null,
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null,
            FieldMenu = fieldMenu
        };
    }

    private string? GetOperatorName(TraceCompileSnapshotNode node)
        => node.Type == TraceCompileNodeType.Iterator ? History.GetPlanNode(node.Address)?.PhysicalOperator : null;

    private PlanNode? GetProfiledOperator(ulong address)
        => History.GetIteratorBlock(address) is >= 0 and var block
           && History.GetIteratorTarget(block) is { Type: IteratorTargetType.ProfilingIterator }
            ? History.GetPlanNode(address)
            : null;

    private CompilationTreeBox CreateBox(TraceCompileTree tree,
                                         TraceCompileSnapshotNode node,
                                         TracePosition at,
                                         TracePosition? previous,
                                         IReadOnlyDictionary<long, string> previousNames,
                                         CompilationTreeCollapse collapse,
                                         CompilationTreeExpander expander,
                                         IReadOnlyList<CompilationTreeRow> rows,
                                         HashSet<long> collapsedContainers,
                                         CompilationTreeFieldMenu? fieldMenu)
    {
        if (node.IsStage)
        {
            var stage = tree.Stages[node.Stage];

            return new CompilationTreeBox
            {
                Node = node.Key,
                Name = node.Title,
                Detail = node.Detail,
                ToolTip = string.Join(Environment.NewLine, node.Title, stage.Node.Symbol),
                IsStage = true,
                IsActive = IsLive(tree, node.Stage, at),
                Open = () => Navigator.ZoomToCall(stage.Node, stage.Span.CallIndex)
            };
        }

        var block = History.Store.GetBlock(node.Address, at);

        var isCollapsed = collapse.IsCollapsed(node.Key);

        var wasName = previousNames.TryGetValue(node.Key, out var name) && name != node.Name ? name : null;

        var isNew = IsNew(node.FromPosition, at, previous)
                    || wasName is not null
                    || rows.Any(r => r.IsNew)
                    || (isCollapsed && collapse.HasNewInside(node.Key));

        var plan = rows.Count == 0 ? GetProfiledOperator(node.Address) : null;

        return new CompilationTreeBox
        {
            Node = node.Key,
            Name = node.Title,
            Detail = node.Detail,
            Operator = plan?.PhysicalOperator,
            OperatorIcon = plan is null ? null : PlanIconResolver.GetAssetName(plan),
            Rows = rows,
            Panel = node.PanelRoot,
            Container = node.Container ?? (plan is null ? null : node.Key),
            Align = node.Align,
            Badges = GetBadges(node.Name),
            ToolTip = string.Join(Environment.NewLine, GetToolTipLines(node, wasName).Where(l => l.Length > 0)),
            IsNew = isNew,
            IsCollapsed = isCollapsed,
            IsOutside = node.IsOutside,
            IsObjectLink = node.IsObjectLink,
            IsData = CompilationTreeRowPlan.IsData(node),
            IsHeld = CompilationTreeRowPlan.IsHeld(node),
            Open = block >= 0 ? () => ShowMemory(block, node.Address, at) : null,
            Toggle = collapse.HasChildren(node.Key) ? () => ToggleNode(node.Key) : null,
            ExpandAll = expander.HasToggles(node.Key) ? () => SetNodeExpanded(expander, node.Key, true) : null,
            CollapseAll = expander.HasToggles(node.Key) ? () => SetNodeExpanded(expander, node.Key, false) : null,
            ToggleContainer = IsContainerRoot(node) ? () => ToggleContainer(node.Key) : null,
            IsContainerCollapsed = collapsedContainers.Contains(node.Key),
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null,
            FieldMenu = fieldMenu
        };
    }

    private static string[] GetToolTipLines(TraceCompileSnapshotNode node, string? wasName)
        =>
        [
            node.Title,
            node.ObjectClass != node.Name ? node.ObjectClass : string.Empty,
            node.Value is { } value ? ValuePrefix + value : string.Empty,
            node.ValueType is { } valueType ? TypePrefix + valueType : string.Empty,
            wasName is null ? string.Empty : WasPrefix + wasName,
            node.Address == 0 ? string.Empty : GetAddressText(node.Address),
            node.FromPosition.IsKnown ? ConstructedAtPrefix + node.FromPosition : string.Empty
        ];

    private CompilationTreeBadge[] GetBadges(string className)
        => Badges.GetOrAdd(className,
                           c => [.. ObjectCategoryTable.Default
                                                       .GetBadges(c)
                                                       .Select(b => new CompilationTreeBadge(b.Name,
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

    private CompilationTreeChange? GetChange(TraceCompileTree tree, TracePosition at)
        => tree.GetLatestChange(at) is { } change
            ? new CompilationTreeChange(History.GetWriterLabel(change.ReplayNodeIndex), History.GetCategoryColour(change.ReplayNodeIndex))
            : null;

    private static bool IsNew(TracePosition position, TracePosition at, TracePosition? previous)
        => previous is { } from && from < at && position.IsKnown && from < position && position <= at;

    private static string GetAddressText(ulong address) => $"0x{address:X16}";

    private sealed record CompilationTreeRequest(TracePosition? Playhead,
                                                 TraceCompileTree? Tree,
                                                 TracePosition? Position,
                                                 IReadOnlyDictionary<long, string> Names,
                                                 HashSet<long> CollapsedNodes,
                                                 HashSet<(long Node, int Row)> ToggledRows,
                                                 HashSet<(long Owner, string Field)> ToggledLists,
                                                 HashSet<long> CollapsedContainers,
                                                 int Root,
                                                 IReadOnlyList<CompilationTreeFixedLayout> Fixed,
                                                 long? Focus,
                                                 TraceCompileFields Fields,
                                                 int FieldsVersion);

    private sealed record CompilationTreeLoad(TraceCompileTree? Tree,
                                              TracePosition? Position,
                                              IReadOnlyDictionary<long, string> Names,
                                              CompilationTreeScene Scene,
                                              string Status,
                                              CompilationTreeChange? Change,
                                              CompilationTreeFixedLayout? Fixed,
                                              IReadOnlyDictionary<long, string> Fields);

    private sealed record CompilationTreeParts(List<CompilationTreeLayoutItem> Items,
                                               List<CompilationTreeLink> Links,
                                               Dictionary<long, string> Names,
                                               int Unit,
                                               TracePosition At,
                                               CompilationTreeLineage Lineage,
                                               Dictionary<long, string> Fields);

    private sealed record CompilationTreeFixedLayout(TraceCompileTree Tree,
                                                     int Root,
                                                     HashSet<long> CollapsedNodes,
                                                     HashSet<(long Node, int Row)> ToggledRows,
                                                     HashSet<(long Owner, string Field)> ToggledLists,
                                                     HashSet<long> CollapsedContainers,
                                                     CompilationTreeScene Scene)
    {
        public int FieldsVersion { get; init; }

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

    private sealed record CompilationTreeChange(string Text, Windows.UI.Color Colour);
}
