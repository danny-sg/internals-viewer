using System.Collections.Generic;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeWatch(bool IsBreakpoint, bool IsChanged, Action ToggleBreakpoint)
{
    public List<TraceTreeWatch> Watches { get; init; } = [];

    public TraceTreeFrameWatch? Frame { get; init; }

    public Func<TracePoint?>? StepNext { get; init; }

    public Func<TracePoint?>? StepPrevious { get; init; }

    public bool IsFlashed { get; init; }

    public TraceTreeRecordWatch? Record { get; init; }

    public bool IsRecord => Record is not null;

    public bool IsBreakable { get; init; } = true;
}
