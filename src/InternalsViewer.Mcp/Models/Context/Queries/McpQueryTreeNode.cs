namespace InternalsViewer.Mcp.Models.Context.Queries;

public sealed record McpQueryTreeNode(long Id, string Name, string Detail)
{
    public string? Operator { get; init; }

    public long? Container { get; init; }

    public long? Panel { get; init; }

    public bool IsStage { get; init; }

    public bool IsCollapsed { get; init; }

    public bool IsNew { get; init; }

    public bool IsData { get; init; }

    public bool IsValueHidden { get; init; }

    public List<McpQueryTreeRow> Rows { get; init; } = [];
}
