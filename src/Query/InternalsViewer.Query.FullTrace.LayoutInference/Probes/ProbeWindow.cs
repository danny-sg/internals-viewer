namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal readonly record struct ProbeWindow(TracePosition From, TracePosition To)
{
    public static ProbeWindow Whole { get; } = new(new TracePosition(0, 0), TracePosition.Unknown);

    public bool IsWhole => this == Whole;

    public bool Contains(TracePosition position) => position >= From && position <= To;
}
