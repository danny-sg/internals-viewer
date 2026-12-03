using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Summary;
using InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Summary;

public sealed class TraceSummaryCompilationViewModel : TraceSummaryPaneViewModel
{
    private const string CompilationTitle = "Compilation";

    private const string NotAvailable = "No Compilation";

    private const string TokenizationName = "Tokenization";

    private const string InputName = "Input SQL";

    private const string TokensName = "Tokens";

    private const string KeyPrefix = "compilation";

    public TraceSummaryCompilationViewModel(MemoryHistoryViewModel history, Func<ITraceNavigator> getNavigator)
        : base(CompilationTitle, history, getNavigator)
    {
        Loader = new PlayheadLoader<List<TraceSummaryNode>>(TimeSpan.Zero, Apply, b => IsLoading = b);
    }

    private PlayheadLoader<List<TraceSummaryNode>> Loader { get; }

    protected override void Build()
    {
        if (!History.IsAvailable)
        {
            EmptyText = NotAvailable;

            return;
        }

        EmptyText = string.Empty;

        var history = History;

        Loader.Request(() => Read(history));
    }

    protected override void Clear() => Loader.Cancel();

    private void Apply(List<TraceSummaryNode> roots)
    {
        Roots = roots;

        EmptyText = roots.Count == 0 ? NotAvailable : string.Empty;
    }

    private static List<TraceSummaryNode> Read(MemoryHistoryViewModel history)
    {
        var roots = new List<TraceSummaryNode>();

        if (CreateTokenization(history.GetCompilation()) is { } tokenization)
        {
            roots.Add(tokenization);
        }

        var trees = history.GetCompileTrees();

        for (var number = 0; number < trees.Count; number++)
        {
            roots.AddRange(CreateStages(history, trees[number], $"{KeyPrefix}/{number}"));
        }

        return roots;
    }

    private static TraceSummaryNode? CreateTokenization(TraceCompilation compilation)
    {
        var children = new List<TraceSummaryNode>();

        if (compilation.Text is { } text)
        {
            children.Add(new TraceSummaryNode(InputName, GetAddressDetail(text.Address), $"{KeyPrefix}/input")
            {
                Block = text.Block,
                Address = text.Address,
                Position = text.Position
            });
        }

        if (compilation.Tokens.Count > 0)
        {
            children.Add(new TraceSummaryNode(TokensName, string.Empty, $"{KeyPrefix}/tokens")
            {
                HasChildren = true,
                Children = [.. compilation.Tokens.Select((t, i) => CreateToken(t, i))]
            });
        }

        return children.Count == 0
            ? null
            : new TraceSummaryNode(TokenizationName, string.Empty, $"{KeyPrefix}/tokenization")
            {
                HasChildren = true,
                Children = children
            };
    }

    private static TraceSummaryNode CreateToken(TraceToken token, int index)
        => new(token.Text.Length > 0 ? token.Text : token.TokenTypeName, string.Empty, $"{KeyPrefix}/tokens/{index}")
        {
            Call = token.Node,
            CallIndex = token.CallIndex,
            Position = token.Position
        };

    private static List<TraceSummaryNode> CreateStages(MemoryHistoryViewModel history, TraceCompileTree tree, string key)
    {
        var shown = Enumerable.Range(0, tree.Stages.Count).Where(i => tree.Stages[i].Role != TraceStageRole.Compilation).ToHashSet();

        var children = shown.ToLookup(i => shown.Contains(tree.GetStageParent(i)) ? tree.GetStageParent(i) : -1);

        return [.. children[-1].Select(CreateStage).OfType<TraceSummaryNode>()];

        TraceSummaryNode? CreateStage(int index)
        {
            var stage = tree.Stages[index];

            var stageKey = $"{key}/{index}";

            var nodes = children[index].Select(CreateStage).OfType<TraceSummaryNode>().ToList();

            TracePosition? position = null;

            if (!stage.IsSection)
            {
                var end = tree.GetResultPoint(index).Position;

                position = end;

                nodes.AddRange(CreateSnapshot(history, tree.GetSnapshot(end, index, labels: history.Labels), end, stageKey));
            }

            if (stage.IsSection && nodes.Count == 0)
            {
                return null;
            }

            return new TraceSummaryNode(stage.Name, string.Empty, stageKey)
            {
                Position = position,
                HasChildren = nodes.Count > 0,
                Children = nodes
            };
        }
    }

    private static List<TraceSummaryNode> CreateSnapshot(MemoryHistoryViewModel history,
                                                         TraceCompileSnapshot snapshot,
                                                         TracePosition position,
                                                         string key)
    {
        var keys = snapshot.Nodes.Select(n => n.Key).ToHashSet();

        var stages = snapshot.Nodes.Where(n => n.IsStage).Select(n => n.Key).ToHashSet();

        var children = snapshot.Nodes.Where(n => !n.IsStage).ToLookup(n => n.Parent);

        return [.. snapshot.Nodes.Where(n => !n.IsStage && (stages.Contains(n.Parent) || !keys.Contains(n.Parent))).Select(Create)];

        TraceSummaryNode Create(TraceCompileSnapshotNode node)
        {
            var nodes = children[node.Key].Select(Create).ToList();

            var address = node.NamingAddress == 0 ? node.Address : node.NamingAddress;

            return new TraceSummaryNode(node.Title, address == 0 ? string.Empty : GetAddressDetail(address), $"{key}/{node.Key}")
            {
                Block = address == 0 ? -1 : history.Store.GetBlock(address, position),
                Address = address,
                Position = position,
                HasChildren = nodes.Count > 0,
                Children = nodes
            };
        }
    }

    private static string GetAddressDetail(ulong address) => $"[{GetAddressText(address)}]";
}
