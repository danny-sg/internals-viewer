using InternalsViewer.Mcp.Interfaces.Definitions;
using InternalsViewer.Mcp.Models.Definitions;
using InternalsViewer.UI.App.Services.Query.Trace;

namespace InternalsViewer.UI.App.Services.Mcp;

public sealed class McpDefinitionSource(TreeDefinitionStore store) : IMcpDefinitionSource
{
    private TreeDefinitionStore Store { get; } = store;

    public McpLocalDefinition GetLocalTreeDefinition() => new(Store.GetPhysicalPath(), [.. Store.Lines], Store.Error);
}
