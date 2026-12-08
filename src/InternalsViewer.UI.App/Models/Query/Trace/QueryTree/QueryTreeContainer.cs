using Windows.UI;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeContainer(long Node,
                                                 double X,
                                                 double Y,
                                                 double Width,
                                                 double Height,
                                                 string? Operator,
                                                 string? OperatorIcon,
                                                 Action? ExpandAll,
                                                 Action? CollapseAll,
                                                 Action? Toggle = null,
                                                 bool IsCollapsed = false,
                                                 bool IsPanel = false,
                                                 Color? Colour = null,
                                                 Action? OpenTab = null,
                                                 bool IsInTab = false,
                                                 QueryTreeBadge? Badge = null,
                                                 QueryTreeWatch? Watch = null);
