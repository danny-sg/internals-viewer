namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeActivity(QueryTreeActivitySpan[] spans, QueryTreeActivityMark[] marks)
{
    public static QueryTreeActivity Empty { get; } = new([], []);

    public QueryTreeActivitySpan[] Spans { get; } = spans;

    public QueryTreeActivityMark[] Marks { get; } = marks;
}
