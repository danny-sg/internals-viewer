using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeNodeSizer
{
    public const double NodeWidth = QueryTreeNode.MinimumWidth;

    public const double MaximumNodeWidth = 360;

    public const double NodeHeight = 44;

    private const double MaximumTableWidth = 520;

    public static void Size(IReadOnlyList<QueryTreeLayoutItem> items)
    {
        using var measurer = new QueryTreeTextMeasurer();

        foreach (var item in items)
        {
            SetVertical(item.Node);

            item.Node.Width = item.Node is { IsContainerCollapsed: true, Operator: { } name } ? measurer.GetOperatorWidth(name)
                : item.Node.DraggedWidth is { } dragged ? Math.Max(NodeWidth, dragged)
                : item.Node.FixedWidth ?? GetWidth(item.Node, measurer);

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
                             && row.Name.Length * QueryTreeNode.RowNameCharacterWidth <= span * QueryTreeNode.RowHeight;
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

    private static double GetWidth(QueryTreeNode node, QueryTreeTextMeasurer measurer)
    {
        if (node.IsOutside)
        {
            return Math.Min(measurer.GetTitleWidth(node), MaximumNodeWidth);
        }

        var width = Math.Max(measurer.GetFitWidth(node), NodeWidth);

        if (node.Rows.Count == 0)
        {
            return Math.Min(width, MaximumNodeWidth);
        }

        var limit = IsTable(node) ? MaximumTableWidth : MaximumNodeWidth;

        return width <= limit ? width : Math.Min(width, limit + measurer.GetCellsWidth(node) + measurer.GetValueNameWidth(node));
    }

    private static bool IsTable(QueryTreeNode node)
    {
        var depth = node.Rows.Max(r => r.Depth);

        return node.Rows.Any(r => r.IsData || (r.Headings.Count > 0 && r.Depth < depth));
    }
}
