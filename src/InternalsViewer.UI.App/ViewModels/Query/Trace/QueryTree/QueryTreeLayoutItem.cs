using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal readonly record struct QueryTreeLayoutItem(QueryTreeNode Node,
                                                    long Parent,
                                                    bool IsNewLink,
                                                    int Row = -1,
                                                    bool IsOwned = false,
                                                    bool IsWrapped = false,
                                                    bool IsRight = false);
