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
                                                 QueryTreeWatch? Watch = null,
                                                 double? HeaderWidth = null,
                                                 bool IsSubHeader = false)
{
    public double HeaderTop => IsSubHeader ? Y + QueryTreeNode.OperatorHeight : Y;

    public double HeaderHeight => IsHeaderVertical ? Height - QueryTreeNode.OperatorHeight : QueryTreeNode.OperatorHeight;

    public double HeaderRight => X + (HeaderWidth ?? Width);

    public bool IsHeaderVertical => IsSubHeader && IsCollapsed;
}
