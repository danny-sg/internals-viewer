using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Indicator;

public sealed class TraceIndicatorState<TTarget>
{
    private const int HistoryCount = 16;

    public event EventHandler<TraceIndicatorStep<TTarget>>? StepChanged;

    public event EventHandler<TraceIndicatorClose>? Closed;

    public TraceIndicator<TTarget>? Indicator => Open?.Indicator;

    public int Step => Open?.Step ?? 0;

    public TraceIndicatorStep<TTarget>? CurrentStep => Open is { } open ? open.Indicator.Steps[open.Step] : null;

    private OpenIndicator? Open { get; set; }

    private List<(Guid Id, TraceIndicatorResult Result)> History { get; } = [];

    public void Show(TraceIndicator<TTarget> indicator)
    {
        Close(TraceIndicatorClose.Replaced);

        if (indicator.Steps.Length == 0)
        {
            return;
        }

        Open = new OpenIndicator(indicator);

        StepChanged?.Invoke(this, indicator.Steps[0]);
    }

    public bool Close(TraceIndicatorClose reason)
    {
        if (Open is not { } open)
        {
            return false;
        }

        Open = null;

        var result = new TraceIndicatorResult(reason, open.Step, open.Indicator.Steps.Length);

        History.Add((open.Indicator.Id, result));

        if (History.Count > HistoryCount)
        {
            History.RemoveAt(0);
        }

        open.Closed.TrySetResult(result);

        Closed?.Invoke(this, reason);

        return true;
    }

    public void Next()
    {
        if (Open is not { } open)
        {
            return;
        }

        if (open.Step >= open.Indicator.Steps.Length - 1)
        {
            Close(TraceIndicatorClose.Next);

            return;
        }

        open.Step++;

        StepChanged?.Invoke(this, open.Indicator.Steps[open.Step]);
    }

    public void Previous()
    {
        if (Open is not { Step: > 0 } open)
        {
            return;
        }

        open.Step--;

        StepChanged?.Invoke(this, open.Indicator.Steps[open.Step]);
    }

    public Task<TraceIndicatorResult>? GetClose(Guid id)
    {
        if (Open is { } open && open.Indicator.Id == id)
        {
#pragma warning disable VSTHRD003
            return open.Closed.Task;
#pragma warning restore VSTHRD003
        }

        foreach (var (closedId, result) in History)
        {
            if (closedId == id)
            {
                return Task.FromResult(result);
            }
        }

        return null;
    }

    private sealed class OpenIndicator(TraceIndicator<TTarget> indicator)
    {
        public TraceIndicator<TTarget> Indicator { get; } = indicator;

        public TaskCompletionSource<TraceIndicatorResult> Closed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Step { get; set; }
    }
}
