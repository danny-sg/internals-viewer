using Windows.UI;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeActivitySpan(double Start, double End, Color? Colour);
