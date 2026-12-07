namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeLabelCell(QueryTreeRow Row, int Column)
{
    public bool IsInner => Column == Row.Depth - 1;

    public string Text => QueryTreeRowLabel.GetText(Row, Column);

    public Action? Open => IsInner ? Row.ToggleList ?? Row.LabelOpen : GetOuterLabel().Open;

    public Action? OpenTab => IsInner ? Row.OpenLabelTab : GetOuterLabel().OpenTab;

    public QueryTreeFieldMenu? FieldMenu => IsInner ? Row.FieldMenu : GetOuterLabel().FieldMenu;

    private QueryTreeOuterLabel GetOuterLabel() => QueryTreeRowLabel.GetOuterLabel(Row, Column);
}
