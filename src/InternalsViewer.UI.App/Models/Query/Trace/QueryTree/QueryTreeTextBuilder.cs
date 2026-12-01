using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeTextBuilder
{
    private const string Separator = " | ";

    private const string Arrow = "→ ";

    private const string RowIndent = "  ";

    private const string HeaderLine = "│ ";

    private const string Branch = "├─ ";

    private const string LastBranch = "└─ ";

    private const string BranchLine = "│  ";

    private const string BranchSpace = "   ";

    private const int DepthWidth = 2;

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
        => string.Join(Environment.NewLine, GetRowLines(node, first, count).Select(l => l.Text));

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

    private static RowLine Format(RowCells line, Columns columns)
    {
        var builder = new StringBuilder();

        if (columns.Offset > 0)
        {
            builder.Append(line.Offset.PadLeft(columns.Offset)).Append(' ');
        }

        builder.Append(' ', line.Depth * DepthWidth);

        var lead = builder.Length;

        if (columns.Indexes[line.Depth] > 0)
        {
            builder.Append(line.Index.PadLeft(columns.Indexes[line.Depth])).Append(' ');
        }

        if (line.Detail is null && line.Cells.Count == 0)
        {
            builder.Append(line.Name);

            return new RowLine(line.Row, builder.ToString().TrimEnd(), lead);
        }

        builder.Append(line.Name.PadRight(columns.Names[line.Depth])).Append(Separator);

        if (line.Cells.Count == 0)
        {
            builder.Append(line.Detail);

            return new RowLine(line.Row, builder.ToString().TrimEnd(), lead);
        }

        builder.Append((line.Detail ?? string.Empty).PadRight(columns.Details[line.Depth]));

        for (var cell = 0; cell < line.Cells.Count; cell++)
        {
            builder.Append(Separator).Append(line.Cells[cell].PadRight(columns.Cells[line.Depth][cell]));
        }

        return new RowLine(line.Row, builder.ToString().TrimEnd(), lead);
    }

    private static Columns GetColumns(List<RowCells> lines)
    {
        var depthCount = lines.Count == 0 ? 0 : lines.Max(l => l.Depth) + 1;

        var columns = new Columns(lines.Count == 0 ? 0 : lines.Max(l => l.Offset.Length),
                                  new int[depthCount],
                                  new int[depthCount],
                                  new int[depthCount],
                                  [.. Enumerable.Range(0, depthCount).Select(_ => new List<int>())]);

        foreach (var line in lines)
        {
            var depth = line.Depth;

            columns.Indexes[depth] = Math.Max(columns.Indexes[depth], line.Index.Length);

            if (line.Detail is not null || line.Cells.Count > 0)
            {
                columns.Names[depth] = Math.Max(columns.Names[depth], line.Name.Length);
            }

            if (line.Cells.Count == 0)
            {
                continue;
            }

            columns.Details[depth] = Math.Max(columns.Details[depth], (line.Detail ?? string.Empty).Length);

            var widths = columns.Cells[depth];

            for (var cell = 0; cell < line.Cells.Count; cell++)
            {
                if (cell == widths.Count)
                {
                    widths.Add(0);
                }

                widths[cell] = Math.Max(widths[cell], line.Cells[cell].Length);
            }
        }

        return columns;
    }

    private bool IsValueVisible(QueryTreeNode node) => !Scene.ValuesHidden.Contains(node.Id);

    private int GetRow(long node, int row) => row >= 0 && row < NodesById[node].Rows.Count ? row : -1;

    private List<long> GetChildren(long node, int row) => Children.TryGetValue((node, row), out var children) ? children : [];

    private bool IsInScope(long node) => Scope is null || Scope.Contains(node);

    private string Write(List<QueryTreeNode> roots, HashSet<long>? scope = null)
    {
        Scope = scope;

        Numbers.Clear();

        Written.Clear();

        Lines.Clear();

        SetNumbers(roots);

        foreach (var root in roots)
        {
            if (Lines.Count > 0)
            {
                Lines.Add(string.Empty);
            }

            WriteNode(root, string.Empty, string.Empty);
        }

        return string.Join(Environment.NewLine, Lines.Select(l => l.TrimEnd()));
    }

    private void SetNumbers(List<QueryTreeNode> roots)
    {
        var order = new List<long>();

        var seen = new HashSet<long>();

        var repeated = new HashSet<long>();

        void Visit(long node)
        {
            if (!seen.Add(node))
            {
                repeated.Add(node);

                return;
            }

            order.Add(node);

            if (!IsInScope(node))
            {
                return;
            }

            for (var row = 0; row < NodesById[node].Rows.Count; row++)
            {
                GetChildren(node, row).ForEach(Visit);
            }

            GetChildren(node, -1).ForEach(Visit);
        }

        roots.ForEach(r => Visit(r.Id));

        var targets = Links.Where(l => seen.Contains(l.Key.Node) && (l.Key.Row < 0 || IsInScope(l.Key.Node)))
                           .SelectMany(l => l.Value)
                           .Select(l => l.Target)
                           .ToHashSet();

        foreach (var node in order.Where(n => targets.Contains(n) || repeated.Contains(n)))
        {
            Numbers[node] = Numbers.Count + 1;
        }
    }

    private void WriteNode(QueryTreeNode node, string headerPrefix, string bodyPrefix)
    {
        if (!Written.Add(node.Id))
        {
            Lines.Add(headerPrefix + Arrow + GetNumberText(Numbers[node.Id]));

            return;
        }

        Lines.Add(headerPrefix + GetHeader(node) + GetLinksText(node.Id, -1));

        if (!IsInScope(node.Id))
        {
            return;
        }

        var headerChildren = GetChildren(node.Id, -1);

        var rowPrefix = bodyPrefix + (headerChildren.Count > 0 ? HeaderLine : RowIndent);

        foreach (var line in GetRowLines(node, 0, node.Rows.Count))
        {
            if (line.Row < 0)
            {
                Lines.Add(rowPrefix + line.Text);

                continue;
            }

            Lines.Add(rowPrefix + line.Text + GetLinksText(node.Id, line.Row));

            WriteChildren(GetChildren(node.Id, line.Row), rowPrefix + new string(' ', line.Lead));
        }

        WriteChildren(headerChildren, bodyPrefix);
    }

    private void WriteChildren(List<long> children, string prefix)
    {
        for (var index = 0; index < children.Count; index++)
        {
            var isLast = index == children.Count - 1;

            WriteNode(NodesById[children[index]], prefix + (isLast ? LastBranch : Branch), prefix + (isLast ? BranchSpace : BranchLine));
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
            builder.Append(' ')
                   .Append(Arrow)
                   .Append(Numbers.TryGetValue(link.Target, out var number) ? GetNumberText(number) : NodesById[link.Target].Name);

            if (link.Label is { Length: > 0 } label)
            {
                builder.Append(" (").Append(label).Append(')');
            }
        }

        return builder.ToString();
    }

    private List<RowLine> GetRowLines(QueryTreeNode node, int first, int count)
    {
        var lines = new List<RowCells>();

        for (var index = first; index < first + count; index++)
        {
            AddRowCells(node, index, lines);
        }

        var columns = GetColumns(lines);

        return [.. lines.Select(l => Format(l, columns))];
    }

    private void AddRowCells(QueryTreeNode node, int index, List<RowCells> lines)
    {
        var row = node.Rows[index];

        var isLabelled = row is { Label.Length: > 0, Depth: > 0 };

        if (isLabelled)
        {
            lines.Add(new RowCells(-1, row.OffsetText, row.Depth - 1, string.Empty, row.Label, null, []));
        }

        var offset = isLabelled ? string.Empty : row.OffsetText;

        if (row.Headings.Count > 0 && node.Rows.Any(r => r.Depth > row.Depth))
        {
            var isNamed = row.Name.Length > 0;

            if (isNamed)
            {
                lines.Add(new RowCells(index, offset, row.Depth, row.Index, row.Name, null, []));
            }

            lines.Add(new RowCells(isNamed ? -1 : index,
                                   isNamed ? string.Empty : offset,
                                   row.Depth + 1,
                                   string.Empty,
                                   row.Headings[0],
                                   row.Headings.Count > 1 ? row.Headings[1] : null,
                                   [.. row.Headings.Skip(QueryTreeRow.FirstCellHeading)]));

            return;
        }

        var value = GetValue(node, row);

        lines.Add(row.IsValue
                      ? new RowCells(index, offset, row.Depth, row.Index, value ?? string.Empty, null, [])
                      : new RowCells(index, offset, row.Depth, row.Index, row.Name, value, [.. row.Cells.Select(c => c.Text)]));
    }

    private readonly record struct RowCells(int Row,
                                            string Offset,
                                            int Depth,
                                            string Index,
                                            string Name,
                                            string? Detail,
                                            List<string> Cells);

    private readonly record struct Columns(int Offset, int[] Indexes, int[] Names, int[] Details, List<int>[] Cells);

    private readonly record struct RowLine(int Row, string Text, int Lead);
}
