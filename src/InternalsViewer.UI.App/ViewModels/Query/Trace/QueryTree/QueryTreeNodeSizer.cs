using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeNodeSizer
{
    public const double NodeWidth = QueryTreeNode.MinimumWidth;

    public const double MaximumNodeWidth = 360;

    public const double NodeHeight = 44;

    private const double MaximumTableWidth = 520;

    private const double RowValueWidth = 150;

    private const double RowColumnGap = 10;

    private const double TextPadding = 12;

    private const double NameCharacterWidth = 7;

    private const double BadgeCharacterWidth = 5.6;

    private const double BadgeSpace = 14;

    private const double RowNameCharacterWidth = QueryTreeNode.RowNameCharacterWidth;

    private const double RowValueCharacterWidth = QueryTreeNode.RowValueCharacterWidth;

    public static void Size(IReadOnlyList<QueryTreeLayoutItem> items)
    {
        foreach (var item in items)
        {
            SetVertical(item.Node);

            item.Node.Width = item.Node is { IsContainerCollapsed: true, Operator: { } name } ? GetOperatorWidth(name)
                : item.Node.DraggedWidth is { } dragged ? Math.Max(NodeWidth, dragged)
                : item.Node.FixedWidth ?? GetWidth(item.Node);

            item.Node.Height = GetHeight(item.Node);
        }
    }

    private static void SetVertical(QueryTreeNode node)
    {
        for (var index = 0; index < node.Rows.Count; index++)
        {
            var row = node.Rows[index];

            var span = 1;

            while (index + span < node.Rows.Count && node.Rows[index + span].Depth > row.Depth)
            {
                span++;
            }

            row.IsVertical = row.Headings.Count > 0
                             && row.Name.Length > 0
                             && span > 1
                             && row.Name.Length * RowNameCharacterWidth <= span * QueryTreeNode.RowHeight;
        }
    }

    private static double GetHeight(QueryTreeNode node)
        => node is { IsContainerCollapsed: true, Operator: not null }
            ? QueryTreeGeometry.FoldedHeight
            : node.Rows.Count > 0
            ? node.RowsTop + node.Rows.Count * QueryTreeNode.RowHeight
            : node.Operator is not null
                ? node.RowsTop
                : node.IsStage || node.Detail.Length > 0
                    ? node.TitleTop + NodeHeight
                    : node.RowsTop;

    private static double GetWidth(QueryTreeNode node)
    {
        var title = Math.Max(node.Name.Length, node.MaximumNameLength) * NameCharacterWidth
                    + node.Badges.Sum(b => b.Name.Length * BadgeCharacterWidth + BadgeSpace)
                    + (node.IsSteppable ? QueryTreeNode.StepButtonsWidth : 0)
                    + TextPadding * 2;

        if (node.Operator is { } name)
        {
            title = Math.Max(title, GetOperatorWidth(name));
        }

        if (node.IsOutside)
        {
            return Math.Min(title, MaximumNodeWidth);
        }

        if (node.Rows.Count == 0)
        {
            return Math.Clamp(title, NodeWidth, MaximumNodeWidth);
        }

        var depths = node.Rows.Max(r => r.Depth) + 1;

        var names = new double[depths];

        var indexes = new double[depths];

        var tables = new bool[depths];

        var hasDetail = Enumerable.Repeat(true, depths).ToArray();

        for (var index = 0; index < node.Rows.Count; index++)
        {
            var row = node.Rows[index];

            if (!row.IsNameOnly)
            {
                names[row.Depth] = Math.Max(names[row.Depth],
                                            row.IsVertical
                                                ? QueryTreeNode.VerticalNameWidth
                                                : Math.Max(row.Name.Length, row.MaximumNameLength) * RowNameCharacterWidth);
            }

            if (row.Index.Length > 0)
            {
                indexes[row.Depth] = Math.Max(indexes[row.Depth], row.Index.Length * RowValueCharacterWidth + RowColumnGap);
            }

            if (row.Label.Length > 0 && row.Depth > 0)
            {
                for (var column = Math.Max(QueryTreeRowLabel.GetFirstColumn(row), 0); column < row.Depth; column++)
                {
                    var lines = QueryTreeRowLabel.Wrap(QueryTreeRowLabel.GetText(row, column),
                                                       QueryTreeRowLabel.GetSpan(node.Rows, index, column),
                                                       l => l.Length);

                    names[column] = Math.Max(names[column],
                                             lines.Max(l => l.Length) * RowNameCharacterWidth
                                             + (row.ToggleList is null || column != row.Depth - 1 ? 0 : QueryTreeNode.ChevronSpace));
                }
            }

            if (row.Headings.Count > 0 && row.Depth + 1 < depths)
            {
                names[row.Depth + 1] = Math.Max(names[row.Depth + 1], row.Headings[0].Length * RowNameCharacterWidth);

                tables[row.Depth + 1] = true;

                hasDetail[row.Depth + 1] &= row.HasTableDetail;
            }
        }

        var offsets = node.Rows.Any(r => r.Offset is not null)
            ? node.Rows.Max(r => r.OffsetText.Length) * RowValueCharacterWidth + RowColumnGap
            : 0;

        double GetStart(int depth) => offsets + Enumerable.Range(0, depth + 1).Sum(d => indexes[d] + names[d] + RowColumnGap);

        double GetEnd(QueryTreeRow row)
            => row.IsNameOnly
                ? GetStart(row.Depth) - names[row.Depth] - RowColumnGap + row.Name.Length * RowNameCharacterWidth
                : GetStart(row.Depth)
                  + GetValueNameWidth(row)
                  + (row.IsData ? GetValueWidth(row, QueryTreeNode.DataValueWidth)
                      : hasDetail[row.Depth] ? GetValueWidth(row, RowValueWidth)
                      : 0);

        double GetHeadingEnd(QueryTreeRow row)
            => row.Headings.Count > 1 && row.Depth + 1 < depths
                ? GetStart(row.Depth + 1) + row.Headings[1].Length * RowNameCharacterWidth
                : 0;

        var cells = GetCellWidths(node).Sum();

        var widest = node.Rows.Max(r => Math.Max(GetEnd(r), GetHeadingEnd(r))
                                        + (r.IsLinked ? QueryTreeNode.ChevronSpace : 0))
                     + cells;

        var maximum = (tables.Contains(true) || node.Rows.Any(r => r.IsData) ? MaximumTableWidth : MaximumNodeWidth)
                      + cells
                      + node.Rows.Max(GetValueNameWidth);

        return Math.Clamp(Math.Max(widest + TextPadding, title), NodeWidth, maximum);
    }

    private static double GetOperatorWidth(string name)
        => QueryTreeNode.IconSize + QueryTreeNode.IconGap + name.Length * NameCharacterWidth + TextPadding * 2;

    private static double GetDetailWidth(QueryTreeRow row) => row.MaximumDetailLength * RowValueCharacterWidth;

    private static double GetValueWidth(QueryTreeRow row, double reserve)
        => Math.Max(QueryTreeNode.GetMinimumValueWidth(row, reserve), GetDetailWidth(row));

    private static double GetValueNameWidth(QueryTreeRow row)
        => row.ValueName is { } name ? name.Length * RowNameCharacterWidth + RowColumnGap : 0;

    private static IEnumerable<double> GetCellWidths(QueryTreeNode node)
        => Enumerable.Range(0, node.Rows.Max(r => r.TableCellCount))
                     .Select(c => Math.Max(QueryTreeNode.CellWidth,
                                           node.Rows.Max(r => Math.Max(c < r.Cells.Count
                                                                           ? Math.Max(r.Cells[c].Text.Length, r.Cells[c].MaximumLength)
                                                                           : 0,
                                                                       c < r.TableCellCount
                                                                          ? r.Headings[QueryTreeRow.FirstCellHeading + c].Length
                                                                          : 0))
                                           * RowValueCharacterWidth
                                           + RowColumnGap));
}
