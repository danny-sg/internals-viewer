using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;

namespace InternalsViewer.Query.FullTrace;

internal static class QueryExecutionCropper
{
    private static Lazy<string?> FunctionLazy { get; } = new(() => TraceStageDefinition.Find(TraceStageRole.Query)?.Function);

    private static Lazy<HashSet<string>> CompileFunctionsLazy { get; } = new(GetCompileFunctions);

    private static string? Function => FunctionLazy.Value;

    private static HashSet<string> CompileFunctions => CompileFunctionsLazy.Value;

    public static bool IsQueryExecution(CallTreeNode node) => node.Frame is not null && node.Symbol == Function;

    public static IReadOnlyList<CallTreeNode> GetRoots(CallTree tree)
    {
        var executing = GetRoots(tree, IsQueryExecution);

        if (executing.Count == 0)
        {
            return [];
        }

        var working = GetRoots(tree, IsWorking);

        return [.. tree.GetNodes().Where(n => IsOutermostExecution(n) || IsWorker(n, executing, working)).OrderBy(n => n.Order)];
    }

    private static HashSet<CallTreeNode> GetRoots(CallTree tree, Func<CallTreeNode, bool> predicate)
        => tree.GetNodes().Where(predicate).Select(n => n.GetAncestors().Last()).ToHashSet<CallTreeNode>(ReferenceEqualityComparer.Instance);

    private static bool IsWorker(CallTreeNode node, HashSet<CallTreeNode> executing, HashSet<CallTreeNode> working)
        => node.Parent is { IsRoot: true } && !executing.Contains(node) && working.Contains(node);

    private static bool IsWorking(CallTreeNode node) => IsIterator(node) && !node.GetAncestors().Any(IsCompiling);

    private static bool IsIterator(CallTreeNode node)
        => node.Frame?.Function?.SymbolCategory is SymbolCategory.Iterator or SymbolCategory.BatchOperator;

    private static bool IsCompiling(CallTreeNode node) => CompileFunctions.Contains(node.Symbol);

    private static HashSet<string> GetCompileFunctions()
        => [.. TraceStageDefinition.All.Where(d => d.Role is TraceStageRole.Parse or TraceStageRole.Compilation).Select(d => d.Function)];

    private static bool IsOutermostExecution(CallTreeNode node)
        => IsQueryExecution(node) && node.Parent?.GetAncestors().Any(IsQueryExecution) != true;
}
