using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal readonly record struct QueryTreeLayoutItem(QueryTreeNode Node,
                                                    long Parent,
                                                    int Row = -1,
                                                    bool IsOwned = false,
                                                    bool IsRight = false,
                                                    QueryTreeBoxPosition BoxPosition = QueryTreeBoxPosition.Bottom);
