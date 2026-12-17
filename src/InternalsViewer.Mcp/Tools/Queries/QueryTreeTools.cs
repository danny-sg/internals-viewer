using System.ComponentModel;
using System.Globalization;
using System.Text;
using InternalsViewer.Mcp.Documents;
using InternalsViewer.Mcp.Formatting;
using InternalsViewer.Mcp.Interfaces.Commands;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace InternalsViewer.Mcp.Tools.Queries;

[McpServerToolType]
public sealed class QueryTreeTools(McpDocumentResolver documents)
{
    internal const string TabDescription = "Query tab id from list_tabs; the active Query tab when omitted";

    internal const string TreeDescription = "execution for the Execution Trace or compilation for the Compilation Tree";

    internal const string ExecutionTree = "execution";

    private const string PlayheadNone = "none";

    private const string RowPlayhead = "row ";

    private const string StagePlayhead = "stage ";

    private const string NodePrefix = "#";

    private const string RowPrefix = "r";

    private const int MaximumTargets = 20;

    private const int MaximumWaitSeconds = 50;

    private const int MaximumWalkthroughSteps = 20;

    private const int MaximumListedNodes = 8;

    private const string CurrentCallName = "Current Call";

    private const string PlayheadDescription = "Where the playhead goes while this is shown: none to leave it, row N for the Nth " +
                                               "result row of the Execution Trace, stage Name for the end of a stage in the " +
                                               "Compilation Tree, or a position as hex Sequence:Steps";

    private const string CommentDescription = "What to tell the user, shown beside the arrows. It is Markdown: put class and " +
                                              "field names in backticks, for example `CQScanHash`, and use **bold** sparingly";

    private McpDocumentResolver Documents { get; } = documents;

    [McpServerTool(Name = "query_tree", ReadOnly = true)]
    [Description("Read the Execution Trace or the Compilation Tree as the user sees it at the playhead: each node, an engine " +
                 "object, with its rows of fields and values, what hangs from each row and the open indicator. The Execution " +
                 "Trace follows the values of the current result row through the operators, the Compilation Tree shows the plan " +
                 "being built. Opens the tree when it is not open. Node ids (#...) and row numbers (r...) are for " +
                 "query_tree_indicate. Needs a Full Trace")]
    public async Task<string> Tree([Description(TreeDescription)] string tree = ExecutionTree,
                                   [Description("Words from a node's name, operator or value; prints only the matching nodes")]
                                   string? find = null,
                                   [Description("Print each node's rows")] bool rows = true,
                                   [Description(TabDescription)] string? tab = null,
                                   CancellationToken cancellationToken = default)
    {
        var mode = ParseMode(tree);

        var scope = await Documents.ResolveAsync(tab, cancellationToken);

        scope.RequireTrace();

        await scope.RunAsync<IQueryTreeCommands>(c => c.OpenTreeAsync(mode, false), cancellationToken);

        var shown = GetTree(await scope.ReadContextAsync(cancellationToken), mode);

        if (shown.IsLoading)
        {
            return $"The {shown.Title} is still loading. Call query_tree again.";
        }

        if (shown.Nodes.Count == 0)
        {
            return shown.EmptyText.Length > 0 ? shown.EmptyText : $"The {shown.Title} is empty at the playhead.";
        }

        var builder = new StringBuilder();

        WriteHeading(builder, shown, scope.Query.TabId);

        var writer = new TreeWriter(shown, rows);

        if (find is null)
        {
            writer.WriteAll(builder);

            return builder.ToString();
        }

        var matches = FindNodes(shown, find);

        if (matches.Count == 0)
        {
            throw new McpException($"No node in the {shown.Title} matches '{find}'. {ListNodes(shown)}");
        }

        writer.WriteOnly(builder, matches);

        return builder.ToString();
    }

