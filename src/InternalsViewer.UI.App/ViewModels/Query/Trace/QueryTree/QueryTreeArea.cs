namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal readonly record struct QueryTreeArea(double Left, double Top, double Right, double Bottom)
{
    public static QueryTreeArea FromSize(double x, double y, double width, double height) => new(x, y, x + width, y + height);

    public bool Intersects(QueryTreeArea other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    public bool IsTouching(QueryTreeArea other)
        => Left <= other.Right + QueryTreeGeometry.Tolerance
           && other.Left <= Right + QueryTreeGeometry.Tolerance
           && Top <= other.Bottom + QueryTreeGeometry.Tolerance
           && other.Top <= Bottom + QueryTreeGeometry.Tolerance;

    public bool Contains(double x, double y) => x > Left && x < Right && y > Top && y < Bottom;

    public bool Covers(double x1, double y1, double x2, double y2)
        => Math.Min(x1, x2) >= Left && Math.Max(x1, x2) <= Right && Math.Min(y1, y2) >= Top && Math.Max(y1, y2) <= Bottom;

    public QueryTreeArea Intersect(QueryTreeArea other)
        => new(Math.Max(Left, other.Left), Math.Max(Top, other.Top), Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
}
