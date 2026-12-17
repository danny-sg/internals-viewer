using System.Collections.ObjectModel;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Spans.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.ExecutionTrace;
using InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;
using Windows.UI;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query.Trace.ExecutionTrace;

public class ExecutionTraceCallStackTests
{
    private const uint Worker = 10;

    private const uint Parallel = 20;

    private const int Unnamed = 0;

    private static readonly Color Red = new() { A = 255, R = 200 };

    private static readonly Color Blue = new() { A = 255, B = 200 };

    private static readonly TraceSpan Outer = Span(1, 10, 90);

    private static readonly TraceSpan Inner = Span(2, 20, 40);

    private static readonly TraceSpan NextInner = Span(2, 50, 70);

    private static readonly TraceSpan Leaf = Span(3, 25, 30);

    [Fact]
    public void Calls_Show_Outermost_First_With_A_Separator_Before_Every_Call_But_The_First()
    {
        var threads = Apply([Stack(Worker, Outer, Inner, Leaf)]);

        (string, Color, bool)[] expected = [("Outer::Run", Red, false), ("Inner::GetRow", Blue, true), ("Leaf::Read", Red, true)];

        Assert.Equal(expected, threads.Single().Calls.Select(c => (c.Name, c.Colour, c.HasSeparator)));
    }

    [Fact]
    public void Going_Deeper_Keeps_The_Calls_Already_Shown()
    {
        var threads = Apply([Stack(Worker, Outer, Inner)]);

        var thread = threads.Single();

        var shown = thread.Calls.ToList();

        ExecutionTraceCallStack.Apply(threads, [Stack(Worker, Outer, Inner, Leaf)], GetCall);

        Assert.Equal((true, true, true, "Leaf::Read"),
                     (ReferenceEquals(thread, threads.Single()),
                      ReferenceEquals(shown[0], thread.Calls[0]),
                      ReferenceEquals(shown[1], thread.Calls[1]),
                      thread.Calls[2].Name));
    }

    [Fact]
    public void Returning_Removes_The_Calls_Below_The_Caller()
    {
        var threads = Apply([Stack(Worker, Outer, Inner, Leaf)]);

        ExecutionTraceCallStack.Apply(threads, [Stack(Worker, Outer)], GetCall);

        Assert.Equal(["Outer::Run"], threads.Single().Calls.Select(c => c.Name));
    }

    [Fact]
    public void A_Later_Call_Of_The_Same_Function_Replaces_The_Earlier_One()
    {
        var threads = Apply([Stack(Worker, Outer, Inner, Leaf)]);

        ExecutionTraceCallStack.Apply(threads, [Stack(Worker, Outer, NextInner)], GetCall);

        Assert.Equal([Outer, NextInner], threads.Single().Calls.Select(c => c.Span));
    }

    [Fact]
    public void Each_Thread_With_Calls_Has_Its_Own_Stack_In_The_Order_Given()
    {
        var threads = Apply([Stack(Parallel, Outer)]);

        var parallel = threads.Single();

        ExecutionTraceCallStack.Apply(threads, [Stack(Worker, Outer, Inner), Stack(Parallel, Outer)], GetCall);

        Assert.Equal((2, Worker, Parallel, true),
                     (threads.Count, threads[0].ThreadId, threads[1].ThreadId, ReferenceEquals(parallel, threads[1])));
    }

    [Fact]
    public void A_Thread_No_Longer_In_A_Call_Is_Removed()
    {
        var threads = Apply([Stack(Worker, Outer), Stack(Parallel, Outer)]);

        ExecutionTraceCallStack.Apply(threads, [Stack(Parallel, Outer, Inner)], GetCall);

        Assert.Equal([Parallel], threads.Select(t => t.ThreadId));
    }

    [Fact]
    public void A_Call_With_No_Name_Is_Left_Out_And_The_Next_Call_Starts_The_Stack()
    {
        var threads = Apply([Stack(Worker, Span(Unnamed, 5, 95), Outer)]);

        (string, bool)[] expected = [("Outer::Run", false)];

        Assert.Equal(expected, threads.Single().Calls.Select(c => (c.Name, c.HasSeparator)));
    }

    [Fact]
    public void A_Thread_With_No_Named_Calls_Is_Left_Out()
        => Assert.Empty(Apply([Stack(Worker, Span(Unnamed, 5, 95))]));

    private static ObservableCollection<ExecutionTraceStackThread> Apply(TraceThreadStack[] stacks)
    {
        var threads = new ObservableCollection<ExecutionTraceStackThread>();

        ExecutionTraceCallStack.Apply(threads, stacks, GetCall);

        return threads;
    }

    private static (string Name, Color Colour)? GetCall(int replayNodeIndex)
        => replayNodeIndex switch
        {
            1 => ("Outer::Run", Red),
            2 => ("Inner::GetRow", Blue),
            3 => ("Leaf::Read", Red),
            _ => null
        };

    private static TraceThreadStack Stack(uint threadId, params TraceSpan[] calls) => new(threadId, calls);

    private static TraceSpan Span(int replayNodeIndex, ulong from, ulong to)
        => new(Point(from), Point(to), replayNodeIndex, 0, TraceSpanFlags.Returned);

    private static TracePoint Point(ulong sequence) => new(new TracePosition(sequence, 0), sequence);
}
