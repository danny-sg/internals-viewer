namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeHop(double Left, double Right, double Y)
{
    public const double Radius = 4;

    public const double Lead = 2 * Radius;
}
