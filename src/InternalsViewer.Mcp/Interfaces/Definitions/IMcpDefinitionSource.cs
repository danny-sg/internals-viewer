using InternalsViewer.Mcp.Models.Definitions;

namespace InternalsViewer.Mcp.Interfaces.Definitions;

public interface IMcpDefinitionSource
{
    McpLocalDefinition GetLocalTreeDefinition();
}
