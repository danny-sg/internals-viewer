namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public readonly record struct CompilationTreeHop(double Left, double Right, double Y)
{
    public const double Radius = 4;

    public const double Lead = 2 * Radius;
}
