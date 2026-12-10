namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeCell(string Text, bool IsAddress = false, Action? Open = null, bool IsId = false)
{
    public int MaximumLength { get; init; }

    public double MinimumWidth { get; init; }

    public QueryTreeWatch? Watch { get; init; }
}
