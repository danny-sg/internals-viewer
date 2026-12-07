using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.CompilationTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.CompilationTree;

public sealed partial class CompilationTreeViewModel(MemoryHistoryViewModel history,
                                                     ITraceNavigator navigator,
                                                     Action<int, ulong, TracePosition> showMemory,
                                                     SettingsService? settings = null,
                                                     UserLayoutStore? userLayouts = null)
    : SnapshotTreeViewModel(history, navigator, showMemory, settings, userLayouts)
{
    private const string TreeTitle = "Compilation Tree";

    private const string NoCompilation = "No Compilation in This Trace";

    private const string AllStagesName = "Compilation (All)";

    [ObservableProperty]
    private string _changeText = string.Empty;

    [ObservableProperty]
    private Windows.UI.Color _changeColour;

    [ObservableProperty]
    private List<CompilationTreeRoot> _roots = [];

    [ObservableProperty]
    private CompilationTreeRoot? _selectedRoot;

    public event EventHandler? ChangesChanged;

    public override string Title => TreeTitle;

    public IReadOnlyList<TraceCompileChange> Changes => Tree?.Changes ?? [];

    private protected override string NoTreeText => NoCompilation;

    private List<CompilationTreeStage> Stages { get; set; } = [];

    public void SelectRoot(CompilationTreeRoot root)
    {
        SelectedRoot = root;

        if (Stages.FirstOrDefault(s => s.Stage == root.Stage) is { } stage)
        {
            Navigator.MovePlayhead(stage.Point);
        }
    }

    private protected override SnapshotTreeRequest CreateRequest()
        => base.CreateRequest() with { Root = SelectedRoot?.Stage ?? TraceCompileTree.AllStages };

    private protected override int GetRoot(int run, int selected) => selected;

    private protected override TracePosition GetPosition(TraceCompileTree tree, int run, TracePosition position)
        => run >= 0 && GetCompilationEnd(tree, run) is var end && position > end ? end : position;

    private protected override SnapshotTreeLoad CreateLoad(SnapshotTreeRequest request,
                                                           TraceCompileTree tree,
                                                           int root,
                                                           SnapshotTreeViewState state,
                                                           SnapshotTreeParts parts)
    {
        var load = base.CreateLoad(request, tree, root, state, parts);

        return new CompilationTreeLoad(load with { Scene = WithoutValues(load.Scene) }) { Change = GetChange(tree, parts.At) };
    }

    private protected override void OnLoaded(SnapshotTreeLoad load, bool isNewTree)
    {
        var change = (load as CompilationTreeLoad)?.Change;

        ChangeText = change?.Text ?? string.Empty;

        ChangeColour = change?.Colour ?? default;

        if (!isNewTree)
        {
            return;
        }

        Stages = GetStages(load.Tree);

        Roots = GetRoots(load.Tree, Stages);

        SelectedRoot = GetDefaultRoot(load.Tree, Roots);

        if (load.Tree is not null)
        {
            ChangesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    partial void OnSelectedRootChanged(CompilationTreeRoot? value) => Refresh();

    private static List<CompilationTreeStage> GetStages(TraceCompileTree? tree)
        => tree is null
            ? []
            :
            [
                .. tree.Stages
                    .Select((s, i) => (Stage: s, Index: i))
                    .Where(s => s.Stage.Role != TraceStageRole.Compilation)
                    .Select(s => new CompilationTreeStage(s.Stage.Name, tree.GetResultPoint(s.Index), s.Index))
            ];

    private static CompilationTreeRoot? GetDefaultRoot(TraceCompileTree? tree, List<CompilationTreeRoot> roots)
        => roots.FirstOrDefault(r => tree is not null && r.Stage >= 0 && tree.Stages[r.Stage].Role == TraceStageRole.Run)
           ?? roots.FirstOrDefault();

    private static List<CompilationTreeRoot> GetRoots(TraceCompileTree? tree, List<CompilationTreeStage> stages)
    {
        if (tree is null || stages.Count == 0)
        {
            return [];
        }

        var run = GetRunStage(tree);

        var runStart = run >= 0 ? tree.Stages[run].Span.From.Position : (TracePosition?)null;

        return
        [
            new CompilationTreeRoot(AllStagesName, TraceCompileTree.AllStages),
            .. stages.Where(s => runStart is not { } start || tree.Stages[s.Stage].Span.From.Position < start)
                     .Select(s => new CompilationTreeRoot(s.Name, s.Stage))
        ];
    }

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
            Links = scene.Links,
            PinnedBandHeight = scene.PinnedBandHeight
        };

    private CompilationTreeChange? GetChange(TraceCompileTree tree, TracePosition at)
        => tree.GetLatestChange(at) is { } change
            ? new CompilationTreeChange(History.GetWriterLabel(change.ReplayNodeIndex), History.GetCategoryColour(change.ReplayNodeIndex))
            : null;

    private sealed record CompilationTreeLoad : SnapshotTreeLoad
    {
        public CompilationTreeLoad(SnapshotTreeLoad load)
            : base(load)
        {
        }

        public CompilationTreeChange? Change { get; init; }
    }

    private sealed record CompilationTreeChange(string Text, Windows.UI.Color Colour);
}
