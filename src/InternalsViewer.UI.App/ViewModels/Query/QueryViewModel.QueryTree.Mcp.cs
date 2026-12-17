using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Mcp.Interfaces.Commands;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Services.Mcp;
using InternalsViewer.UI.App.ViewModels.Query.Trace.CompilationTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query;

public partial class QueryViewModel : IQueryTreeCommands
{
    private const int TreeLoadSeconds = 10;

    public async Task OpenTreeAsync(McpQueryTreeMode mode, bool isActivating)
    {
        var tree = ShowTree(mode, isActivating);

        await Task.WhenAny(tree.WaitForLoadAsync(), Task.Delay(TimeSpan.FromSeconds(TreeLoadSeconds)));
    }

    public Task<Guid> ShowTreeIndicatorAsync(McpQueryTreeMode mode, McpQueryTreeIndicatorRequest request)
    {
        var tree = ShowTree(mode, true);

        var indicator = new TraceIndicator<QueryTreeIndicatorTarget>(Guid.NewGuid(), [.. request.Steps.Select(GetTreeStep)]);

        tree.Indicator.Show(indicator);

        return Task.FromResult(indicator.Id);
    }

    public Task<McpIndicatorResult?> WaitForTreeIndicatorAsync(Guid id, TimeSpan timeout)
    {
        var closed = TraceTimelineTab.GetTrees()
                                     .Select(t => t.Indicator.GetClose(id))
                                     .FirstOrDefault(c => c is not null)
                     ?? throw new InvalidOperationException($"No indicator {id}.");

        return McpIndicatorHelper.WaitAsync(closed, timeout);
    }

    public Task<bool> ClearTreeIndicatorAsync()
    {
        var isCleared = false;

        foreach (var tree in TraceTimelineTab.GetTrees())
        {
            isCleared |= tree.Indicator.Close(TraceIndicatorClose.Cleared);
        }

        return Task.FromResult(isCleared);
    }

    public async Task ToggleTreeAsync(McpQueryTreeMode mode, McpQueryTreeToggle toggle, long node, int row)
    {
        var tree = ShowTree(mode, true);

        var found = GetSceneNode(tree, toggle == McpQueryTreeToggle.Container ? GetContainerRoot(tree, node) : node);

        var action = toggle switch
        {
            McpQueryTreeToggle.Box => found.Toggle,
            McpQueryTreeToggle.Row => GetSceneRow(found, row) is { IsInTab: false } shown ? shown.Toggle : null,
            McpQueryTreeToggle.List => GetSceneRow(found, row) is var listRow
                                       && QueryTreeRowLabel.GetListColumn(listRow) is >= 0 and var listColumn
                ? QueryTreeRowLabel.GetToggleList(listRow, listColumn)
                : null,
            McpQueryTreeToggle.Container => found.IsContainerInTab ? null : found.ToggleContainer,
            McpQueryTreeToggle.Summary => found.ToggleSummary,
            _ => null
        };

        if (action is null)
        {
            throw new InvalidOperationException($"{found.Name} has no {toggle} to expand or collapse.");
        }

        action();

        await WaitForTreeAsync(tree);
    }

    public async Task SetTreeExpandedAsync(McpQueryTreeMode mode, long? node, bool isExpanded)
    {
        var tree = ShowTree(mode, true);

        if (node is not { } id)
        {
            (isExpanded ? tree.ExpandAllCommand : tree.CollapseAllCommand).Execute(null);
        }
        else
        {
            var found = GetSceneNode(tree, id);

            var action = (isExpanded ? found.ExpandAll : found.CollapseAll)
                         ?? throw new InvalidOperationException($"{found.Name} has nothing under it to expand or collapse.");

            action();
        }

        await WaitForTreeAsync(tree);
    }

    public Task<List<McpQueryTreeFieldChoice>> GetTreeFieldsAsync(McpQueryTreeMode mode, long node, int row)
        => Task.FromResult<List<McpQueryTreeFieldChoice>>([.. GetFieldMenu(ShowTree(mode, true), node, row).GetChoices()
                                                                                                         .Select(GetFieldChoice)]);

