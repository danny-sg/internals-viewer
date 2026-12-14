using System.ComponentModel;
using System.Globalization;
using System.Text;
using InternalsViewer.Mcp.Documents;
using InternalsViewer.Mcp.Formatting;
using InternalsViewer.Mcp.Interfaces.Commands;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace InternalsViewer.Mcp.Tools.Queries;

[McpServerToolType]
public sealed class QueryTreeCommandTools(McpDocumentResolver documents)
{
    private const string NodeDescription = "A node id from query_tree such as #1A2B3C, or words from the node's name, operator or value";

    private const string RowDescription = "A row number from query_tree such as r3, or words from the row's name";

    private const string NthDescription = "The nth node matching the words, counted from 1";

    private const string RowPart = "row";

    private const string BoxPart = "box";

    private const string ContainerPart = "container";

    private const string DetailPart = "detail";

    private const string AllPart = "all";

    private const string ChangeStep = "change";

    private const string RowStep = "row";

    private const string BreakpointStep = "breakpoint";

    private const string ValueStep = "value";

    private const string ChoiceSeparator = " › ";

    private const string ChoiceIndent = "  ";

    private const int MaximumChanges = 20;

    private McpDocumentResolver Documents { get; } = documents;

    private static string[] ChoiceSeparators { get; } = ["›", " > "];

    [McpServerTool(Name = "query_tree_expand")]
    [Description("Expand or collapse part of the Execution Trace or the Compilation Tree, as the user does with its chevrons " +
                 "and right-click menu. part row expands or collapses what a row leads to, or the elements of a list row. " +
                 "box does the same for what hangs from a box, container for a plan operator's whole container, and detail " +
                 "switches a box between its Detail (expand true) and its Summary (expand false). all is Expand All or " +
                 "Collapse All under a box, or over the whole tree when no node is given. It changes only the view, so read " +
                 "the tree again with query_tree")]
    public async Task<string> Expand([Description("True to expand or show the detail, false to collapse or show the summary")]
                                     bool expand = true,
                                     [Description("row, box, container, detail or all. Defaults to row when a row is given, box " +
                                                  "when only a node is given, and all when neither is")]
                                     string? part = null,
                                     [Description(NodeDescription)] string? node = null,
                                     [Description(RowDescription)] string? row = null,
                                     [Description(NthDescription)] int? n = null,
                                     [Description(QueryTreeTools.TreeDescription)] string tree = QueryTreeTools.ExecutionTree,
                                     [Description(QueryTreeTools.TabDescription)] string? tab = null,
                                     CancellationToken cancellationToken = default)
    {
        var mode = QueryTreeTools.ParseMode(tree);

        var selected = ParsePart(part, node, row);

        var (scope, shown) = await QueryTreeTools.OpenTreeAsync(Documents, tab, mode, cancellationToken);

        if (node is null)
        {
            if (selected != AllPart)
            {
                throw new McpException($"part {selected} needs a node. Take one from query_tree.");
            }

            await scope.RunAsync<IQueryTreeCommands>(c => c.SetTreeExpandedAsync(mode, null, expand), cancellationToken);

            return $"{(expand ? "Expanded" : "Collapsed")} everything in the {shown.Title}.";
        }

        var target = QueryTreeTools.ResolveNode(shown, new QueryTreeTools.TreeTarget(node, N: n));

        var rowIndex = QueryTreeTools.ResolveRow(shown, target, row);

        if (selected == AllPart)
        {
            if (!target.CanExpandAll)
            {
                throw new McpException($"Nothing under {Describe(target)} expands or collapses.");
            }

            await scope.RunAsync<IQueryTreeCommands>(c => c.SetTreeExpandedAsync(mode, target.Id, expand), cancellationToken);

            return $"{(expand ? "Expanded" : "Collapsed")} everything under {Describe(target)} in the {shown.Title}.";
        }

        var (toggle, toggled, isExpanded, described) = GetToggle(shown, target, rowIndex, selected);

        if (isExpanded == expand)
        {
            return selected == DetailPart
                ? $"{described} already shows its {(expand ? "detail" : "summary")}."
                : $"{described} is already {(expand ? "expanded" : "collapsed")}.";
        }

        await scope.RunAsync<IQueryTreeCommands>(c => c.ToggleTreeAsync(mode, toggle, toggled.Id, rowIndex), cancellationToken);

        return selected == DetailPart
            ? $"{described} now shows its {(expand ? "detail" : "summary")} in the {shown.Title}."
            : $"{(expand ? "Expanded" : "Collapsed")} {described} in the {shown.Title}.";
    }

