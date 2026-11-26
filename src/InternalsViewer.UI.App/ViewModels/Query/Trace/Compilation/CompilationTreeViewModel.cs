using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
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
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

public sealed partial class CompilationTreeViewModel : ObservableObject
{
    private const string TreeTitle = "Compilation Tree";

    private const string NoCompilation = "No Compilation in This Trace";

    private const string AllStagesName = "Compilation (All)";

    private const string StageSeparator = " › ";

    private const string WasPrefix = "Was ";

    private const string ConstructedAtPrefix = "Constructed at ";

    private const string ValuePrefix = "Value: ";

    private const string TypePrefix = "Type: ";

    private const int LoadInterval = 30;

    [ObservableProperty]
    private CompilationTreeScene _scene = CompilationTreeScene.Empty;

    [ObservableProperty]
    private string _status = string.Empty;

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
                                    Action<int, ulong, TracePosition> showMemory)
    {
        History = history;

        Navigator = navigator;

        ShowMemory = showMemory;

        Loader = new PlayheadLoader<CompilationTreeLoad>(TimeSpan.FromMilliseconds(LoadInterval), Apply, b => IsLoading = b);
    }

    public event EventHandler? ChangesChanged;

    public string Title => TreeTitle;

    public IReadOnlyList<TraceCompileChange> Changes => ShownTree?.Changes ?? [];

    private MemoryHistoryViewModel History { get; }

    private ITraceNavigator Navigator { get; }

    private Action<int, ulong, TracePosition> ShowMemory { get; }

    private PlayheadLoader<CompilationTreeLoad> Loader { get; }

    private TracePosition? Playhead { get; set; }

    private TraceCompileTree? ShownTree { get; set; }

    private TracePosition? ShownPosition { get; set; }

    private IReadOnlyDictionary<long, string> ShownNames { get; set; } = new Dictionary<long, string>();

    private HashSet<long> CollapsedNodes { get; } = [];

    private HashSet<(long Node, int Row)> ToggledRows { get; } = [];

    private ConcurrentDictionary<string, CompilationTreeBadge[]> Badges { get; } = new();

    public void SetPlayhead(TracePosition? position)
    {
        if (position is null)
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
                                                 SelectedRoot?.Stage ?? TraceCompileTree.AllStages);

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

    partial void OnSelectedRootChanged(CompilationTreeRoot? value) => Refresh();

    private void ToggleNode(long node)
    {
        if (!CollapsedNodes.Remove(node))
        {
            CollapsedNodes.Add(node);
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
        }

        var isNewTree = !ReferenceEquals(ShownTree, load.Tree);

        ShownTree = load.Tree;

        ShownPosition = load.Position;

        ShownNames = load.Names;

        Scene = load.Scene;

        Status = load.Status;

        EmptyText = load.Tree is null ? NoCompilation : string.Empty;

        ChangeText = load.Change?.Text ?? string.Empty;

        ChangeColour = load.Change?.Colour ?? default;

        if (isNewTree)
        {
            Stages = GetStages(load.Tree);

            Roots = GetRoots(Stages);

            SelectedRoot = GetDefaultRoot(load.Tree, Roots);
        }

        if (isNewTree && load.Tree is not null)
        {
            ChangesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private CompilationTreeLoad Load(CompilationTreeRequest request)
    {
        var trees = History.GetCompileTrees();

        if (trees.Count == 0)
        {
            return new CompilationTreeLoad(null, null, new Dictionary<long, string>(), CompilationTreeScene.Empty, string.Empty, null);
        }

        var tree = GetTree(trees, request.Playhead);

        var isSameTree = ReferenceEquals(tree, request.Tree);

        var root = isSameTree ? request.Root : TraceCompileTree.AllStages;

        var snapshot = tree.GetSnapshot(request.Playhead ?? tree.ToPosition, root);

        var at = snapshot.Position;

        var previous = isSameTree ? request.Position : null;

        var previousNames = isSameTree ? request.Names : new Dictionary<long, string>();

        var owners = GetOwners(snapshot.Nodes);

        var boxes = snapshot.Nodes.Where(n => !IsEmbedded(n)).ToList();

        var plan = CompilationTreeRowPlan.Build(snapshot.Nodes, (n, depth, index, name) => CreateRow(n, depth, index, name, at, previous));

        var toggledRows = isSameTree ? request.ToggledRows : [];

        var anchored = boxes.Where(n => plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                            .ToLookup(n => (Node: owners[n.Key].Box, Row: plan.Anchors[n.Key]), n => n.Key);

        var folded = boxes.Where(n => n.IsFolded && plan.Anchors.TryGetValue(n.Key, out var row) && row >= 0)
                          .Select(n => (owners[n.Key].Box, plan.Anchors[n.Key]))
                          .ToHashSet();

        var collapsedRows = folded.Concat(toggledRows).Where(r => folded.Contains(r) != toggledRows.Contains(r)).ToHashSet();

        var hidden = boxes.Where(n => plan.Anchors.TryGetValue(n.Key, out var row) && collapsedRows.Contains((owners[n.Key].Box, row)))
                          .Select(n => n.Key)
                          .ToHashSet();

        var folding = CompilationTreeFolding.Build(boxes.Select(n => GetFoldItem(n, owners[n.Key].Box, at, previous)).ToList(),
                                                   isSameTree ? request.CollapsedNodes : [],
                                                   hidden);

        var allLinks = snapshot.Nodes.Where(n => n.Links.Count > 0)
                                     .SelectMany(n => n.Links.Select(t => GetLink(n, t, owners, plan)))
                                     .ToList();

        var linkedRows = GetLinkedRows(anchored, plan, allLinks);

        var expander = new CompilationTreeExpander(folding, linkedRows.ToLookup(r => r.Node, r => r.Row), anchored, folded);

        var items = new List<CompilationTreeLayoutItem>();

        foreach (var node in boxes.Where(n => folding.IsVisible(n.Key)))
        {
            var nodeRows = plan.Rows.GetValueOrDefault(node.Key) ?? new List<CompilationTreeRow>();

            var box = CreateBox(tree, node, at, previous, previousNames, folding, expander, nodeRows);

            items.Add(new CompilationTreeLayoutItem(box,
                                                    owners[node.Key].Box,
                                                    false,
                                                    plan.Anchors.GetValueOrDefault(node.Key, -1),
                                                    node.IsOwned,
                                                    node.IsWrapped));
        }

        var names = snapshot.Nodes.Where(n => !n.IsStage).ToDictionary(n => n.Key, n => n.Name);

        MarkLinkedRows(plan, linkedRows, collapsedRows, expander);

        var links = allLinks.Where(l => !collapsedRows.Contains((l.Source, l.Row)))
                            .Concat(snapshot.Nodes.SelectMany(n => n.Fills.Select(t => GetFillLink(n, t))))
                            .ToList();

        var scene = CompilationTreeLayout.Build(items, snapshot.Unit, links, tree.GetDirection(root));

        return new CompilationTreeLoad(tree, at, names, scene, GetStatus(tree, at), GetChange(tree, at));
    }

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
        => new(IsEmbedded(node) ? owners[node.Key].Box : node.Key,
               plan.LinkAnchors.TryGetValue((node.Key, target), out var row) ? row : plan.EmbeddedRows.GetValueOrDefault(node.Key, -1),
               target);

    private static CompilationTreeLink GetFillLink(TraceCompileSnapshotNode node, long target)
        => new(node.Key, -1, target, true, node.FillLabels.GetValueOrDefault(target));

    private static CompilationTreeFoldItem GetFoldItem(TraceCompileSnapshotNode node,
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

    private static IReadOnlyList<CompilationTreeRoot> GetRoots(IReadOnlyList<CompilationTreeStage> stages)
    {
        var roots = new List<CompilationTreeRoot>();

        if (stages.Count > 0)
        {
            roots.Add(new CompilationTreeRoot(AllStagesName, TraceCompileTree.AllStages));

            roots.AddRange(stages.Select(s => new CompilationTreeRoot(s.Name, s.Stage)));
        }

        return roots;
    }

    private static bool IsLive(TraceCompileTree tree, int stage, TracePosition at)
        => tree.Stages[stage].Span.From.Position <= at && at < tree.Stages[stage].Span.To.Position;

    private CompilationTreeRow CreateRow(TraceCompileSnapshotNode node,
                                         int depth,
                                         string? index,
                                         string? name,
                                         TracePosition at,
                                         TracePosition? previous)
    {
        var block = History.Store.GetBlock(node.Address, at);

        return new CompilationTreeRow
        {
            Index = index ?? string.Empty,
            Name = name ?? node.Title,
            Detail = name is null ? node.Detail : node.Value ?? node.Title,
            Extra = node.Stack ?? string.Empty,
            Depth = depth,
            ToolTip = string.Join(Environment.NewLine, GetToolTipLines(node, null).Where(l => l.Length > 0)),
            IsNew = IsNew(node.FromPosition, at, previous),
            IsCurrent = node.IsCurrent,
            IsOutput = node.IsOutput,
            Open = block >= 0 ? () => ShowMemory(block, node.Address, at) : null,
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null
        };
    }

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
                                         CompilationTreeFolding folding,
                                         CompilationTreeExpander expander,
                                         IReadOnlyList<CompilationTreeRow> rows)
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

        var isCollapsed = folding.IsCollapsed(node.Key);

        var wasName = previousNames.TryGetValue(node.Key, out var name) && name != node.Name ? name : null;

        var isNew = IsNew(node.FromPosition, at, previous)
                    || wasName is not null
                    || rows.Any(r => r.IsNew)
                    || (isCollapsed && folding.HasNewInside(node.Key));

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
            Open = block >= 0 ? () => ShowMemory(block, node.Address, at) : null,
            Toggle = folding.HasChildren(node.Key) ? () => ToggleNode(node.Key) : null,
            ExpandAll = expander.HasToggles(node.Key) ? () => SetNodeExpanded(expander, node.Key, true) : null,
            CollapseAll = expander.HasToggles(node.Key) ? () => SetNodeExpanded(expander, node.Key, false) : null,
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null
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
                                                 int Root);

    private sealed record CompilationTreeLoad(TraceCompileTree? Tree,
                                              TracePosition? Position,
                                              IReadOnlyDictionary<long, string> Names,
                                              CompilationTreeScene Scene,
                                              string Status,
                                              CompilationTreeChange? Change);

    private sealed record CompilationTreeChange(string Text, Windows.UI.Color Colour);
}
