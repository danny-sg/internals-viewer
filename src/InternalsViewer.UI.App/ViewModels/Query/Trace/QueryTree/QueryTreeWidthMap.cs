using System.Collections.Generic;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeWidthMap(Dictionary<(long Id, bool IsCollapsed), double> widths)
{
    public static QueryTreeWidthMap Empty { get; } = new([]);

    private Dictionary<(long Id, bool IsCollapsed), double> Widths { get; } = widths;

    public void Apply(List<QueryTreeLayoutItem> items)
    {
        foreach (var item in items)
        {
            item.Node.FixedWidth = Widths.TryGetValue((item.Node.Id, item.Node.IsCollapsed), out var width) ? width : null;
        }
    }

    public QueryTreeWidthMap With(List<QueryTreeLayoutItem> items)
    {
        var widths = new Dictionary<(long Id, bool IsCollapsed), double>(Widths);

        foreach (var item in items)
        {
            if (item.Node.DraggedWidth is null && item.Node is not { IsContainerCollapsed: true, Operator: not null })
            {
                widths.TryAdd((item.Node.Id, item.Node.IsCollapsed), item.Node.Width);
            }
        }

        return new QueryTreeWidthMap(widths);
    }
}
