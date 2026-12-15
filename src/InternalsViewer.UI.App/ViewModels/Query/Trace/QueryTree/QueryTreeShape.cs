using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeShape(List<QueryTreeLayoutItem> items, List<GraphLink> links)
{
    private HashSet<Box> Boxes { get; } = [.. items.Select(i => new Box(i.Node.Id,
                                                                        i.Parent,
                                                                        i.Row,
                                                                        i.IsOwned,
                                                                        i.IsRight,
                                                                        i.Node.Rows.Count,
                                                                        i.Node.IsCollapsed,
                                                                        i.Node.IsStage))];

    private HashSet<GraphLink> Links { get; } = [.. links];

    public bool Matches(QueryTreeShape other) => Boxes.SetEquals(other.Boxes) && Links.SetEquals(other.Links);

    private readonly record struct Box(long Id,
                                       long Parent,
                                       int Row,
                                       bool IsOwned,
                                       bool IsRight,
                                       int RowCount,
                                       bool IsCollapsed,
                                       bool IsStage);
}
