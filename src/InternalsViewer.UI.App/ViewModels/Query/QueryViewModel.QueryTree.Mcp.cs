using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
                                     .Select(t => t.Tree.Indicator.GetClose(id))
                                     .FirstOrDefault(c => c is not null)
                     ?? throw new InvalidOperationException($"No indicator {id}.");

        return McpIndicatorHelper.WaitAsync(closed, timeout);
    }

    public Task<bool> ClearTreeIndicatorAsync()
    {
        var isCleared = false;

        foreach (var (tree, _) in TraceTimelineTab.GetTrees())
        {
            isCleared |= tree.Indicator.Close(TraceIndicatorClose.Cleared);
        }

        return Task.FromResult(isCleared);
    }

    private List<McpQueryTree> GetTrees()
        => TraceTimeline is null ? [] : [.. TraceTimelineTab.GetTrees().Select(t => GetTree(t.Tree, t.IsVisible))];

    private SnapshotTreeViewModel ShowTree(McpQueryTreeMode mode, bool isActivating)
    {
        if (TraceTimeline is null)
        {
            throw new InvalidOperationException("The Execution Trace and the Compilation Tree need a Full Trace run.");
        }

        if (TraceTimelineTab.GetTrees().TrueForAll(t => GetTreeMode(t.Tree) != mode))
        {
            Layout.ShowTraceTimeline();
        }

        return mode == McpQueryTreeMode.Execution
            ? TraceTimelineTab.ShowExecutionTrace(isActivating)
            : TraceTimelineTab.ShowCompilationTree(isActivating);
    }

    private static McpQueryTreeMode GetTreeMode(SnapshotTreeViewModel tree)
        => tree is ExecutionTraceViewModel ? McpQueryTreeMode.Execution : McpQueryTreeMode.Compilation;

    private static McpQueryTree GetTree(SnapshotTreeViewModel tree, bool isVisible)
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
            IsVisible = isVisible,
            IsLoading = tree.IsLoading,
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
            Container = node.Container,
            Panel = node.Panel,
            IsStage = node.IsStage,
            IsCollapsed = node.IsCollapsed || node.IsContainerCollapsed,
            IsNew = node.IsNew,
            IsData = node.IsData,
            IsValueHidden = scene.ValuesHidden.Contains(node.Id),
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
            IsData = row.IsData,
            IsValue = row.IsValue,
            IsNameOnly = row.IsNameOnly,
            IsCurrent = row.IsCurrent,
            IsNew = row.IsNew,
            IsOutput = row.IsOutput,
            IsCollapsed = row.IsCollapsed || row.IsListCollapsed
        };

    private static McpQueryTreeEdge GetTreeEdge(QueryTreeEdge edge) => new(edge.Source, edge.Row, edge.Target, edge.Label);

    private static TraceIndicatorStep<QueryTreeIndicatorTarget> GetTreeStep(McpQueryTreeIndicatorStep step)
        => new([.. step.Targets.Select(t => new QueryTreeIndicatorTarget(t.Node, t.Row, t.Label))],
               step.Comment,
               step.HasNext,
               step.Playhead);
}
