using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal readonly record struct QueryTreeLayoutItem(QueryTreeNode Node,
                                                    long Parent,
                                                    int Row = -1,
                                                    bool IsOwned = false,
                                                    bool IsRight = false,
                                                    GraphBoxPosition BoxPosition = GraphBoxPosition.Bottom);
