using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeTextBuilder
{
    private const string Separator = " | ";

    private const string Arrow = "->";

    private const string Branch = "|- ";

    private const string BranchLine = "|  ";

    private const string BranchSpace = "   ";

    public QueryTreeTextBuilder(QueryTreeScene scene)
    {
        Scene = scene;

        NodesById = scene.Nodes.DistinctBy(n => n.Id).ToDictionary(n => n.Id);

        var branches = scene.Branches.Where(b => NodesById.ContainsKey(b.Source) && NodesById.ContainsKey(b.Target)).ToList();

        var pairs = branches.Select(b => (b.Source, b.Target)).ToHashSet();

        Children = branches.GroupBy(b => (b.Source, GetRow(b.Source, b.Row)))
                           .ToDictionary(g => g.Key, g => g.Select(b => b.Target).ToList());

        Links = scene.Links.Where(l => NodesById.ContainsKey(l.Source)
                                       && NodesById.ContainsKey(l.Target)
                                       && !pairs.Contains((l.Source, l.Target)))
                           .GroupBy(l => (l.Source, GetRow(l.Source, l.Row)))
                           .ToDictionary(g => g.Key, g => g.ToList());
    }

    private QueryTreeScene Scene { get; }

    private Dictionary<long, QueryTreeNode> NodesById { get; }

    private Dictionary<(long Node, int Row), List<long>> Children { get; }

    private Dictionary<(long Node, int Row), List<QueryTreeEdge>> Links { get; }

    private Dictionary<long, int> Numbers { get; } = [];

    private HashSet<long> Written { get; } = [];

    private List<long> Order { get; } = [];

    private HashSet<long> Repeated { get; } = [];

    private List<string> Lines { get; } = [];

    private HashSet<long>? Scope { get; set; }

    public string GetText()
    {
        var children = Children.Values.SelectMany(c => c).ToHashSet();

        return Write([.. Scene.Nodes.DistinctBy(n => n.Id).Where(n => !children.Contains(n.Id))]);
    }

    public string GetText(QueryTreeNode node) => Write([node]);

    public string GetText(QueryTreeContainer container)
    {
        var members = Scene.Nodes.DistinctBy(n => n.Id)
                                 .Where(n => (container.IsPanel ? n.Panel : n.Container) == container.Node)
                                 .ToList();

        var scope = members.Select(n => n.Id).ToHashSet();

        var children = Children.Where(c => scope.Contains(c.Key.Node)).SelectMany(c => c.Value).ToHashSet();

        return Write([.. members.Where(n => !children.Contains(n.Id))], scope);
    }

    public string GetRowsText(QueryTreeNode node, int first, int count)
    {
        Lines.Clear();

        var entries = GetEntries(node, first, count, false);

        var texts = GetTexts(entries);

        for (var index = 0; index < entries.Count; index++)
        {
            Lines.Add(texts[index]);

            WriteItems(null, entries[index].Entries, entries[index].Nodes, string.Empty);
        }

        return string.Join(Environment.NewLine, Lines.Select(l => l.TrimEnd()));
    }

    public string GetRowText(QueryTreeNode node, QueryTreeRow row)
    {
        string[] parts = [row.IsValue ? string.Empty : row.Name, GetValue(node, row) ?? string.Empty, .. row.Cells.Select(c => c.Text)];

        return string.Join(Separator, parts.Where(p => p.Length > 0));
    }

    public string? GetValue(QueryTreeNode node, QueryTreeRow row)
        => row.Detail.Length > 0 && !row.IsNameOnly && (IsValueVisible(node) || !row.IsData) ? row.Detail : null;

    public string? GetDetail(QueryTreeNode node)
        => node is { IsStage: false, IsOutside: false, Rows.Count: 0, Operator: null, Detail.Length: > 0 }
           && (IsValueVisible(node) || !node.IsData)
            ? node.Detail
            : null;

    private static string GetNumberText(int number) => "[" + number.ToString(CultureInfo.InvariantCulture) + "]";

    private static int GetTableSpan(IReadOnlyList<QueryTreeRow> rows, int index)
    {
        var span = 1;

        while (index + span < rows.Count && rows[index + span].Depth > rows[index].Depth)
        {
            span++;
        }

        return span;
    }

    private static void Add(RowEntry entry, List<RowEntry> roots, List<RowEntry> stack)
    {
        while (stack.Count > 0 && stack[^1].Level >= entry.Level)
        {
            stack.RemoveAt(stack.Count - 1);
        }

        (stack.Count == 0 ? roots : stack[^1].Entries).Add(entry);

        stack.Add(entry);
    }

    private static List<string> GetTexts(List<RowEntry> entries)
    {
        var texts = new List<string>(entries.Count);

        var start = 0;

        for (var index = 0; index < entries.Count; index++)
        {
            if (index < entries.Count - 1 && !entries[index].HasContent)
            {
                continue;
            }

            var columns = GetColumns(entries.GetRange(start, index + 1 - start));

            for (var run = start; run <= index; run++)
            {
                texts.Add(Format(entries[run], columns));
            }

            start = index + 1;
        }

        return texts;
    }

    private static Columns GetColumns(List<RowEntry> entries)
    {
        var columns = new Columns();

        foreach (var entry in entries)
        {
            columns.Offset = Math.Max(columns.Offset, entry.Offset.Length);

            columns.Index = Math.Max(columns.Index, entry.Index.Length);

            if (entry.Detail is not null || entry.Cells.Count > 0)
            {
                columns.Name = Math.Max(columns.Name, entry.Name.Length);
            }

            if (entry.Cells.Count == 0)
            {
                continue;
            }

            columns.Detail = Math.Max(columns.Detail, (entry.Detail ?? string.Empty).Length);

            for (var cell = 0; cell < entry.Cells.Count; cell++)
            {
                if (cell == columns.Cells.Count)
                {
                    columns.Cells.Add(0);
                }

                columns.Cells[cell] = Math.Max(columns.Cells[cell], entry.Cells[cell].Length);
            }
        }

        return columns;
    }

    private static string Format(RowEntry entry, Columns columns)
    {
        var builder = new StringBuilder();

        if (columns.Offset > 0)
        {
            builder.Append(entry.Offset.PadLeft(columns.Offset)).Append(' ');
        }

        if (columns.Index > 0)
        {
            builder.Append(entry.Index.PadLeft(columns.Index)).Append(' ');
        }

        if (entry.Detail is null && entry.Cells.Count == 0)
        {
            return builder.Append(entry.Name).ToString().TrimEnd();
        }

        builder.Append(entry.Name.PadRight(columns.Name)).Append(Separator);

        if (entry.Cells.Count == 0)
        {
            return builder.Append(entry.Detail).ToString().TrimEnd();
        }

        builder.Append((entry.Detail ?? string.Empty).PadRight(columns.Detail));

        for (var cell = 0; cell < entry.Cells.Count; cell++)
        {
            builder.Append(Separator).Append(entry.Cells[cell].PadRight(columns.Cells[cell]));
        }

        return builder.ToString().TrimEnd();
    }

    private bool IsValueVisible(QueryTreeNode node) => !Scene.ValuesHidden.Contains(node.Id);

    private bool IsInScope(long node) => Scope is null || Scope.Contains(node);

    private int GetRow(long node, int row) => row >= 0 && row < NodesById[node].Rows.Count ? row : -1;

    private List<long> GetChildren(long node, int row) => Children.TryGetValue((node, row), out var children) ? children : [];

    private string GetReference(long node) => Numbers.TryGetValue(node, out var number) ? GetNumberText(number) : NodesById[node].Name;

    private string Write(List<QueryTreeNode> roots, HashSet<long>? scope = null)
    {
        Scope = scope;

        Numbers.Clear();

        WriteRoots(roots);

        SetNumbers();

        WriteRoots(roots);

        return string.Join(Environment.NewLine, Lines.Select(l => l.TrimEnd()));
    }

    private void WriteRoots(List<QueryTreeNode> roots)
    {
        Lines.Clear();

        Written.Clear();

        Order.Clear();

        Repeated.Clear();

        foreach (var root in roots)
        {
            if (Lines.Count > 0)
            {
                Lines.Add(string.Empty);
            }

            WriteNode(root, string.Empty, string.Empty);
        }
    }

    private void SetNumbers()
    {
        var targets = Links.Where(l => Written.Contains(l.Key.Node) && (l.Key.Row < 0 || IsInScope(l.Key.Node)))
                           .SelectMany(l => l.Value)
                           .Select(l => l.Target)
                           .ToHashSet();

        foreach (var node in Order.Where(n => targets.Contains(n) || Repeated.Contains(n)))
        {
            Numbers[node] = Numbers.Count + 1;
        }
    }

    private void WriteNode(QueryTreeNode node, string firstPrefix, string restPrefix)
    {
        if (!Written.Add(node.Id))
        {
            Repeated.Add(node.Id);

            Lines.Add(firstPrefix + Arrow + " " + GetReference(node.Id));

            return;
        }

        Order.Add(node.Id);

        Lines.Add(firstPrefix + GetHeader(node) + GetLinksText(node.Id, -1));

        if (!IsInScope(node.Id))
        {
            return;
        }

        WriteItems(node, GetEntries(node, 0, node.Rows.Count, true), GetChildren(node.Id, -1), restPrefix);
    }

    private void WriteItems(QueryTreeNode? owner, List<RowEntry> entries, List<long> nodes, string prefix)
    {
        var texts = GetTexts(entries);

        var count = entries.Count + nodes.Count;

        for (var index = 0; index < count; index++)
        {
            var restPrefix = prefix + (index == count - 1 ? BranchSpace : BranchLine);

            if (index >= entries.Count)
            {
                WriteNode(NodesById[nodes[index - entries.Count]], prefix + Branch, restPrefix);

                continue;
            }

            var entry = entries[index];

            var links = owner is not null && entry.Row >= 0 ? GetLinksText(owner.Id, entry.Row) : string.Empty;

            Lines.Add(prefix + Branch + texts[index] + links);

            WriteItems(owner, entry.Entries, entry.Nodes, restPrefix);
        }
    }

    private string GetHeader(QueryTreeNode node)
    {
        var builder = new StringBuilder();

        if (Numbers.TryGetValue(node.Id, out var number))
        {
            builder.Append(GetNumberText(number)).Append(' ');
        }

        builder.Append(node.Name);

        if (node.Operator is { } operatorName)
        {
            builder.Append(" (").Append(operatorName).Append(')');
        }

        if (GetDetail(node) is { } detail)
        {
            builder.Append(Separator).Append(detail);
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
            builder.Append(' ').Append(Arrow).Append(' ').Append(GetReference(link.Target));

            if (link.Label is { Length: > 0 } label)
            {
                builder.Append(" (").Append(label).Append(')');
            }
        }

        return builder.ToString();
    }

    private List<RowEntry> GetEntries(QueryTreeNode node, int first, int count, bool isWithNodes)
    {
        var roots = new List<RowEntry>();

        var stack = new List<RowEntry>();

        var tableEnds = new List<int>();

        for (var index = first; index < first + count; index++)
        {
            var row = node.Rows[index];

            tableEnds.RemoveAll(e => e <= index);

            var level = row.Depth - tableEnds.Count;

            var nodes = isWithNodes ? GetChildren(node.Id, index) : [];

            var isLabelled = row is { Label.Length: > 0, Depth: > 0 };

            if (isLabelled)
            {
                for (var outer = row.OuterLabels.Length - 1; outer >= 0; outer--)
                {
                    Add(new RowEntry(-1, level - 2 - outer, string.Empty, string.Empty, row.OuterLabels[outer].Text, null, [], []),
                        roots,
                        stack);
                }

                Add(new RowEntry(-1, level - 1, row.OffsetText, string.Empty, row.Label, null, [], []), roots, stack);
            }

            var offset = isLabelled ? string.Empty : row.OffsetText;

            if (row.Headings.Count > 0 && node.Rows.Any(r => r.Depth > row.Depth))
            {
                var heading = row.Headings.Count > 1 ? row.Headings[1] : null;

                List<string> cells = [.. row.Headings.Skip(QueryTreeRow.FirstCellHeading)];

                if (row.Name.Length > 0)
                {
                    Add(new RowEntry(index, level, offset, row.Index, row.Name, null, [], nodes), roots, stack);

                    Add(new RowEntry(-1, level + 1, string.Empty, string.Empty, row.Headings[0], heading, cells, []), roots, stack);
                }
                else
                {
                    tableEnds.Add(index + GetTableSpan(node.Rows, index));

                    Add(new RowEntry(index, level, offset, string.Empty, row.Headings[0], heading, cells, nodes), roots, stack);
                }

                continue;
            }

            var value = GetValue(node, row);

            Add(row.IsValue
                    ? new RowEntry(index, level, offset, row.Index, value ?? string.Empty, null, [], nodes)
                    : new RowEntry(index, level, offset, row.Index, row.Name, value, [.. row.Cells.Select(c => c.Text)], nodes),
                roots,
                stack);
        }

        return roots;
    }

    private sealed record RowEntry(int Row,
                                   int Level,
                                   string Offset,
                                   string Index,
                                   string Name,
                                   string? Detail,
                                   List<string> Cells,
                                   List<long> Nodes)
    {
        public List<RowEntry> Entries { get; } = [];

        public bool HasContent => Entries.Count > 0 || Nodes.Count > 0;
    }

    private sealed class Columns
    {
        public int Offset { get; set; }

        public int Index { get; set; }

        public int Name { get; set; }

        public int Detail { get; set; }

        public List<int> Cells { get; } = [];
    }
}
