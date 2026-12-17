namespace InternalsViewer.Mcp.Models.Context.Queries;

public sealed record McpQueryTreeRow(string Name, string Detail)
{
    public string Index { get; init; } = string.Empty;

    public string Label { get; init; } = string.Empty;

    public List<string> OuterLabels { get; init; } = [];

    public int Depth { get; init; }

    public List<string> Cells { get; init; } = [];

    public List<string> Headings { get; init; } = [];

    public int? Offset { get; init; }

    public string? CurrentCall { get; init; }

    public string? CurrentCallReturn { get; init; }

    public bool IsData { get; init; }

    public bool IsValue { get; init; }

    public bool IsNameOnly { get; init; }

    public bool IsCurrent { get; init; }

    public bool IsNew { get; init; }

    public bool IsOutput { get; init; }

    public bool IsCollapsed { get; init; }

    public bool IsListCollapsed { get; init; }

    public bool IsBreakpoint { get; init; }

    public bool CanCollapse { get; init; }

    public bool CanCollapseList { get; init; }

    public bool CanStep { get; init; }

    public bool HasFields { get; init; }
}
