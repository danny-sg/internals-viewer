namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeLabelCell(QueryTreeRow Row, int Column)
{
    public bool IsInner => Column == Row.Depth - 1;

    public bool IsLevel => !IsInner || Row.LabelNode is not null;

    public long? Node => IsInner ? Row.LabelNode : GetOuterLabel().Node;

    public Action? Open => IsInner ? Row.ToggleList ?? Row.LabelOpen : GetOuterLabel().Open;

    public Action? OpenTab => IsInner ? Row.OpenLabelTab : GetOuterLabel().OpenTab;

    public QueryTreeFieldMenu? FieldMenu => !IsInner ? GetOuterLabel().FieldMenu : IsLevel ? Row.LabelFieldMenu : Row.FieldMenu;

    public QueryTreeSelection? Selection => Node is { } node ? new QueryTreeSelection(node, null, false) : null;

    private QueryTreeOuterLabel GetOuterLabel() => QueryTreeRowLabel.GetOuterLabel(Row, Column);
}
