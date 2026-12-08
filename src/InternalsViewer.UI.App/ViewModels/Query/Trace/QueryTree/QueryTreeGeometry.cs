using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeGeometry
{
    public const double Tolerance = 0.5;

    public const double FoldedHeight = QueryTreeNode.OperatorHeight - 2 * QueryTreeLayout.PanelPadding;

    public static bool IsHorizontal(QueryTreeLine line) 
        => Math.Abs(line.Y1 - line.Y2) < Tolerance;

    public static double GetLength(QueryTreeLine line) 
        => Math.Abs(line.X2 - line.X1) + Math.Abs(line.Y2 - line.Y1);

    public static (double Low, double High) GetSpan(double first, double second) => (Math.Min(first, second), Math.Max(first, second));

    public static QueryTreeArea GetBounds(double x1, double y1, double x2, double y2)
        => new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2));

    public static QueryTreeArea GetBounds(QueryTreeLine line) => GetBounds(line.X1, line.Y1, line.X2, line.Y2);

    public static QueryTreeArea GetBounds(QueryTreeNode node) => QueryTreeArea.FromSize(node.X, node.Y, node.Width, node.Height);

    public static QueryTreeArea GetBounds(QueryTreeContainer container)
        => QueryTreeArea.FromSize(container.X, container.Y, container.Width, container.Height);

    public static QueryTreeArea GetBounds(QueryTreeLabel label) => QueryTreeArea.FromSize(label.X, label.Y, label.Width, label.Height);

    public static double GetRowMiddle(QueryTreeNode node, int row)
        => row < 0 || IsFolded(node) ? GetTitleMiddle(node) : node.RowsTop + (row + 0.5) * QueryTreeNode.RowHeight;

    public static double GetTitleMiddle(QueryTreeNode node)
        => IsFolded(node)
            ? FoldedHeight / 2
            : node.TitleTop + QueryTreeNode.HeaderHeight / 2;

    public static bool IsFolded(QueryTreeNode node)
        => node is { IsContainerCollapsed: true, Operator: not null };
}
