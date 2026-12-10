using System.Collections.Generic;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeWatch(bool IsBreakpoint, bool IsChanged, Action ToggleBreakpoint)
{
    public List<TraceTreeWatch> Watches { get; init; } = [];

    public TraceTreeFrameWatch? Frame { get; init; }

    public Action? StepNext { get; init; }

    public Action? StepPrevious { get; init; }

    public bool IsFlashed { get; init; }
}