    public async Task SetTreeFieldAsync(McpQueryTreeMode mode, long node, int row, List<string> path, bool isVisible)
    {
        var tree = ShowTree(mode, true);

        var choices = GetFieldMenu(tree, node, row).GetChoices();

        QueryTreeFieldChoice? choice = null;

        foreach (var name in path)
        {
            choice = choices.FirstOrDefault(c => c.Name == name)
                     ?? throw new InvalidOperationException($"No field {name} in the menu.");

            choices = choice.Choices;
        }

        var set = choice?.SetSessionVisible ?? throw new InvalidOperationException($"{string.Join(' ', path)} is not a field.");

        set(isVisible);

        await WaitForTreeAsync(tree);
    }

    public async Task ResetTreeFieldsAsync(McpQueryTreeMode mode, long node, int row)
    {
        var tree = ShowTree(mode, true);

        GetFieldMenu(tree, node, row).ResetSession();

        await WaitForTreeAsync(tree);
    }

    public async Task<bool> StepTreeAsync(McpQueryTreeStep step, bool isNext, long? node, int row)
    {
        if (ShowTree(McpQueryTreeMode.Execution, true) is not ExecutionTraceViewModel tree)
        {
            throw new InvalidOperationException("The Execution Trace did not open.");
        }

        var point = step switch
        {
            McpQueryTreeStep.Change => tree.Move(isNext),
            McpQueryTreeStep.Row => tree.MoveRow(isNext),
            McpQueryTreeStep.Breakpoint => tree.MoveBreakpoint(isNext),
            McpQueryTreeStep.Value => StepValue(tree, node, row, isNext),
            _ => null
        };

        if (point is not { } moved)
        {
            return false;
        }

        await tree.WaitForPlayheadAsync(moved.Position, TimeSpan.FromSeconds(TreeLoadSeconds));

        return true;
    }

    private List<McpQueryTree> GetTrees()
        => TraceTimeline is null ? [] : [.. TraceTimelineTab.GetTrees().Select(GetTree)];

    private static async Task WaitForTreeAsync(SnapshotTreeViewModel tree)
        => await Task.WhenAny(tree.WaitForLoadAsync(), Task.Delay(TimeSpan.FromSeconds(TreeLoadSeconds)));

    private static QueryTreeNode GetSceneNode(SnapshotTreeViewModel tree, long node)
        => tree.Scene.NodesById.GetValueOrDefault(node) ?? throw new InvalidOperationException($"No node {node:X} in {tree.Title}.");

    private static QueryTreeRow GetSceneRow(QueryTreeNode node, int row)
        => row >= 0 && row < node.Rows.Count ? node.Rows[row] : throw new InvalidOperationException($"{node.Name} has no row {row}.");

    private static long GetContainerRoot(SnapshotTreeViewModel tree, long node)
        => GetSceneNode(tree, node) is { ToggleContainer: null, Container: { } container } ? container : node;

    private static QueryTreeFieldMenu GetFieldMenu(SnapshotTreeViewModel tree, long node, int row)
    {
        var found = GetSceneNode(tree, node);

        return (row >= 0 ? GetSceneRow(found, row).FieldMenu : found.FieldMenu)
               ?? throw new InvalidOperationException($"{found.Name} has no field menu.");
    }

    private static TracePoint? StepValue(ExecutionTraceViewModel tree, long? node, int row, bool isNext)
    {
        var found = GetSceneNode(tree, node ?? throw new InvalidOperationException("Stepping a value needs its node."));

        var watch = GetSceneRow(found, row).Watch is { StepNext: not null } stepped
            ? stepped
            : throw new InvalidOperationException($"Row {row} of {found.Name} does not step.");

        return (isNext ? watch.StepNext : watch.StepPrevious)?.Invoke();
    }

    private static McpQueryTreeFieldChoice GetFieldChoice(QueryTreeFieldChoice choice)
        => new(choice.Name, choice.IsShown, choice.IsDefault) { Choices = [.. choice.Choices.Select(GetFieldChoice)] };

    private SnapshotTreeViewModel ShowTree(McpQueryTreeMode mode, bool isActivating)
    {
        if (TraceTimeline is null)
        {
            throw new InvalidOperationException("The Execution Trace and the Compilation Tree need a Full Trace run.");
        }

        if (TraceTimelineTab.GetTrees().TrueForAll(t => GetTreeMode(t) != mode))
        {
            Layout.ShowTraceTimeline();
        }

        return mode == McpQueryTreeMode.Execution
            ? TraceTimelineTab.ShowExecutionTrace(isActivating)
            : TraceTimelineTab.ShowCompilationTree(isActivating);
    }

