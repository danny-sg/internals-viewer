using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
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

    private const string NoExecution = "No Query Run in This Trace";

    private const string QueryPathName = "Query";

    private const string FieldSeparator = ", ";

    private const string OutputSettingKey = "QueryTreeOutput";

    private const int MaximumFixedLayouts = 8;

    [ObservableProperty]
    private string _pathName = QueryPathName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPath))]
    private long? _pathStart;

    [ObservableProperty]
    private bool _isFocused;

    [ObservableProperty]
    private bool _isOutputVisible = true;

    public ExecutionTraceViewModel(MemoryHistoryViewModel history,
                                   ITraceNavigator navigator,
                                   Action<int, ulong, TracePosition> showMemory,
                                   SettingsService? settings = null,
                                   UserLayoutStore? userLayouts = null)
        : base(history, navigator, showMemory, settings, userLayouts)
    {
        _ = LoadOutputSettingAsync();
    }

    public override string Title => TraceTitle;

    public bool HasPath => PathStart is not null;

    private protected override string NoTreeText => NoExecution;

    private bool IsOpening { get; set; } = true;

    private bool IsPlaying { get; set; }

    private Action? PreviousInstructionStep { get; set; }

    private Action? NextInstructionStep { get; set; }

    private IReadOnlyDictionary<long, string> PathFields { get; set; } = new Dictionary<long, string>();

    private List<ExecutionTraceFixedLayout> FixedLayouts { get; } = [];

    private ExecutionTraceFixedWidths? FixedWidths { get; set; }

    public void SetPlaying(bool isPlaying)
    {
        if (IsPlaying == isPlaying)
        {
            return;
        }

        IsPlaying = isPlaying;

        if (!isPlaying)
        {
            Refresh();
        }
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

    private protected override SnapshotTreeRequest CreateRequest()
        => new ExecutionTraceRequest(base.CreateRequest())
        {
            Focus = IsFocused ? PathStart : null,
            IsOutputVisible = IsOutputVisible,
            IsPlaying = IsPlaying,
            FixedLayouts = [.. FixedLayouts],
            FixedWidths = FixedWidths
        };

    private protected override bool HasTree(int run) => run >= 0;

    private protected override int GetRoot(int run, int selected) => run;

    private protected override TracePosition GetPosition(TraceCompileTree tree, int run, TracePosition position)
        => position < tree.Stages[run].Span.From.Position
            ? tree.RunPoint?.Position ?? tree.Stages[run].Span.From.Position
            : position;

    private protected override TracePosition? GetFlowsAfter(SnapshotTreeRequest request,
                                                            TraceCompileTree tree,
                                                            int root,
                                                            TracePosition position,
                                                            TracePosition? previous)
        => GetFlowsAfter(((ExecutionTraceRequest)request).IsPlaying, previous, tree.Clamp(position, root), request.FlowsAfter);

    private protected override List<TraceCompileSnapshotNode> Filter(List<TraceCompileSnapshotNode> snapshots, SnapshotTreeRequest request)
    {
        var execution = (ExecutionTraceRequest)request;

        var focused = execution.Focus is { } path ? ExecutionTraceFocus.Apply(snapshots, path) : snapshots;

        return ExecutionTraceOutput.Apply(focused, execution.IsOutputVisible);
    }

    private protected override QueryTreeLineage GetLineage(List<TraceCompileSnapshotNode> snapshots)
        => new(snapshots.Where(n => n.Sources.Count > 0).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Sources),
               snapshots.Where(n => n.Via.Count > 0).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Via))
        {
            Updated = [.. snapshots.Where(n => n.IsUpdated).Select(n => n.Key).Distinct()],
            Fed = [.. snapshots.Where(n => n.IsFed).Select(n => n.Key)],
            IdleLinks = [.. snapshots.SelectMany(n => n.IdleFills.Select(t => (n.Key, t)))],
            IdleNodes = [.. snapshots.Where(n => n.IdleRoot is not null).Select(n => n.Key)]
        };

    private protected override (bool IsPinned, bool IsSteppable, Action? StepBack, Action? Step) GetNodeRun(
        TraceCompileTree tree,
        TraceCompileSnapshotNode snapshot,
        QueryTreeFieldMenu? fieldMenu)
        => (snapshot.IsDetached,
            snapshot.IsSteppable,
            GetStep(tree, snapshot, snapshot.PreviousStep, fieldMenu),
            GetStep(tree, snapshot, snapshot.NextStep, fieldMenu));

    private protected override SnapshotTreeLoad CreateLoad(SnapshotTreeRequest request,
                                                           TraceCompileTree tree,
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
            NextInstruction = nextInstruction
        };
    }

    private protected override void OnLoading(SnapshotTreeLoad load, bool isNewTree)
    {
        var execution = load as ExecutionTraceLoad ?? new ExecutionTraceLoad(load);

        KeepFixedLayout(execution.FixedLayout, isNewTree);

        FixedWidths = execution.FixedWidths ?? (isNewTree ? null : FixedWidths);

        PathFields = execution.Fields;

        PreviousInstructionStep = execution.PreviousInstruction;

        NextInstructionStep = execution.NextInstruction;
    }

    private protected override void OnLoaded(SnapshotTreeLoad load, bool isNewTree)
    {
        if (!IsOpening || load.Tree is null)
        {
            return;
        }

        IsOpening = false;

        if (load.Tree.RunPoint is { } first && Playhead != first.Position)
        {
            Navigator.MovePlayhead(first);
        }
    }

    partial void OnIsFocusedChanged(bool value) => Refresh();

    partial void OnIsOutputVisibleChanged(bool value)
    {
        SaveViewSetting(OutputSettingKey, value);

        Refresh();
    }

    [RelayCommand]
    private void PreviousRow() => MoveRow(false);

    [RelayCommand]
    private void NextRow() => MoveRow(true);

    [RelayCommand]
    private void PreviousInstruction() => PreviousInstructionStep?.Invoke();

    [RelayCommand]
    private void NextInstruction() => NextInstructionStep?.Invoke();

    private async Task LoadOutputSettingAsync()
    {
        if (Settings is null)
        {
            return;
        }

        IsOutputVisible = await Settings.ReadSettingAsync<bool?>(OutputSettingKey) ?? true;
    }

    private void MoveRow(bool isNext)
    {
        if (Tree is not { } tree || Playhead is not { } playhead || GetRunStage(tree) is not (>= 0 and var run))
        {
            return;
        }

        var current = playhead < tree.Stages[run].Span.From.Position && tree.RunPoint is { } first ? first.Position : playhead;

        if (GetRow(tree.RowPoints, current, isNext) is { } row)
        {
            Navigator.MovePlayhead(row);
        }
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
                                               TraceCompileTree tree,
                                               int root,
                                               SnapshotTreeViewState state,
                                               SnapshotTreeParts parts)
    {
        var shape = new QueryTreeShape(parts.Items, parts.Links);

        var key = new ExecutionTraceLayoutKey(tree, root, request.FieldsVersion, request.Activity is not null, request.IsOffsetVisible);

        var widths = new ExecutionTraceFixedWidths(key, state.ToggledLists, QueryTreeWidthMap.Empty);

        var fixedWidths = request.FixedWidths is { } kept && kept.IsFor(widths) ? kept : widths;

        fixedWidths.Map.Apply(parts.Items);

        var fixedLayout = request.FixedLayouts.FirstOrDefault(f => f.Key == key
                                                                   && IsSameWidths(f.DraggedWidths, state.DraggedWidths)
                                                                   && f.Shape.Matches(shape));

        var scene = fixedLayout is null
            ? BuildScene(tree, root, parts)
            : QueryTreeLayout.Place(fixedLayout.Scene, parts.Items.Select(i => i.Node), parts.Lineage);

        return new ExecutionTraceLoad(CreateLoad(request, tree, parts, scene))
        {
            FixedLayout = fixedLayout ?? new ExecutionTraceFixedLayout(key, state.DraggedWidths, shape, scene),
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

    private (Action? Previous, Action? Next) GetInstructionSteps(TraceCompileTree tree,
                                                                 int root,
                                                                 List<TraceCompileSnapshotNode> snapshots)
    {
        var (previous, next) = GetNearestSteps(snapshots, p => IsInRun(tree, p));

        return (previous is null ? null : GetStep(tree, previous, previous.PreviousStep, GetFieldMenu(tree, root, previous)),
                next is null ? null : GetStep(tree, next, next.NextStep, GetFieldMenu(tree, root, next)));
    }

    private static Dictionary<long, string> GetPathFields(List<TraceCompileSnapshotNode> snapshots)
    {
        var detached = snapshots.Where(n => n.IsDetached).Select(n => n.Key).ToHashSet();

        return snapshots.Where(n => detached.Contains(n.Parent)).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Title);
    }

    private Action? GetStep(TraceCompileTree tree, TraceCompileSnapshotNode snapshot, TracePoint? point, QueryTreeFieldMenu? fieldMenu)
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

    private static bool IsInRun(TraceCompileTree tree, TracePosition position)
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
    }

    private readonly record struct ExecutionTraceLayoutKey(TraceCompileTree Tree,
                                                           int Root,
                                                           int FieldsVersion,
                                                           bool IsActivityVisible,
                                                           bool IsOffsetVisible);

    private sealed record ExecutionTraceFixedLayout(ExecutionTraceLayoutKey Key,
                                                    IReadOnlyDictionary<long, double> DraggedWidths,
                                                    QueryTreeShape Shape,
                                                    QueryTreeScene Scene);

    private sealed record ExecutionTraceFixedWidths(ExecutionTraceLayoutKey Key,
                                                    HashSet<(long Owner, string Field)> ToggledLists,
                                                    QueryTreeWidthMap Map)
    {
        public bool IsFor(ExecutionTraceFixedWidths other) => Key == other.Key && ToggledLists.SetEquals(other.ToggledLists);
    }
}
