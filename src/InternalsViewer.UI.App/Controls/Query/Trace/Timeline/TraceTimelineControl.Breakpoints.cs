using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Timeline.Enums;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Timeline;

public sealed partial class TraceTimelineControl
{
    private const float BreakpointWidth = 1;

    private const string BreakpointsName = "Breakpoints";

    private TracePoint[]? Breakpoints { get; set; }

    private (TracePoint[] Points, TraceTimelineAxis Axis, double[] Values)? BreakpointMarks { get; set; }

    public void ShowBreakpoints(TracePoint[]? points)
    {
        if (ReferenceEquals(points, Breakpoints))
        {
            return;
        }

        Breakpoints = points;

        RulerChanged?.Invoke();
    }

    private double[]? GetBreakpointValues()
    {
        if (Breakpoints is not { Length: > 0 } points)
        {
            return null;
        }

        if (BreakpointMarks is { } cached && ReferenceEquals(cached.Points, points) && cached.Axis == _axis)
        {
            return cached.Values;
        }

        var values = new double[points.Length];

        for (var index = 0; index < points.Length; index++)
        {
            values[index] = TraceScale.GetValue(points[index], _axis);
        }

        Array.Sort(values);

        BreakpointMarks = (points, _axis, values);

        return values;
    }
}
