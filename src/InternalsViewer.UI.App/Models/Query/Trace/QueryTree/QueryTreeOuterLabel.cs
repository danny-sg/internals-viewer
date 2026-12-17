namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeOuterLabel(string text)
{
    public string Text { get; } = text;

    public long? Node { get; init; }

    public Action? Open { get; init; }

    public QueryTreeFieldMenu? FieldMenu { get; init; }

    public Action? OpenTab { get; set; }

    public QueryTreeRowField? Field { get; init; }

    public Action? ToggleList { get; init; }

    public bool IsListCollapsed { get; init; }
}
