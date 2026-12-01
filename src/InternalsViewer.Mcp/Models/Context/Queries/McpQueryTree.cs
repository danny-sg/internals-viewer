using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree;

namespace InternalsViewer.Mcp.Models.Context.Queries;

public sealed record McpQueryTree
{
    public McpQueryTreeMode Mode { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string PathName { get; init; } = string.Empty;

    public string? Root { get; init; }

    public string EmptyText { get; init; } = string.Empty;

    public bool IsVisible { get; init; }

    public bool IsLoading { get; init; }

    public TracePosition? Position { get; init; }

    public TraceCompileTree? Tree { get; init; }

    public List<McpQueryTreeNode> Nodes { get; init; } = [];

    public List<McpQueryTreeEdge> Branches { get; init; } = [];

    public List<McpQueryTreeEdge> Links { get; init; } = [];

    public McpIndicator? Indicator { get; init; }
}