    private static McpQueryTreeMode GetTreeMode(SnapshotTreeViewModel tree)
        => tree is ExecutionTraceViewModel ? McpQueryTreeMode.Execution : McpQueryTreeMode.Compilation;

    private static McpQueryTree GetTree(SnapshotTreeViewModel tree)
    {
        var scene = tree.Scene;

        return new McpQueryTree
        {
            Mode = GetTreeMode(tree),
            Title = tree.Title,
            Status = tree.Status,
            PathName = tree is ExecutionTraceViewModel execution ? execution.PathName : string.Empty,
            Root = tree is CompilationTreeViewModel compilation ? compilation.SelectedRoot?.Name : null,
            EmptyText = tree.EmptyText,
            IsLoading = tree.IsLoading,
            HasBreakpoints = tree is ExecutionTraceViewModel { HasBreakpoints: true },
            Position = tree.Position,
            Tree = tree.Tree,
            Nodes = [.. scene.Nodes.DistinctBy(n => n.Id).Select(n => GetTreeNode(n, scene))],
            Branches = [.. scene.Branches.Select(GetTreeEdge)],
            Links = [.. scene.Links.Select(GetTreeEdge)],
            Indicator = McpIndicatorHelper.GetIndicator(tree.Indicator.Indicator, tree.Indicator.Step)
        };
    }

    private static McpQueryTreeNode GetTreeNode(QueryTreeNode node, QueryTreeScene scene)
        => new(node.Id, node.Name, node.Detail)
        {
            Operator = node.Operator,
            IsStage = node.IsStage,
            Container = node.Container,
            IsCollapsed = node.IsCollapsed,
            IsContainerCollapsed = node.IsContainerCollapsed,
            IsSummary = node.IsSummary,
            IsAbsent = node.IsIdle || node.IsEmpty,
            IsBreakpoint = node.Watch?.IsBreakpoint == true || node.ContainerWatch?.IsBreakpoint == true,
            IsNew = node.IsNew,
            IsData = node.IsData,
            IsValueHidden = !scene.IsValueVisible,
            CanCollapse = node.Toggle is not null,
            CanExpandAll = node.ExpandAll is not null,
            CanCollapseContainer = node is { ToggleContainer: not null, IsContainerInTab: false },
            HasDetail = node.ToggleSummary is not null,
            HasFields = node.FieldMenu is not null,
            Badges = [.. node.Badges.Select(b => b.Name)],
            Rows = [.. node.Rows.Select(GetTreeRow)]
        };

    private static McpQueryTreeRow GetTreeRow(QueryTreeRow row)
        => new(row.Name, row.Detail)
        {
            Index = row.Index,
            Label = row.Label,
            OuterLabels = [.. row.OuterLabels.Select(l => l.Text)],
            Depth = row.Depth,
            Cells = [.. row.Cells.Select(c => c.Text)],
            Headings = [.. row.Headings],
            Offset = row.Offset,
            CurrentCall = row.CurrentCall?.Name,
            CurrentCallReturn = row.CurrentCall?.Return,
            IsData = row.IsData,
            IsValue = row.IsValue,
            IsNameOnly = row.IsNameOnly,
            IsCurrent = row.IsCurrent,
            IsNew = row.IsNew,
            IsOutput = row.IsOutput,
            IsCollapsed = row.IsCollapsed,
            IsListCollapsed = QueryTreeRowLabel.GetListColumn(row) is >= 0 and var listColumn
                              && QueryTreeRowLabel.IsListCollapsed(row, listColumn),
            IsBreakpoint = row.Watch?.IsBreakpoint == true,
            CanCollapse = row is { IsInTab: false, Toggle: not null },
            CanCollapseList = QueryTreeRowLabel.GetListColumn(row) >= 0,
            CanStep = row.Watch?.StepNext is not null,
            HasFields = row.FieldMenu is not null
        };

    private static McpQueryTreeEdge GetTreeEdge(QueryTreeEdge edge)
        => new(edge.Source, edge.Row, edge.Target, edge.Label) { TargetRow = edge.TargetRow, IsFill = edge.IsDotted };

    private static TraceIndicatorStep<QueryTreeIndicatorTarget> GetTreeStep(McpQueryTreeIndicatorStep step)
        => new([.. step.Targets.Select(t => new QueryTreeIndicatorTarget(t.Node, t.Row, t.Label))],
               step.Comment,
               step.HasNext,
               step.Playhead);
}