    [McpServerTool(Name = "query_tree_fields")]
    [Description("List the fields a box of the Execution Trace or the Compilation Tree can show, as its right-click field menu " +
                 "does, and show or hide them. Showing a field adds its row and the boxes it leads to. The menu also has the " +
                 "Current Call bar and the Calls the object makes, with their Arguments and Return, named like Calls › GetRow " +
                 "› Return. Changes made here last while the tree is open and are not saved, and reset undoes them for the box")]
    public async Task<string> Fields([Description(NodeDescription)] string node,
                                     [Description("Fields to show, named as the menu lists them")] List<string>? show = null,
                                     [Description("Fields to hide, named as the menu lists them")] List<string>? hide = null,
                                     [Description("Undo the changes made here to the box's fields first")] bool reset = false,
                                     [Description("A row of the box that holds an object embedded in it, such as a stack field, " +
                                                  "for that object's fields")]
                                     string? row = null,
                                     [Description(NthDescription)] int? n = null,
                                     [Description(QueryTreeTools.TreeDescription)] string tree = QueryTreeTools.ExecutionTree,
                                     [Description(QueryTreeTools.TabDescription)] string? tab = null,
                                     CancellationToken cancellationToken = default)
    {
        var mode = QueryTreeTools.ParseMode(tree);

        var (scope, shown) = await QueryTreeTools.OpenTreeAsync(Documents, tab, mode, cancellationToken);

        var target = QueryTreeTools.ResolveNode(shown, new QueryTreeTools.TreeTarget(node, N: n));

        var rowIndex = QueryTreeTools.ResolveRow(shown, target, row);

        var described = rowIndex >= 0 ? $"{QueryTreeTools.GetRowName(target.Rows[rowIndex])} of {Describe(target)}" : Describe(target);

        if (!(rowIndex >= 0 ? target.Rows[rowIndex].HasFields : target.HasFields))
        {
            throw new McpException($"{described} has no field menu.");
        }

        if (reset)
        {
            await scope.RunAsync<IQueryTreeCommands>(c => c.ResetTreeFieldsAsync(mode, target.Id, rowIndex), cancellationToken);
        }

        var choices = await GetChoicesAsync(scope, mode, target.Id, rowIndex, cancellationToken);

        var changes = (show ?? []).Select(f => (Name: f, IsVisible: true))
                                  .Concat((hide ?? []).Select(f => (Name: f, IsVisible: false)))
                                  .Select(f => (Path: ResolveChoice(choices, f.Name, described), f.IsVisible))
                                  .ToList();

        var builder = new StringBuilder();

        if (reset)
        {
            builder.AppendLine($"Put back the fields of {described} as the user had them.");
        }

        foreach (var (path, isVisible) in changes)
        {
            var name = string.Join(ChoiceSeparator, path);

            if (GetChoice(choices, path).IsVisible == isVisible)
            {
                builder.AppendLine($"{name} is already {(isVisible ? "shown" : "hidden")}.");

                continue;
            }

            await scope.RunAsync<IQueryTreeCommands>(c => c.SetTreeFieldAsync(mode, target.Id, rowIndex, path, isVisible),
                                                     cancellationToken);

            choices = await GetChoicesAsync(scope, mode, target.Id, rowIndex, cancellationToken);

            builder.AppendLine($"{(isVisible ? "Showed" : "Hid")} {name}.");
        }

        if (builder.Length > 0)
        {
            builder.AppendLine();
        }

        builder.AppendLine($"Fields of {described} in the {shown.Title}, [x] shown, (default) on when the box starts:");

        WriteChoices(builder, choices, string.Empty);

        return builder.ToString();
    }

