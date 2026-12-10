namespace InternalsViewer.Mcp.Models.Definitions;

public sealed record McpLocalDefinition(string Path, List<string> Lines, string? Error);
