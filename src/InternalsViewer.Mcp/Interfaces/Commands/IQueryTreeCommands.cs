using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;

namespace InternalsViewer.Mcp.Interfaces.Commands;

public interface IQueryTreeCommands
{
    Task OpenTreeAsync(McpQueryTreeMode mode, bool isActivating);

    Task<Guid> ShowTreeIndicatorAsync(McpQueryTreeMode mode, McpQueryTreeIndicatorRequest request);

    Task<McpIndicatorResult?> WaitForTreeIndicatorAsync(Guid id, TimeSpan timeout);

    Task<bool> ClearTreeIndicatorAsync();
}
