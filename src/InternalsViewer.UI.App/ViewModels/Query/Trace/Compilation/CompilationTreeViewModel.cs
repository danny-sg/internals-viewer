using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline;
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

    private const string StageSeparator = " › ";

    private const string GroupPrefix = "Group ";

    private const string GroupsPrefix = "Groups ";

    private const string InputPrefix = "Input ";

    private const string MemoName = "Memo";

    private const string WasPrefix = "Was ";

    private const string ConstructedAtPrefix = "Constructed at ";

    private const string ListSeparator = ", ";

    private const string DetailSeparator = " · ";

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

    public CompilationTreeViewModel(MemoryHistoryViewModel history, ITraceNavigator navigator)
    {
        History = history;

        Navigator = navigator;

        Loader = new PlayheadLoader<CompilationTreeLoad>(TimeSpan.FromMilliseconds(LoadInterval), Apply, b => IsLoading = b);
    }

    public event EventHandler<(TracePosition From, TracePosition To)>? ScopeRequested;

    public event EventHandler? ChangesChanged;

    public string Title => TreeTitle;

    public IReadOnlyList<TraceCompileChange> Changes => ShownTree?.Changes ?? [];

    private MemoryHistoryViewModel History { get; }

    private ITraceNavigator Navigator { get; }

    private PlayheadLoader<CompilationTreeLoad> Loader { get; }

    private TracePosition? Playhead { get; set; }

    private TraceCompileTree? ShownTree { get; set; }

    private TracePosition? ShownPosition { get; set; }

    private IReadOnlyDictionary<long, string> ShownNames { get; set; } = new Dictionary<long, string>();

    private HashSet<long> CollapsedNodes { get; } = [];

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
        var request = new CompilationTreeRequest(Playhead, ShownTree, ShownPosition, ShownNames, [.. CollapsedNodes]);

        Loader.Request(() => Load(request));
    }

    public void RequestScope()
    {
        if (ShownTree is { } tree)
        {
            ScopeRequested?.Invoke(this, (tree.FromPosition, tree.ToPosition));
        }
    }

    public void JumpTo(CompilationTreeStage stage) => Navigator.MovePlayhead(stage.End);

    public void Close()
    {
        Navigator.HighlightMemory(null);

        Loader.Cancel();

        Scene = CompilationTreeScene.Empty;
    }

    private void ToggleNode(long node)
    {
        if (!CollapsedNodes.Remove(node))
        {
            CollapsedNodes.Add(node);
        }

        Refresh();
    }

    private void Apply(CompilationTreeLoad load)
    {
        if (ShownTree is not null && !ReferenceEquals(ShownTree, load.Tree))
        {
            CollapsedNodes.Clear();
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
        }

        if (isNewTree && load.Tree is not null)
        {
            RequestScope();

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

        var at = tree.Clamp(request.Playhead ?? tree.ToPosition);

        var isSameTree = ReferenceEquals(tree, request.Tree);

        var previous = isSameTree ? request.Position : null;

        var previousNames = isSameTree ? request.Names : new Dictionary<long, string>();

        var snapshot = tree.GetSnapshot(at);

        var folding = CompilationTreeFolding.Build(snapshot.Nodes.Select(n => GetFoldItem(n, at, previous)).ToList(),
                                                   isSameTree ? request.CollapsedNodes : []);

        var items = new List<CompilationTreeLayoutItem>();

        foreach (var node in snapshot.Nodes.Where(n => folding.IsVisible(n.Key)))
        {
            var box = CreateBox(tree, node, at, previous, previousNames, folding);

            items.Add(new CompilationTreeLayoutItem(box, node.Parent, false));
        }

        var names = snapshot.Nodes.Where(n => !n.IsStage).ToDictionary(n => n.Key, n => n.Name);

        var scene = CompilationTreeLayout.Build(items, snapshot.Unit);

        return new CompilationTreeLoad(tree, at, names, scene, GetStatus(tree, at), GetChange(tree, at));
    }

    private static TraceCompileTree GetTree(IReadOnlyList<TraceCompileTree> trees, TracePosition? playhead)
    {
        if (playhead is not { } position)
        {
            return trees[0];
        }

        return trees.LastOrDefault(t => t.FromPosition <= position) ?? trees[0];
    }

    private static CompilationTreeFoldItem GetFoldItem(TraceCompileSnapshotNode node, TracePosition at, TracePosition? previous)
        => new(node.Key, node.Parent, !node.IsStage && IsNew(node.FromPosition, at, previous));

    private static IReadOnlyList<CompilationTreeStage> GetStages(TraceCompileTree? tree)
        => tree is null
            ? new List<CompilationTreeStage>()
            : tree.Stages.Where(s => s.Name != TraceStage.CompilationName).Select(s => new CompilationTreeStage(s.Name, s.Span.To)).ToList();

    private static bool IsLive(TraceCompileTree tree, int stage, TracePosition at)
        => tree.Stages[stage].Span.From.Position <= at && at < tree.Stages[stage].Span.To.Position;

    private CompilationTreeBox CreateBox(TraceCompileTree tree,
                                         TraceCompileSnapshotNode node,
                                         TracePosition at,
                                         TracePosition? previous,
                                         IReadOnlyDictionary<long, string> previousNames,
                                         CompilationTreeFolding folding)
    {
        if (node.IsStage)
        {
            var stage = tree.Stages[node.Stage];

            return new CompilationTreeBox
            {
                Node = node.Key,
                Name = node.Name,
                Detail = string.Empty,
                ToolTip = string.Join(Environment.NewLine, node.Name, stage.Node.Symbol),
                IsStage = true,
                IsActive = IsLive(tree, node.Stage, at),
                Open = () => Navigator.ZoomToCall(stage.Node, stage.Span.CallIndex)
            };
        }

        var block = History.Store.GetBlock(node.Address, at);

        var isCollapsed = folding.IsCollapsed(node.Key);

        var wasName = previousNames.TryGetValue(node.Key, out var name) && name != node.Name ? name : null;

        var title = GetTitle(node);

        string[] lines =
        [
            title,
            node.Type is TraceCompileNodeType.Expression or TraceCompileNodeType.GroupExpression ? GetClassText(node) : string.Empty,
            node.Value is { } value ? ValuePrefix + value : string.Empty,
            node.ValueType is { } valueType ? TypePrefix + valueType : string.Empty,
            wasName is null ? string.Empty : WasPrefix + wasName,
            GetAddressText(node.Address),
            node.FromPosition.IsKnown ? ConstructedAtPrefix + node.FromPosition : string.Empty
        ];

        return new CompilationTreeBox
        {
            Node = node.Key,
            Name = title,
            Detail = GetDetail(node),
            Badges = node.Type is TraceCompileNodeType.Group or TraceCompileNodeType.Memo ? [] : GetBadges(node.Name),
            ToolTip = string.Join(Environment.NewLine, lines.Where(l => l.Length > 0)),
            IsNew = IsNew(node.FromPosition, at, previous) || wasName is not null || (isCollapsed && folding.HasNewInside(node.Key)),
            IsCollapsed = isCollapsed,
            Open = block >= 0 ? () => Navigator.OpenMemory(block, node.Address, at) : null,
            Toggle = folding.HasChildren(node.Key) ? () => ToggleNode(node.Key) : null,
            Hover = block >= 0 ? h => Navigator.HighlightMemory(h ? block : null) : null
        };
    }

    private static string GetTitle(TraceCompileSnapshotNode node)
        => node.Type switch
        {
            TraceCompileNodeType.Memo => MemoName,
            TraceCompileNodeType.Group => GroupPrefix + node.GroupId,
            _ => node.Name
        };

    private static string GetClassText(TraceCompileSnapshotNode node)
        => node.Type == TraceCompileNodeType.Expression ? "COptExpr" : "CGroupExpr";

    private static string GetDetail(TraceCompileSnapshotNode node)
    {
        string?[] parts = node.Type switch
        {
            TraceCompileNodeType.Expression => [node.Value, node.Value is null ? node.ValueType : null],
            TraceCompileNodeType.GroupExpression when node.ChildGroups.Count > 0
                => [GroupsPrefix + string.Join(ListSeparator, node.ChildGroups), node.Value],
            TraceCompileNodeType.GroupExpression => [node.Value, node.Value is null ? node.ValueType : null],
            TraceCompileNodeType.PlanObject when node.Index >= 0 => [InputPrefix + node.Index],
            TraceCompileNodeType.LinkedObject => [node.Value ?? node.Field],
            TraceCompileNodeType.BoundValue => [node.Value ?? node.Field],
            TraceCompileNodeType.PlanTemplate or TraceCompileNodeType.CompiledExpression when node.Offset >= 0
                => [(node.Field ?? $"+0x{node.Offset:X}") + (node.Index >= 0 ? $"[{node.Index}]" : string.Empty)],
            _ => []
        };

        return string.Join(DetailSeparator, parts.Where(p => p is { Length: > 0 }));
    }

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
                                                 HashSet<long> CollapsedNodes);

    private sealed record CompilationTreeLoad(TraceCompileTree? Tree,
                                              TracePosition? Position,
                                              IReadOnlyDictionary<long, string> Names,
                                              CompilationTreeScene Scene,
                                              string Status,
                                              CompilationTreeChange? Change);

    private sealed record CompilationTreeChange(string Text, Windows.UI.Color Colour);
}
