namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeLabelCell(QueryTreeRow Row, int Column)
{
    public bool IsInner => Column == Row.Depth - 1;

    public bool IsLevel => !IsInner || Row.LabelNode is not null;

    public long? Node => IsInner ? Row.LabelNode : GetOuterLabel().Node;

    public Action? Open => QueryTreeRowLabel.GetToggleList(Row, Column) ?? (IsInner ? Row.LabelOpen : GetOuterLabel().Open);

    public Action? OpenTab => IsInner ? Row.OpenLabelTab : GetOuterLabel().OpenTab;

    public QueryTreeFieldMenu? FieldMenu => !IsInner ? GetOuterLabel().FieldMenu : IsLevel ? Row.LabelFieldMenu : Row.FieldMenu;

    public QueryTreeSelection? Selection => Node is { } node ? new QueryTreeSelection(node, null, false) : GetFieldSelection();

    private QueryTreeOuterLabel GetOuterLabel() => QueryTreeRowLabel.GetOuterLabel(Row, Column);

    private QueryTreeSelection? GetFieldSelection()
    {
        if (IsInner || GetOuterLabel().Field is not { } field)
        {
            return null;
        }

        return new QueryTreeSelection(field.Owner, field, false);
    }
}
