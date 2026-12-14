using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;

namespace InternalsViewer.Mcp.Interfaces.Commands;

public interface IQueryTreeCommands
{
    Task OpenTreeAsync(McpQueryTreeMode mode, bool isActivating);

    Task<Guid> ShowTreeIndicatorAsync(McpQueryTreeMode mode, McpQueryTreeIndicatorRequest request);

    Task<McpIndicatorResult?> WaitForTreeIndicatorAsync(Guid id, TimeSpan timeout);

    Task<bool> ClearTreeIndicatorAsync();

    Task ToggleTreeAsync(McpQueryTreeMode mode, McpQueryTreeToggle toggle, long node, int row);

    Task SetTreeExpandedAsync(McpQueryTreeMode mode, long? node, bool isExpanded);

    Task<List<McpQueryTreeFieldChoice>> GetTreeFieldsAsync(McpQueryTreeMode mode, long node, int row);

    Task SetTreeFieldAsync(McpQueryTreeMode mode, long node, int row, List<string> path, bool isVisible);

    Task ResetTreeFieldsAsync(McpQueryTreeMode mode, long node, int row);

    Task<bool> StepTreeAsync(McpQueryTreeStep step, bool isNext, long? node, int row);
}
