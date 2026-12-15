using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.Graph.Layout;

internal static class GraphGeometry
{
    public const double Tolerance = 0.5;

    public static bool IsHorizontal(GraphLine line) 
        => Math.Abs(line.Y1 - line.Y2) < Tolerance;

    public static double GetLength(GraphLine line) 
        => Math.Abs(line.X2 - line.X1) + Math.Abs(line.Y2 - line.Y1);

    public static (double Low, double High) GetSpan(double first, double second) => (Math.Min(first, second), Math.Max(first, second));

    public static GraphArea GetBounds(double x1, double y1, double x2, double y2)
        => new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2));

    public static GraphArea GetBounds(GraphLine line) => GetBounds(line.X1, line.Y1, line.X2, line.Y2);

    public static GraphArea GetBounds(GraphNode node) => GraphArea.FromSize(node.X, node.Y, node.Width, node.Height);

    public static GraphArea GetBounds(GraphContainer container)
        => GraphArea.FromSize(container.X, container.Y, container.Width, container.Height);

    public static GraphArea GetBounds(GraphLabel label) => GraphArea.FromSize(label.X, label.Y, label.Width, label.Height);

    public static double GetRowMiddle(GraphNode node, int row)
        => row < 0 || IsFolded(node) ? GetTitleMiddle(node) : node.RowsTop + (row + 0.5) * GraphNode.RowHeight;

    public static double GetTitleMiddle(GraphNode node)
        => IsFolded(node)
            ? GraphLayout.FoldedHeight / 2
            : node.TitleTop + GraphNode.HeaderHeight / 2;

    public static bool IsFolded(GraphNode node)
        => node is { IsContainerCollapsed: true, HasContainerHeader: true };
}
