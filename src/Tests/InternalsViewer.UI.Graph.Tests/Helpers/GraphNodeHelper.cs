using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.Graph.Tests.Helpers;

internal static class GraphNodeHelper
{
    public const double NodeWidth = 190;

    public static void Size(List<GraphItem> items)
    {
        foreach (var item in items)
        {
            item.Node.Width = NodeWidth;

            item.Node.Height = item.Node.RowsTop + item.Node.Rows.Count * GraphNode.RowHeight;
        }
    }
}
