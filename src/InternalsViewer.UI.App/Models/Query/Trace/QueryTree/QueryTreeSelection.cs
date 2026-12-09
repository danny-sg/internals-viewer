namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public readonly record struct QueryTreeSelection(long Node, QueryTreeRowField? Field, bool IsContainer);