    [McpServerTool(Name = "query_tree_step")]
    [Description("Step the Execution Trace as its Previous and Next buttons do, then say where the playhead is and which rows " +
                 "changed. by change moves to the next change of a value on screen, or to the next breakpoint when " +
                 "breakpoints are set, so collapse or hide what should not count first. row moves to the next result row, " +
                 "breakpoint to the next breakpoint, and value with a node and row to the next change of that one value, as " +
                 "the Step Next button beside it does. Read the whole tree again with query_tree")]
    public async Task<string> Step([Description("change, row, breakpoint or value")] string by = ChangeStep,
                                   [Description("True to step forward, false to step back")] bool forward = true,
                                   [Description("With value, " + NodeDescription)] string? node = null,
                                   [Description("With value, " + RowDescription)] string? row = null,
                                   [Description(NthDescription)] int? n = null,
                                   [Description(QueryTreeTools.TabDescription)] string? tab = null,
                                   CancellationToken cancellationToken = default)
    {
        var step = ParseStep(by);

        var (scope, shown) = await QueryTreeTools.OpenTreeAsync(Documents, tab, McpQueryTreeMode.Execution, cancellationToken);

        long? nodeId = null;

        var rowIndex = -1;

        var what = step switch
        {
            McpQueryTreeStep.Change when shown.HasBreakpoints => "breakpoint",
            McpQueryTreeStep.Change => "change of a value on screen",
            McpQueryTreeStep.Row => "result row",
            _ => "breakpoint"
        };

        if (step == McpQueryTreeStep.Breakpoint && !shown.HasBreakpoints)
        {
            throw new McpException("No breakpoints are set in the Execution Trace. Step by change, row or value instead.");
        }

        if (step == McpQueryTreeStep.Value)
        {
            if (node is null || row is null)
            {
                throw new McpException("Stepping by value needs the node and the row of the value. Take them from query_tree.");
            }

            var target = QueryTreeTools.ResolveNode(shown, new QueryTreeTools.TreeTarget(node, N: n));

            rowIndex = QueryTreeTools.ResolveRow(shown, target, row);

            var name = $"{QueryTreeTools.GetRowName(target.Rows[rowIndex])} of {Describe(target)}";

            if (!target.Rows[rowIndex].CanStep)
            {
                throw new McpException($"{name} does not step. Only values the run changes step.");
            }

            nodeId = target.Id;

            what = $"change of {name}";
        }

        var isMoved = await scope.RunAsync<IQueryTreeCommands, bool>(c => c.StepTreeAsync(step, forward, nodeId, rowIndex),
                                                                     cancellationToken);

        var direction = forward ? "next" : "previous";

        if (!isMoved)
        {
            var at = shown.Position is { } position ? $" at {Format.Position(position)}" : string.Empty;

            return $"There is no {direction} {what} from the playhead{at}.";
        }

        var after = QueryTreeTools.GetTree(await scope.ReadContextAsync(cancellationToken), McpQueryTreeMode.Execution);

        var builder = new StringBuilder();

        var moved = after.Position is { } now ? $" at {Format.Position(now)}" : string.Empty;

        var resultRow = QueryTreeTools.GetRowText(after) is { } text ? $", {text}" : string.Empty;

        builder.AppendLine($"Moved to the {direction} {what}{moved}{resultRow}.");

        WriteChanges(builder, after);

        return builder.ToString();
    }

    private static string ParsePart(string? part, string? node, string? row)
    {
        if (string.IsNullOrWhiteSpace(part))
        {
            return row is not null ? RowPart : node is not null ? BoxPart : AllPart;
        }

        var text = part.Trim().ToLowerInvariant();

        return text is RowPart or BoxPart or ContainerPart or DetailPart or AllPart
            ? text
            : throw new McpException($"'{part}' is not a part. Use row, box, container, detail or all.");
    }

    private static McpQueryTreeStep ParseStep(string by)
        => by.Trim().ToLowerInvariant() switch
        {
            ChangeStep => McpQueryTreeStep.Change,
            RowStep => McpQueryTreeStep.Row,
            BreakpointStep => McpQueryTreeStep.Breakpoint,
            ValueStep => McpQueryTreeStep.Value,
            _ => throw new McpException($"'{by}' is not a step. Use change, row, breakpoint or value.")
        };

    private static (McpQueryTreeToggle Toggle, McpQueryTreeNode Node, bool IsExpanded, string Described) GetToggle(
        McpQueryTree tree,
        McpQueryTreeNode node,
        int row,
        string part)
    {
        var described = Describe(node);

        switch (part)
        {
            case RowPart:
            {
                if (row < 0)
                {
                    throw new McpException($"part row needs a row of {described}. Take one from query_tree.");
                }

                var found = node.Rows[row];

                var name = $"{QueryTreeTools.GetRowName(found)} of {described}";

                if (found.CanCollapse)
                {
                    return (McpQueryTreeToggle.Row, node, !found.IsCollapsed, name);
                }

                return found.CanCollapseList
                    ? (McpQueryTreeToggle.List, node, !found.IsListCollapsed, name)
                    : throw new McpException($"{name} does not lead to anything that expands or collapses.");
            }
            case BoxPart:
            {
                return node.CanCollapse
                    ? (McpQueryTreeToggle.Box, node, !node.IsCollapsed, described)
                    : throw new McpException($"Nothing hangs from {described} to expand or collapse. Use part row for one of " +
                                             "its rows, detail for its Summary and Detail, or all.");
            }
            case ContainerPart:
            {
                var root = node.CanCollapseContainer
                    ? node
                    : tree.Nodes.FirstOrDefault(n => n.Id == node.Container && n.CanCollapseContainer)
                      ?? throw new McpException($"{described} is not in a plan operator's container that collapses.");

                return (McpQueryTreeToggle.Container, root, !root.IsContainerCollapsed, $"the container of {Describe(root)}");
            }
            default:
            {
                return node.HasDetail
                    ? (McpQueryTreeToggle.Summary, node, !node.IsSummary, described)
                    : throw new McpException($"{described} has no Summary and Detail to switch between.");
            }
        }
    }

    private static string Describe(McpQueryTreeNode node)
        => node.Operator is { Length: > 0 } operatorName ? $"{node.Name} ({operatorName})" : node.Name;

