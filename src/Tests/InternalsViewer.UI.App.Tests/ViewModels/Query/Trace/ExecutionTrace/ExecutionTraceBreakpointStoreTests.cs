using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.ExecutionTrace;

public class ExecutionTraceBreakpointStoreTests
{
    private static readonly TraceCompileBreakpoint Slot = new("HeapRowObject", 0, "Slot", -1);

    private static readonly TraceCompileBreakpoint Record = new("HeapRowObject", 0, "Record", -1);

    [Fact]
    public void Hits_Found_Before_The_Breakpoints_Changed_Are_Not_Shown()
    {
        var breakpoints = new ExecutionTraceBreakpointStore();

        breakpoints.Toggle(Slot, () => [], null);

        var found = breakpoints.Version;

        breakpoints.Toggle(Record, () => [], null);

        breakpoints.SetHits([Hit(10)], found);

        var stale = breakpoints.Points.Length;

        breakpoints.SetHits([Hit(10), Hit(20)], breakpoints.Version);

        Assert.Equal((0, "10,20"), (stale, string.Join(",", breakpoints.Points.Select(p => p.Instructions))));
    }

    [Fact]
    public void Removing_The_Last_Breakpoint_Takes_Its_Hits_Off_The_Timeline()
    {
        var breakpoints = new ExecutionTraceBreakpointStore();

        breakpoints.Toggle(Slot, () => [], null);

        breakpoints.SetHits([Hit(10)], breakpoints.Version);

        breakpoints.Toggle(Slot, () => [], null);

        Assert.Equal((0, 0, 0), (breakpoints.Count, breakpoints.Hits.Length, breakpoints.Points.Length));
    }

    [Fact]
    public void Clearing_The_Breakpoints_Takes_Every_Hit_Off_The_Timeline()
    {
        var breakpoints = new ExecutionTraceBreakpointStore();

        breakpoints.Toggle(Slot, () => [], null);

        breakpoints.Toggle(Record, () => [], null);

        breakpoints.SetHits([Hit(10), Hit(20)], breakpoints.Version);

        breakpoints.Clear();

        Assert.Equal((0, 0), (breakpoints.Count, breakpoints.Points.Length));
    }

    private static TraceCompileWatchHit Hit(ulong sequence) => new(new TracePoint(new TracePosition(sequence, 0), sequence), (int)sequence);
}
