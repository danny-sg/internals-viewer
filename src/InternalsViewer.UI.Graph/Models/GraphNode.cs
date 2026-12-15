namespace InternalsViewer.UI.Graph.Models;

public sealed class GraphNode
{
    public const double HeaderHeight = 22;

    public const double RowHeight = 20;

    public const double ContainerHeaderHeight = 28;

    public required long Id { get; init; }

    public string? Name { get; init; }

    public List<GraphRow> Rows { get; init; } = [];

    public double X { get; set; }

    public double Y { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }

    public double TitleTop { get; init; }

    public double RowsTop => TitleTop + HeaderHeight;

    public long? Container { get; init; }

    public long? Panel { get; init; }

    public string? Align { get; init; }

    public bool HasContainerHeader { get; init; }

    public bool IsContainerCollapsed { get; init; }

    public bool IsPinned { get; init; }

    internal GraphNode Copy()
        => new()
        {
            Id = Id,
            Name = Name,
            Rows = Rows,
            X = X,
            Y = Y,
            Width = Width,
            Height = Height,
            TitleTop = TitleTop,
            Container = Container,
            Panel = Panel,
            Align = Align,
            HasContainerHeader = HasContainerHeader,
            IsContainerCollapsed = IsContainerCollapsed,
            IsPinned = IsPinned
        };
}
