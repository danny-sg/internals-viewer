using InternalsViewer.Mcp.Interfaces.Commands;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;

namespace InternalsViewer.Mcp.Tests.Documents;

internal sealed class RecordingTree : IQueryTreeCommands
{
    public (McpQueryTreeMode Mode, bool IsActivating)? Opened { get; private set; }

    public (McpQueryTreeMode Mode, McpQueryTreeIndicatorRequest Request)? Indicated { get; private set; }

    public McpIndicatorResult? Close { get; init; }

    public bool HasIndicator { get; init; }

    public (Guid Id, TimeSpan Timeout)? Waited { get; private set; }

    public (McpQueryTreeMode Mode, McpQueryTreeToggle Toggle, long Node, int Row)? Toggled { get; private set; }

    public (McpQueryTreeMode Mode, long? Node, bool IsExpanded)? Expanded { get; private set; }

    public List<McpQueryTreeFieldChoice> Choices { get; set; } = [];

    public List<(long Node, int Row, List<string> Path, bool IsVisible)> FieldChanges { get; } = [];

    public (long Node, int Row)? FieldsReset { get; private set; }

    public (McpQueryTreeStep Step, bool IsNext, long? Node, int Row)? Stepped { get; private set; }

    public bool IsMoved { get; init; } = true;

    public List<McpQueryTree>? Trees { get; init; }

    public McpQueryTree? AfterStep { get; init; }

    public Task OpenTreeAsync(McpQueryTreeMode mode, bool isActivating)
    {
        Opened = (mode, isActivating);

        return Task.CompletedTask;
    }

    public Task<Guid> ShowTreeIndicatorAsync(McpQueryTreeMode mode, McpQueryTreeIndicatorRequest request)
    {
        Indicated = (mode, request);

        return Task.FromResult(Guid.NewGuid());
    }

    public Task<McpIndicatorResult?> WaitForTreeIndicatorAsync(Guid id, TimeSpan timeout)
    {
        Waited = (id, timeout);

        return Task.FromResult(Close);
    }

    public Task<bool> ClearTreeIndicatorAsync() => Task.FromResult(HasIndicator);

    public Task ToggleTreeAsync(McpQueryTreeMode mode, McpQueryTreeToggle toggle, long node, int row)
    {
        Toggled = (mode, toggle, node, row);

        return Task.CompletedTask;
    }

    public Task SetTreeExpandedAsync(McpQueryTreeMode mode, long? node, bool isExpanded)
    {
        Expanded = (mode, node, isExpanded);

        return Task.CompletedTask;
    }

    public Task<List<McpQueryTreeFieldChoice>> GetTreeFieldsAsync(McpQueryTreeMode mode, long node, int row)
        => Task.FromResult(Choices);

    public Task SetTreeFieldAsync(McpQueryTreeMode mode, long node, int row, List<string> path, bool isVisible)
    {
        FieldChanges.Add((node, row, path, isVisible));

        Choices = SetVisible(Choices, path, isVisible);

        return Task.CompletedTask;
    }

    public Task ResetTreeFieldsAsync(McpQueryTreeMode mode, long node, int row)
    {
        FieldsReset = (node, row);

        return Task.CompletedTask;
    }

    public Task<bool> StepTreeAsync(McpQueryTreeStep step, bool isNext, long? node, int row)
    {
        Stepped = (step, isNext, node, row);

        if (IsMoved && Trees is not null && AfterStep is not null)
        {
            Trees[0] = AfterStep;
        }

        return Task.FromResult(IsMoved);
    }

    private static List<McpQueryTreeFieldChoice> SetVisible(List<McpQueryTreeFieldChoice> choices, List<string> path, bool isVisible)
        => [.. choices.Select(c => c.Name != path[0]
                                      ? c
                                      : path.Count == 1
                                          ? c with { IsVisible = isVisible }
                                          : c with { Choices = SetVisible(c.Choices, path[1..], isVisible) })];
}
