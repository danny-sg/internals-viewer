using System;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeGeometry
{
    public const double Tolerance = 0.5;

    public static bool IsHorizontal(QueryTreeLine line) => Math.Abs(line.Y1 - line.Y2) < Tolerance;

    public static double GetLength(QueryTreeLine line) => Math.Abs(line.X2 - line.X1) + Math.Abs(line.Y2 - line.Y1);

    public static double GetRowMiddle(QueryTreeNode box, int row)
        => row < 0 ? QueryTreeNode.HeaderHeight / 2 : box.RowsTop + (row + 0.5) * QueryTreeNode.RowHeight;
}
