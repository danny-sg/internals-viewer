using System;
using System.Threading.Tasks;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;

namespace InternalsViewer.UI.App.Services.Mcp;

public static class McpIndicatorHelper
{
    public static McpIndicator? GetIndicator<TTarget>(TraceIndicator<TTarget>? indicator, int step)
    {
        if (indicator is null)
        {
            return null;
        }

        var shown = indicator.Steps[step];

        return new McpIndicator(indicator.Id, shown.Comment, shown.Targets.Length, shown.HasNext, step, indicator.Steps.Length);
    }

    public static async Task<McpIndicatorResult?> WaitAsync(Task<TraceIndicatorResult> closed, TimeSpan timeout)
    {
        try
        {
            var result = await closed.WaitAsync(timeout);

            return new McpIndicatorResult(GetClose(result.Reason), result.Step, result.Steps);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    private static McpIndicatorClose GetClose(TraceIndicatorClose close) => close switch
    {
        TraceIndicatorClose.Next => McpIndicatorClose.Next,
        TraceIndicatorClose.Stopped => McpIndicatorClose.Stopped,
        TraceIndicatorClose.Replaced => McpIndicatorClose.Replaced,
        TraceIndicatorClose.Cleared => McpIndicatorClose.Cleared,
        _ => McpIndicatorClose.Gone
    };
}
