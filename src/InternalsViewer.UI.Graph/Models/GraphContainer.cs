namespace InternalsViewer.UI.Graph.Models;

public readonly record struct GraphContainer(long Node,
                                             double X,
                                             double Y,
                                             double Width,
                                             double Height,
                                             long? Header = null,
                                             bool IsRootMember = false,
                                             bool IsCollapsed = false,
                                             bool IsPanel = false,
                                             double? HeaderWidth = null,
                                             bool IsSubHeader = false)
{
    public bool HasHeader => Header is not null;

    public double HeaderTop => IsSubHeader ? Y + GraphNode.ContainerHeaderHeight : Y;

    public double HeaderHeight => IsHeaderVertical ? Height - GraphNode.ContainerHeaderHeight : GraphNode.ContainerHeaderHeight;

    public double HeaderRight => X + (HeaderWidth ?? Width);

    public bool IsHeaderVertical => IsSubHeader && IsCollapsed;
}
