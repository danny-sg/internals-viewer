namespace InternalsViewer.Query.Results;

public sealed class QueryResultSet
{
    public List<ResultColumn> Columns { get; init; } = [];

    public List<ResultRow<long>> Rows { get; init; } = [];

    public IResultRowSource? Source { get; init; }
}
