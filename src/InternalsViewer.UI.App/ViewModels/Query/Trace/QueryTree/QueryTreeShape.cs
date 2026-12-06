using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeShape(List<QueryTreeLayoutItem> items, List<QueryTreeLink> links)
{
    private HashSet<Box> Boxes { get; } = [.. items.Select(i => new Box(i.Node.Id,
                                                                        i.Parent,
                                                                        i.Row,
                                                                        i.IsNewLink,
                                                                        i.IsOwned,
                                                                        i.IsRight,
                                                                        i.IsCorner,
                                                                        i.Node.Rows.Count,
                                                                        i.Node.IsCollapsed,
                                                                        i.Node.IsStage))];

    private HashSet<QueryTreeLink> Links { get; } = [.. links];

    public bool Matches(QueryTreeShape other) => Boxes.SetEquals(other.Boxes) && Links.SetEquals(other.Links);

    private readonly record struct Box(long Id,
                                       long Parent,
                                       int Row,
                                       bool IsNewLink,
                                       bool IsOwned,
                                       bool IsRight,
                                       bool IsCorner,
                                       int RowCount,
                                       bool IsCollapsed,
                                       bool IsStage);
}
