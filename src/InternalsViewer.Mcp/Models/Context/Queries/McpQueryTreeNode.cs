namespace InternalsViewer.Mcp.Models.Context.Queries;

public sealed record McpQueryTreeNode(long Id, string Name, string Detail)
{
    public string? Operator { get; init; }

    public bool IsStage { get; init; }

    public long? Container { get; init; }

    public bool IsCollapsed { get; init; }

    public bool IsContainerCollapsed { get; init; }

    public bool IsSummary { get; init; }

    public bool IsAbsent { get; init; }

    public bool IsBreakpoint { get; init; }

    public bool IsNew { get; init; }

    public bool IsData { get; init; }

    public bool IsValueHidden { get; init; }

    public bool CanCollapse { get; init; }

    public bool CanExpandAll { get; init; }

    public bool CanCollapseContainer { get; init; }

    public bool HasDetail { get; init; }

    public bool HasFields { get; init; }

    public List<string> Badges { get; init; } = [];

    public List<McpQueryTreeRow> Rows { get; init; } = [];
}
