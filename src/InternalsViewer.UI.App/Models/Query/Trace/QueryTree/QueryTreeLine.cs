namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeLine(double X1, double Y1, double X2, double Y2, bool IsNew, bool IsDotted = false);
