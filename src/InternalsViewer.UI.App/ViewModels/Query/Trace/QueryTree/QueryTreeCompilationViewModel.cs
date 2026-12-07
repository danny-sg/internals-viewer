using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using InternalsViewer.UI.App.Services;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

public sealed partial class QueryTreeCompilationViewModel(MemoryHistoryViewModel history,
                                                          ITraceNavigator navigator,
                                                          Action<int, ulong, TracePosition> showMemory,
                                                          SettingsService? settings = null,
                                                          UserLayoutStore? userLayouts = null)
    : QueryTreeViewModel(history, navigator, showMemory, settings, userLayouts)
{
    private const string NoCompilation = "No Compilation in This Trace";

    private const string AllStagesName = "Compilation (All)";

    [ObservableProperty]
    private string _changeText = string.Empty;

    [ObservableProperty]
    private Windows.UI.Color _changeColour;

    [ObservableProperty]
    private List<QueryTreeRoot> _roots = [];

    [ObservableProperty]
    private QueryTreeRoot? _selectedRoot;

    public event EventHandler? ChangesChanged;

    public override QueryTreeMode Mode => QueryTreeMode.Compilation;

    public IReadOnlyList<TraceCompileChange> Changes => Tree?.Changes ?? [];

    private protected override string NoTreeText => NoCompilation;

    private List<QueryTreeStage> Stages { get; set; } = [];

    public void SelectRoot(QueryTreeRoot root)
    {
        SelectedRoot = root;

        if (Stages.FirstOrDefault(s => s.Stage == root.Stage) is { } stage)
        {
            Navigator.MovePlayhead(stage.Point);
        }
    }

    private protected override QueryTreeRequest CreateRequest()
        => base.CreateRequest() with { Root = SelectedRoot?.Stage ?? TraceCompileTree.AllStages };

    private protected override int GetRoot(int run, int selected) => selected;

    private protected override TracePosition GetPosition(TraceCompileTree tree, int run, TracePosition position)
        => run >= 0 && GetCompilationEnd(tree, run) is var end && position > end ? end : position;

    private protected override QueryTreeLoad CreateLoad(QueryTreeRequest request,
                                                        TraceCompileTree tree,
                                                        int root,
                                                        QueryTreeViewState state,
                                                        QueryTreeParts parts)
    {
        var load = base.CreateLoad(request, tree, root, state, parts);

        return load with { Scene = WithoutValues(load.Scene), Change = GetChange(tree, parts.At) };
    }

    private protected override void OnLoaded(QueryTreeLoad load, bool isNewTree)
    {
        ChangeText = load.Change?.Text ?? string.Empty;

        ChangeColour = load.Change?.Colour ?? default;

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

    partial void OnSelectedRootChanged(QueryTreeRoot? value) => Refresh();

    private static List<QueryTreeStage> GetStages(TraceCompileTree? tree)
        => tree is null
            ? []
            : tree.Stages
                  .Select((s, i) => (Stage: s, Index: i))
                  .Where(s => s.Stage.Role != TraceStageRole.Compilation)
                  .Select(s => new QueryTreeStage(s.Stage.Name, tree.GetResultPoint(s.Index), s.Index))
                  .ToList();

    private static QueryTreeRoot? GetDefaultRoot(TraceCompileTree? tree, List<QueryTreeRoot> roots)
        => roots.FirstOrDefault(r => tree is not null && r.Stage >= 0 && tree.Stages[r.Stage].Role == TraceStageRole.Run)
           ?? roots.FirstOrDefault();

    private static List<QueryTreeRoot> GetRoots(TraceCompileTree? tree, List<QueryTreeStage> stages)
    {
        if (tree is null || stages.Count == 0)
        {
            return [];
        }

        var run = GetRunStage(tree);

        var runStart = run >= 0 ? tree.Stages[run].Span.From.Position : (TracePosition?)null;

        return
        [
            new QueryTreeRoot(AllStagesName, TraceCompileTree.AllStages),
            .. stages.Where(s => runStart is not { } start || tree.Stages[s.Stage].Span.From.Position < start)
                     .Select(s => new QueryTreeRoot(s.Name, s.Stage))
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
            OutputBandHeight = scene.OutputBandHeight
        };

    private QueryTreeChange? GetChange(TraceCompileTree tree, TracePosition at)
        => tree.GetLatestChange(at) is { } change
            ? new QueryTreeChange(History.GetWriterLabel(change.ReplayNodeIndex), History.GetCategoryColour(change.ReplayNodeIndex))
            : null;
}
