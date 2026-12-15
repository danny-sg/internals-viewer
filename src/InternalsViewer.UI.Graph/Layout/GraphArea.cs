namespace InternalsViewer.UI.Graph.Layout;

internal readonly record struct GraphArea(double Left, double Top, double Right, double Bottom)
{
    public static GraphArea FromSize(double x, double y, double width, double height) => new(x, y, x + width, y + height);

    public bool Intersects(GraphArea other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    public bool IsTouching(GraphArea other)
        => Left <= other.Right + GraphGeometry.Tolerance
           && other.Left <= Right + GraphGeometry.Tolerance
           && Top <= other.Bottom + GraphGeometry.Tolerance
           && other.Top <= Bottom + GraphGeometry.Tolerance;

    public bool Contains(double x, double y) => x > Left && x < Right && y > Top && y < Bottom;

    public bool Covers(double x1, double y1, double x2, double y2)
        => Math.Min(x1, x2) >= Left && Math.Max(x1, x2) <= Right && Math.Min(y1, y2) >= Top && Math.Max(y1, y2) <= Bottom;

    public GraphArea Intersect(GraphArea other)
        => new(Math.Max(Left, other.Left), Math.Max(Top, other.Top), Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
}
