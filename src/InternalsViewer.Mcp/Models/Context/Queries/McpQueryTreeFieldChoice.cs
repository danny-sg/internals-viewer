namespace InternalsViewer.Mcp.Models.Context.Queries;

public sealed record McpQueryTreeFieldChoice(string Name, bool IsVisible, bool IsDefault)
{
    public List<McpQueryTreeFieldChoice> Choices { get; init; } = [];
}