    private static async Task<List<McpQueryTreeFieldChoice>> GetChoicesAsync(McpDocumentScope scope,
                                                                             McpQueryTreeMode mode,
                                                                             long node,
                                                                             int row,
                                                                             CancellationToken cancellationToken)
        => await scope.RunAsync<IQueryTreeCommands, List<McpQueryTreeFieldChoice>>(c => c.GetTreeFieldsAsync(mode, node, row),
                                                                                   cancellationToken);

    private static List<string> ResolveChoice(List<McpQueryTreeFieldChoice> choices, string name, string described)
    {
        var parts = name.Split(ChoiceSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var leaves = GetLeaves(choices, []).ToList();

        var path = leaves.FirstOrDefault(p => p.Count == parts.Length && p.Zip(parts).All(z => IsSameName(z.First, z.Second)));

        if (path is not null)
        {
            return path;
        }

        if (parts.Length > 0 && GetGroup(choices, parts) is { } group)
        {
            throw new McpException($"{string.Join(ChoiceSeparator, parts)} is a submenu. Pick one of " +
                                   $"{JoinPaths(GetLeaves(group.Choices, [.. parts]))}.");
        }

        List<List<string>> ends = parts.Length == 0 ? [] : [.. leaves.Where(p => IsSameName(p[^1], parts[^1]))];

        return ends.Count switch
        {
            1 => ends[0],
            0 => throw new McpException($"No field '{name}' in the menu of {described}. It has {JoinPaths(leaves)}."),
            _ => throw new McpException($"'{name}' is in more than one place. Give the whole name, one of {JoinPaths(ends)}.")
        };
    }

    private static bool IsSameName(string name, string other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);

    private static string JoinPaths(IEnumerable<List<string>> paths)
        => string.Join(", ", paths.Select(p => string.Join(ChoiceSeparator, p)));

    private static IEnumerable<List<string>> GetLeaves(List<McpQueryTreeFieldChoice> choices, List<string> parent)
    {
        foreach (var choice in choices)
        {
            List<string> path = [.. parent, choice.Name];

            if (choice.Choices.Count == 0)
            {
                yield return path;

                continue;
            }

            foreach (var leaf in GetLeaves(choice.Choices, path))
            {
                yield return leaf;
            }
        }
    }

    private static McpQueryTreeFieldChoice? GetGroup(List<McpQueryTreeFieldChoice> choices, string[] parts)
    {
        McpQueryTreeFieldChoice? found = null;

        foreach (var part in parts)
        {
            found = choices.FirstOrDefault(c => IsSameName(c.Name, part));

            if (found is null)
            {
                return null;
            }

            choices = found.Choices;
        }

        return found is { Choices.Count: > 0 } ? found : null;
    }

    private static McpQueryTreeFieldChoice GetChoice(List<McpQueryTreeFieldChoice> choices, List<string> path)
    {
        var found = choices.First(c => c.Name == path[0]);

        foreach (var name in path.Skip(1))
        {
            found = found.Choices.First(c => c.Name == name);
        }

        return found;
    }

    private static void WriteChoices(StringBuilder builder, List<McpQueryTreeFieldChoice> choices, string indent)
    {
        foreach (var choice in choices)
        {
            if (choice.Choices.Count > 0)
            {
                builder.AppendLine($"{indent}{choice.Name}");

                WriteChoices(builder, choice.Choices, indent + ChoiceIndent);

                continue;
            }

            var isDefault = choice.IsDefault ? " (default)" : string.Empty;

            builder.AppendLine($"{indent}[{(choice.IsVisible ? "x" : " ")}] {choice.Name}{isDefault}");
        }
    }

    private static void WriteChanges(StringBuilder builder, McpQueryTree tree)
    {
        var changes = tree.Nodes.SelectMany(n => n.Rows.Select((r, i) => (Node: n, Row: r, Index: i)))
                                .Where(c => c.Row.IsNew)
                                .ToList();

        if (changes.Count == 0)
        {
            builder.AppendLine("No row on screen changed.");

            return;
        }

        builder.AppendLine("Changed:");

        foreach (var (node, row, index) in changes.Take(MaximumChanges))
        {
            var value = row.CurrentCall is { } call
                ? call
                : row.Detail.Length > 0 && !row.IsNameOnly && (!row.IsData || !node.IsValueHidden)
                    ? row.Detail
                    : null;

            var shown = value is null ? string.Empty : $" = {value}";

            builder.AppendLine($"  #{node.Id:X} {Describe(node)} r{index.ToString(CultureInfo.InvariantCulture)} " +
                               $"{QueryTreeTools.GetRowName(row)}{shown}");
        }

        if (changes.Count > MaximumChanges)
        {
            builder.AppendLine("More rows changed. Read them with query_tree.");
        }
    }
}