    [McpServerTool(Name = "query_tree_indicate")]
    [Description("Point arrows at nodes or rows of the Execution Trace or the Compilation Tree with a comment, to show the user " +
                 "one thing, for example 'the probe row's value is read here'. Take node ids and row numbers from query_tree. " +
                 "The user can drag the comment out of the way and closes it with its close button, and a new indicator " +
                 "replaces the open one. With next the comment has a Next button. For several steps use " +
                 "query_tree_walkthrough. wait waits that many seconds for the user and says how it closed, otherwise call " +
                 "query_tree_indicate_wait. Call query_tree_indicate_clear when the conversation moves on")]
    public async Task<string> Indicate([Description("The nodes or rows to point at")] List<TreeTarget> targets,
                                       [Description(CommentDescription)] string comment,
                                       [Description(TreeDescription)] string tree = ExecutionTree,
                                       [Description("Show a Next button")] bool next = false,
                                       [Description(PlayheadDescription)] string playhead = PlayheadNone,
                                       [Description("Seconds to wait for the user to close it, up to 50, or 0 to return at once")]
                                       int wait = 0,
                                       [Description(TabDescription)] string? tab = null,
                                       CancellationToken cancellationToken = default)
    {
        var mode = ParseMode(tree);

        var (scope, shown) = await OpenTreeAsync(Documents, tab, mode, cancellationToken);

        var (step, described) = ResolveStep(scope.RequireTrace(), shown, targets, comment, next, playhead);

        var uncropped = await UncropForStepsAsync(scope, [step], cancellationToken);

        var id = await ShowIndicatorAsync(scope, mode, [step], cancellationToken);

        var text = Format.WithNote($"Indicator {id} points at {described} in the {shown.Title}.", uncropped);

        return wait > 0 ? $"{text}{Environment.NewLine}{await WaitForIndicatorAsync(scope, id, wait, cancellationToken)}" : text;
    }

    [McpServerTool(Name = "query_tree_walkthrough")]
    [Description("Walk the user through several places in the Execution Trace or the Compilation Tree in one go. Each step " +
                 "points arrows at nodes or rows with a comment, as query_tree_indicate does, and can move the playhead, for " +
                 "example to the next result row. The app shows the first step and its Next button moves to the next step at " +
                 "once, with no call needed in between. The last step has Finish, and the close button ends the walkthrough " +
                 "early. Plan every step first, in the order of your explanation. It waits up to wait seconds and says how far " +
                 "the user got. Call query_tree_indicate_wait with the id while it is still open")]
    public async Task<string> Walkthrough([Description("The steps in order")] List<TreeWalkthroughStep> steps,
                                          [Description(TreeDescription)] string tree = ExecutionTree,
                                          [Description("Seconds to wait for the user, up to 50, or 0 to return at once")]
                                          int wait = 30,
                                          [Description(TabDescription)] string? tab = null,
                                          CancellationToken cancellationToken = default)
    {
        if (steps.Count == 0)
        {
            throw new McpException("Give at least one step.");
        }

        if (steps.Count > MaximumWalkthroughSteps)
        {
            throw new McpException($"Give {MaximumWalkthroughSteps} steps or fewer.");
        }

        var mode = ParseMode(tree);

        var (scope, shown) = await OpenTreeAsync(Documents, tab, mode, cancellationToken);

        var trace = scope.RequireTrace();

        var resolved = new List<McpQueryTreeIndicatorStep>(steps.Count);

        var builder = new StringBuilder();

        for (var index = 0; index < steps.Count; index++)
        {
            var (step, described) = ResolveStep(trace,
                                                shown,
                                                steps[index].Targets,
                                                steps[index].Comment,
                                                index < steps.Count - 1,
                                                steps[index].Playhead);

            resolved.Add(step);

            builder.AppendLine($"  {index + 1}. {described}");
        }

        var uncropped = await UncropForStepsAsync(scope, resolved, cancellationToken);

        var id = await ShowIndicatorAsync(scope, mode, resolved, cancellationToken);

        var text = $"Walkthrough {id} with {steps.Count} steps in the {shown.Title}:{Environment.NewLine}{builder}";

        if (uncropped is not null)
        {
            text = $"{text}{uncropped}{Environment.NewLine}";
        }

        return wait > 0 ? $"{text}{await WaitForIndicatorAsync(scope, id, wait, cancellationToken)}" : text;
    }

