using System;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeGeometry
{
    public const double Tolerance = 0.5;

    public static bool IsHorizontal(QueryTreeLine line) => Math.Abs(line.Y1 - line.Y2) < Tolerance;

    public static double GetLength(QueryTreeLine line) => Math.Abs(line.X2 - line.X1) + Math.Abs(line.Y2 - line.Y1);

    public static double GetRowMiddle(QueryTreeNode node, int row)
        => row < 0 || IsFolded(node) ? GetTitleMiddle(node) : node.RowsTop + (row + 0.5) * QueryTreeNode.RowHeight;

    public static double GetTitleMiddle(QueryTreeNode node)
        => IsFolded(node)
            ? QueryTreeNode.OperatorHeight / 2
            : (node.Operator is null ? 0 : QueryTreeNode.OperatorHeight) + QueryTreeNode.HeaderHeight / 2;

    private static bool IsFolded(QueryTreeNode node) => node is { IsContainerCollapsed: true, Operator: not null };
}
