namespace InternalsViewer.Mcp.Models.Context.Queries;

public sealed record McpQueryTreeEdge(long Source, int Row, long Target, string? Label)
{
    public int TargetRow { get; init; } = -1;

    public bool IsFill { get; init; }
}