    [McpServerTool(Name = "query_tree_indicate_wait", ReadOnly = true)]
    [Description("Wait for the user to close an indicator or a walkthrough on the Execution Trace or the Compilation Tree, up " +
                 "to 50 seconds, and say how it closed and at which step: Next, closed by the user, replaced, cleared or " +
                 "gone. Call it again while it is still open")]
    public async Task<string> IndicateWait([Description("The id query_tree_indicate or query_tree_walkthrough returned")]
                                           string id,
                                           [Description("Seconds to wait, up to 50")] int seconds = 30,
                                           [Description(TabDescription)] string? tab = null,
                                           CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(id, out var indicator))
        {
            throw new McpException($"'{id}' is not an indicator id. Use the id query_tree_indicate or query_tree_walkthrough " +
                                   "returned.");
        }

        var scope = await Documents.ResolveAsync(tab, cancellationToken);

        return await WaitForIndicatorAsync(scope, indicator, seconds, cancellationToken);
    }

    [McpServerTool(Name = "query_tree_indicate_clear")]
    [Description("Remove the open indicator or walkthrough from the Execution Trace and the Compilation Tree, for when the " +
                 "conversation moves on to something else")]
    public async Task<string> IndicateClear([Description(TabDescription)] string? tab = null,
                                            CancellationToken cancellationToken = default)
    {
        var scope = await Documents.ResolveAsync(tab, cancellationToken);

        var isCleared = await scope.RunAsync<IQueryTreeCommands, bool>(c => c.ClearTreeIndicatorAsync(), cancellationToken);

        return isCleared ? "Cleared the indicator." : "No indicator was open.";
    }

    internal static async Task<(McpDocumentScope Scope, McpQueryTree Tree)> OpenTreeAsync(McpDocumentResolver documents,
                                                                                          string? tab,
                                                                                          McpQueryTreeMode mode,
                                                                                          CancellationToken cancellationToken)
    {
        var scope = await documents.ResolveAsync(tab, cancellationToken);

        scope.RequireTrace();

        await scope.RunAsync<IQueryTreeCommands>(c => c.OpenTreeAsync(mode, true), cancellationToken);

        var shown = GetTree(await scope.ReadContextAsync(cancellationToken), mode);

        if (shown.IsLoading)
        {
            throw new McpException($"The {shown.Title} is still loading. Try again.");
        }

        if (shown.Nodes.Count == 0)
        {
            throw new McpException(shown.EmptyText.Length > 0 ? shown.EmptyText : $"The {shown.Title} is empty at the playhead.");
        }

        return (scope, shown);
    }

    internal static McpQueryTree GetTree(QueryContext context, McpQueryTreeMode mode)
        => context.Trees.FirstOrDefault(t => t.Mode == mode)
           ?? throw new McpException($"The {(mode == McpQueryTreeMode.Execution ? "Execution Trace" : "Compilation Tree")} " +
                                     "did not open.");

    internal static McpQueryTreeMode ParseMode(string tree)
        => tree.Trim().ToLowerInvariant() switch
        {
            ExecutionTree => McpQueryTreeMode.Execution,
            "compilation" => McpQueryTreeMode.Compilation,
            _ => throw new McpException($"'{tree}' is not a tree. Use execution for the Execution Trace or compilation for the " +
                                        "Compilation Tree.")
        };

    internal static string? GetRowText(McpQueryTree tree)
    {
        if (tree is not { Mode: McpQueryTreeMode.Execution, Tree.RowPoints: { Count: > 0 } points, Position: { } at })
        {
            return null;
        }

        var row = points.Count(p => p.Position <= at);

        return row == 0 ? "before the first row" : $"row {row} of {points.Count}";
    }

    internal static McpQueryTreeNode ResolveNode(McpQueryTree tree, TreeTarget target)
    {
        var text = target.Node.Trim();

        if (text.StartsWith(NodePrefix, StringComparison.Ordinal))
        {
            if (!long.TryParse(text[NodePrefix.Length..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var id))
            {
                throw new McpException($"'{text}' is not a node id. Node ids look like #1A2B3C in query_tree.");
            }

            return tree.Nodes.FirstOrDefault(n => n.Id == id)
                   ?? throw new McpException($"No node {text} in the {tree.Title} at the playhead. {ListNodes(tree)}");
        }

        var matches = FindNodes(tree, text);

        if (matches.Count == 0)
        {
            throw new McpException($"No node in the {tree.Title} matches '{text}'. {ListNodes(tree)}");
        }

        var nth = Math.Max(target.N ?? 1, 1);

        return nth <= matches.Count
            ? matches[nth - 1]
            : throw new McpException($"Only {matches.Count} nodes match '{text}', so there is no node {nth}.");
    }

    internal static int ResolveRow(McpQueryTree tree, McpQueryTreeNode node, string? row)
    {
        if (string.IsNullOrWhiteSpace(row))
        {
            return -1;
        }

        var text = row.Trim();

        var number = text.StartsWith(RowPrefix, StringComparison.OrdinalIgnoreCase) ? text[RowPrefix.Length..] : text;

        if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            return index < node.Rows.Count
                ? index
                : throw new McpException($"{node.Name} in the {tree.Title} has {node.Rows.Count} rows, so there is no row {text}.");
        }

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var found = node.Rows.FindIndex(r => parts.All(p => GetRowName(r).Contains(p, StringComparison.OrdinalIgnoreCase)));

        if (found >= 0)
        {
            return found;
        }

        var names = string.Join(", ", node.Rows.Select(GetRowName).Where(n => n.Length > 0).Distinct().Take(MaximumListedNodes));

        throw new McpException($"No row of {node.Name} matches '{text}'. Its rows include {names}.");
    }

    internal static string GetRowName(McpQueryTreeRow row)
        => string.Join(' ',
                       row.OuterLabels.AsEnumerable()
                          .Reverse()
                          .Concat([row.Label, row.Index, row.Name, row.CurrentCall is null ? string.Empty : CurrentCallName])
                          .Where(p => p.Length > 0));

    private static void WriteHeading(StringBuilder builder, McpQueryTree tree, string tabId)
    {
        var at = tree.Position is { } position ? $" at {Format.Position(position)}" : string.Empty;

        var row = GetRowText(tree) is { } text ? $", {text}" : string.Empty;

        builder.AppendLine($"{tree.Title} of Query tab {tabId}{at}{row}");

        if (tree.Status.Length > 0)
        {
            builder.AppendLine($"stage: {tree.Status}");
        }

        if (tree.Root is { Length: > 0 } root)
        {
            builder.AppendLine($"showing: {root}");
        }

        if (tree.Mode == McpQueryTreeMode.Execution && tree.PathName.Length > 0)
        {
            builder.AppendLine($"selected path: {tree.PathName}");
        }

        if (tree.Mode == McpQueryTreeMode.Compilation && GetStageNames(tree) is { Count: > 0 } stages)
        {
            builder.AppendLine($"stages for playhead stage Name: {string.Join(", ", stages)}");
        }

        if (tree.Nodes.Any(n => n.IsValueHidden))
        {
            builder.AppendLine("values are hidden in this tree, it shows the structure");
        }

        if (tree.Indicator is { } indicator)
        {
            var hasNext = indicator.HasNext ? " and Next" : string.Empty;

            var step = indicator.Steps > 1 ? $" at step {indicator.Step + 1} of {indicator.Steps}" : string.Empty;

            builder.AppendLine($"indicator: {indicator.Id}{step} with {indicator.Targets} arrows{hasNext}, " +
                               "cleared with query_tree_indicate_clear");
        }

        builder.AppendLine();
    }

    private static List<string> GetStageNames(McpQueryTree tree)
        => tree.Tree is { } compiled
            ? [.. compiled.Stages.Where(s => s.Role != TraceStageRole.Compilation).Select(s => s.Name).Distinct()]
            : [];

    private static List<McpQueryTreeNode> FindNodes(McpQueryTree tree, string words)
    {
        var parts = words.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return [.. tree.Nodes.Where(n => parts.Length > 0 && parts.All(p => IsInNode(n, p)))];
    }

    private static bool IsInNode(McpQueryTreeNode node, string word)
        => node.Name.Contains(word, StringComparison.OrdinalIgnoreCase)
           || node.Operator?.Contains(word, StringComparison.OrdinalIgnoreCase) == true
           || node.Detail.Contains(word, StringComparison.OrdinalIgnoreCase);

    private static string ListNodes(McpQueryTree tree)
    {
        var names = tree.Nodes.Select(n => n.Name).Distinct().Take(MaximumListedNodes).ToList();

        var more = tree.Nodes.Count > names.Count ? ", etc." : string.Empty;

        return $"Nodes include {string.Join(", ", names)}{more} Call query_tree to see them all.";
    }

    private static (McpQueryTreeIndicatorStep Step, string Described) ResolveStep(TraceResult trace,
                                                                                 McpQueryTree tree,
                                                                                 List<TreeTarget> targets,
                                                                                 string comment,
                                                                                 bool hasNext,
                                                                                 string playhead)
    {
        if (targets.Count == 0)
        {
            throw new McpException("Give at least one target for each step.");
        }

        if (targets.Count > MaximumTargets)
        {
            throw new McpException($"That is more than {MaximumTargets} arrows. Point at fewer nodes.");
        }

        if (string.IsNullOrWhiteSpace(comment))
        {
            throw new McpException("Give a comment for the user at each step.");
        }

        var resolved = new List<McpQueryTreeIndicatorTarget>(targets.Count);

        var described = new List<string>(targets.Count);

        foreach (var target in targets)
        {
            var node = ResolveNode(tree, target);

            var row = ResolveRow(tree, node, target.Row);

            resolved.Add(new McpQueryTreeIndicatorTarget(node.Id, row, target.Label));

            var rowText = row >= 0 ? $" {RowPrefix}{row} {GetRowName(node.Rows[row])}" : string.Empty;

            var label = target.Label is { Length: > 0 } text ? $" ({text})" : string.Empty;

            described.Add($"{node.Name}{rowText}{label}");
        }

        var point = GetPlayhead(trace, tree, playhead);

        var moved = point is { } at ? $", playhead at {Format.Position(at)}" : string.Empty;

        return (new McpQueryTreeIndicatorStep(resolved, comment, hasNext, point), string.Join(", ", described) + moved);
    }

    private static TracePoint? GetPlayhead(TraceResult trace, McpQueryTree tree, string playhead)
    {
        var text = playhead.Trim();

        if (text.Length == 0 || string.Equals(text, PlayheadNone, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (text.StartsWith(RowPlayhead, StringComparison.OrdinalIgnoreCase))
        {
            return GetRowPoint(tree, text[RowPlayhead.Length..].Trim());
        }

        if (text.StartsWith(StagePlayhead, StringComparison.OrdinalIgnoreCase))
        {
            return GetStagePoint(tree, text[StagePlayhead.Length..].Trim());
        }

        return trace.Store.Timeline.GetPoint(Parse.Position(text));
    }

    private static TracePoint GetRowPoint(McpQueryTree tree, string text)
    {
        if (tree is not { Mode: McpQueryTreeMode.Execution, Tree.RowPoints: { Count: > 0 } points })
        {
            throw new McpException("row N moves the playhead to a result row of the Execution Trace. Use stage Name or a " +
                                   "position for the Compilation Tree.");
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var row) || row < 1 || row > points.Count)
        {
            throw new McpException($"'{text}' is not a result row. The Execution Trace has rows 1 to {points.Count}.");
        }

        return points[row - 1];
    }

    private static TracePoint GetStagePoint(McpQueryTree tree, string text)
    {
        if (tree.Tree is not { } compiled)
        {
            throw new McpException($"The {tree.Title} has no stages.");
        }

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        for (var index = 0; index < compiled.Stages.Count; index++)
        {
            var stage = compiled.Stages[index];

            if (stage.Role != TraceStageRole.Compilation
                && parts.Length > 0
                && parts.All(p => stage.Name.Contains(p, StringComparison.OrdinalIgnoreCase)))
            {
                return compiled.GetResultPoint(index);
            }
        }

        throw new McpException($"No stage matches '{text}'. The stages are {string.Join(", ", GetStageNames(tree))}.");
    }

    private static Task<string?> UncropForStepsAsync(McpDocumentScope scope,
                                                     List<McpQueryTreeIndicatorStep> steps,
                                                     CancellationToken cancellationToken)
        => scope.UncropForAsync([],
                                [.. steps.Where(s => s.Playhead is not null).Select(s => s.Playhead!.Value.Position)],
                                cancellationToken);

    private static Task<Guid> ShowIndicatorAsync(McpDocumentScope scope,
                                                 McpQueryTreeMode mode,
                                                 List<McpQueryTreeIndicatorStep> steps,
                                                 CancellationToken cancellationToken)
        => scope.RunAsync<IQueryTreeCommands, Guid>(c => c.ShowTreeIndicatorAsync(mode, new McpQueryTreeIndicatorRequest(steps)),
                                                    cancellationToken);

    private static async Task<string> WaitForIndicatorAsync(McpDocumentScope scope,
                                                            Guid id,
                                                            int seconds,
                                                            CancellationToken cancellationToken)
    {
        var timeout = TimeSpan.FromSeconds(Math.Clamp(seconds, 1, MaximumWaitSeconds));

        var result = await scope.RunAsync<IQueryTreeCommands, McpIndicatorResult?>(c => c.WaitForTreeIndicatorAsync(id, timeout),
                                                                                   cancellationToken);

        if (result is not null)
        {
            return Format.IndicatorResult(result);
        }

        var open = (await scope.ReadContextAsync(cancellationToken)).Trees.Select(t => t.Indicator).FirstOrDefault(i => i?.Id == id);

        var at = open is { Steps: > 1 } shown ? $" at step {shown.Step + 1} of {shown.Steps}" : string.Empty;

        return $"Still open{at} after {timeout.TotalSeconds:N0} seconds. Call query_tree_indicate_wait with id {id} to keep waiting.";
    }

    public sealed record TreeTarget(
        [property: Description("A node id from query_tree such as #1A2B3C, or words from the node's name, operator or value")]
        string Node,
        [property: Description("A row number from query_tree such as r3, or words from the row's name. Points at the whole " +
                               "node when omitted")]
        string? Row = null,
        [property: Description("The nth node matching the words, counted from 1")] int? N = null,
        [property: Description("A short label beside this arrow")] string? Label = null);

    public sealed record TreeWalkthroughStep(
        [property: Description("The nodes or rows to point at in this step")] List<TreeTarget> Targets,
        [property: Description(CommentDescription)] string Comment,
        [property: Description(PlayheadDescription)] string Playhead = PlayheadNone);

    private sealed class TreeWriter
    {
        private const string Arrow = "→ ";

        private const string RowIndent = "  ";

        private const string HeaderLine = "│ ";

        private const string Branch = "├─ ";

        private const string LastBranch = "└─ ";

        private const string BranchLine = "│  ";

        private const string BranchSpace = "   ";

        private const string Separator = " | ";

        private const string IdleCall = "(idle)";

        private const string FillText = " [fills]";

        public TreeWriter(McpQueryTree tree, bool hasRows)
        {
            Tree = tree;

            HasRows = hasRows;

            Nodes = tree.Nodes.ToDictionary(n => n.Id);

            var branches = tree.Branches.Where(b => Nodes.ContainsKey(b.Source) && Nodes.ContainsKey(b.Target)).ToList();

            var pairs = branches.Select(b => (b.Source, b.Target)).ToHashSet();

            Children = branches.GroupBy(b => (b.Source, GetRow(b.Source, b.Row)))
                               .ToDictionary(g => g.Key, g => g.Select(b => b.Target).Distinct().ToList());

            Links = tree.Links.Where(l => Nodes.ContainsKey(l.Source)
                                          && Nodes.ContainsKey(l.Target)
                                          && !pairs.Contains((l.Source, l.Target)))
                              .GroupBy(l => (l.Source, GetRow(l.Source, l.Row)))
                              .ToDictionary(g => g.Key, g => g.ToList());
        }

        private McpQueryTree Tree { get; }

        private bool HasRows { get; }

        private Dictionary<long, McpQueryTreeNode> Nodes { get; }

        private Dictionary<(long Node, int Row), List<long>> Children { get; }

        private Dictionary<(long Node, int Row), List<McpQueryTreeEdge>> Links { get; }

        private HashSet<long> Written { get; } = [];

        public void WriteAll(StringBuilder builder)
        {
            var children = Children.Values.SelectMany(c => c).ToHashSet();

            foreach (var root in Tree.Nodes.Where(n => !children.Contains(n.Id)))
            {
                WriteNode(builder, root, string.Empty, string.Empty, true);
            }

            foreach (var node in Tree.Nodes.Where(n => !Written.Contains(n.Id)))
            {
                WriteNode(builder, node, string.Empty, string.Empty, true);
            }
        }

        public void WriteOnly(StringBuilder builder, List<McpQueryTreeNode> nodes)
        {
            foreach (var node in nodes)
            {
                WriteNode(builder, node, string.Empty, string.Empty, false);

                builder.AppendLine();
            }
        }

        private void WriteNode(StringBuilder builder, McpQueryTreeNode node, string headerPrefix, string bodyPrefix, bool isRecursive)
        {
            if (!Written.Add(node.Id))
            {
                builder.AppendLine($"{headerPrefix}{Arrow}{GetReference(node)} {node.Name}");

                return;
            }

            builder.AppendLine($"{headerPrefix}{GetHeader(node)}{GetLinksText(node.Id, -1)}");

            var headerChildren = GetChildren(node.Id, -1);

            if (!HasRows)
            {
                headerChildren = [.. Enumerable.Range(0, node.Rows.Count).SelectMany(r => GetChildren(node.Id, r)), .. headerChildren];
            }

            var rowPrefix = bodyPrefix + (headerChildren.Count > 0 ? HeaderLine : RowIndent);

            for (var index = 0; HasRows && index < node.Rows.Count; index++)
            {
                builder.AppendLine($"{rowPrefix}{GetRowText(node, index)}{GetLinksText(node.Id, index)}");

                WriteChildren(builder, GetChildren(node.Id, index), rowPrefix + RowIndent + RowIndent, isRecursive);
            }

            WriteChildren(builder, headerChildren, bodyPrefix, isRecursive);
        }

        private void WriteChildren(StringBuilder builder, List<long> children, string prefix, bool isRecursive)
        {
            for (var index = 0; index < children.Count; index++)
            {
                var isLast = index == children.Count - 1;

                var child = Nodes[children[index]];

                var header = prefix + (isLast ? LastBranch : Branch);

                if (!isRecursive)
                {
                    builder.AppendLine($"{header}{GetReference(child)} {child.Name}");

                    continue;
                }

                WriteNode(builder, child, header, prefix + (isLast ? BranchSpace : BranchLine), true);
            }
        }

        private string GetHeader(McpQueryTreeNode node)
        {
            var builder = new StringBuilder();

            builder.Append(GetReference(node)).Append(' ').Append(node.Name);

            if (node.Operator is { Length: > 0 } operatorName)
            {
                builder.Append(" (").Append(operatorName).Append(')');
            }

            if (node.Rows.Count == 0 && node.Detail.Length > 0 && node.Detail != node.Name && (!node.IsData || !node.IsValueHidden))
            {
                builder.Append(Separator).Append(node.Detail);
            }

            if (node.Badges.Count > 0)
            {
                builder.Append(" {").Append(string.Join(", ", node.Badges)).Append('}');
            }

            if (node.IsStage)
            {
                builder.Append(" [stage]");
            }

            if (node.IsAbsent)
            {
                builder.Append(" [not present]");
            }

            if (node.IsSummary)
            {
                builder.Append(" [summary]");
            }

            if (node.IsNew)
            {
                builder.Append(" [changed]");
            }

            if (node.IsBreakpoint)
            {
                builder.Append(" [breakpoint]");
            }

            if (node.IsCollapsed)
            {
                builder.Append(" [collapsed]");
            }

            if (node.IsContainerCollapsed)
            {
                builder.Append(" [container collapsed]");
            }

            return builder.ToString();
        }

        private static string GetRowText(McpQueryTreeNode node, int index)
        {
            var row = node.Rows[index];

            var builder = new StringBuilder();

            builder.Append(RowPrefix).Append(index.ToString(CultureInfo.InvariantCulture)).Append(' ');

            builder.Append(' ', row.Depth * RowIndent.Length);

            var name = GetRowName(row);

            var value = row.Detail.Length > 0 && !row.IsNameOnly && (!row.IsData || !node.IsValueHidden) ? row.Detail : null;

            if (row.Headings.Count > 0)
            {
                builder.Append(name).Append(Separator).Append(string.Join(Separator, row.Headings));
            }
            else if (row.CurrentCall is { } call)
            {
                builder.Append(name).Append(" = ").Append(call.Length > 0 ? call : IdleCall);

                if (row.CurrentCallReturn is { Length: > 0 } returned)
                {
                    builder.Append(" Returned ").Append(returned);
                }
            }
            else if (row.IsValue)
            {
                builder.Append(value ?? name);
            }
            else
            {
                builder.Append(name);

                if (value is not null && value != row.Name)
                {
                    builder.Append(" = ").Append(value);
                }
            }

            foreach (var cell in row.Cells)
            {
                builder.Append(Separator).Append(cell);
            }

            if (row.Offset is { } offset)
            {
                builder.Append($" (+0x{offset:X})");
            }

            if (row.IsCurrent)
            {
                builder.Append(" [current]");
            }

            if (row.IsNew)
            {
                builder.Append(" [changed]");
            }

            if (row.IsOutput)
            {
                builder.Append(" [output]");
            }

            if (row.IsBreakpoint)
            {
                builder.Append(" [breakpoint]");
            }

            if (row.IsCollapsed || row.IsListCollapsed)
            {
                builder.Append(" [collapsed]");
            }

            return builder.ToString();
        }

        private string GetLinksText(long node, int row)
        {
            if (!Links.TryGetValue((node, row), out var links))
            {
                return string.Empty;
            }

            var builder = new StringBuilder();

            foreach (var link in links)
            {
                builder.Append(' ').Append(Arrow).Append(GetReference(Nodes[link.Target]));

                if (link.TargetRow >= 0)
                {
                    builder.Append(' ').Append(RowPrefix).Append(link.TargetRow.ToString(CultureInfo.InvariantCulture));
                }

                if (link.Label is { Length: > 0 } label)
                {
                    builder.Append(" (").Append(label).Append(')');
                }

                if (link.IsFill)
                {
                    builder.Append(FillText);
                }
            }

            return builder.ToString();
        }

        private int GetRow(long node, int row) => row >= 0 && row < Nodes[node].Rows.Count ? row : -1;

        private List<long> GetChildren(long node, int row) => Children.TryGetValue((node, row), out var children) ? children : [];

        private static string GetReference(McpQueryTreeNode node) => $"{NodePrefix}{node.Id:X}";
    }
}
