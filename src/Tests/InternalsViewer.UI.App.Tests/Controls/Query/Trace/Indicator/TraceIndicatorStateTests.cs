using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;

namespace InternalsViewer.UI.App.Tests.Controls.Query.Trace.Indicator;

public class TraceIndicatorStateTests
{
    [Fact]
    public void Showing_An_Indicator_Shows_Its_First_Step()
    {
        var state = new TraceIndicatorState<int>();

        var shown = new List<string>();

        state.StepChanged += (_, s) => shown.Add(s.Comment);

        state.Show(GetIndicator("One", "Two"));

        Assert.Equal(["One"], shown);
        Assert.Equal("One", state.CurrentStep?.Comment);
    }

    [Fact]
    public async Task Next_Moves_Through_The_Steps_And_Closes_After_The_Last()
    {
        var state = new TraceIndicatorState<int>();

        var indicator = GetIndicator("One", "Two");

        state.Show(indicator);

        state.Next();

        Assert.Equal(1, state.Step);

        state.Next();

        Assert.Null(state.Indicator);
        Assert.Equal(new TraceIndicatorResult(TraceIndicatorClose.Next, 1, 2), await state.GetClose(indicator.Id)!);
    }

    [Fact]
    public void Previous_Goes_Back_A_Step_And_Stops_At_The_First()
    {
        var state = new TraceIndicatorState<int>();

        state.Show(GetIndicator("One", "Two"));

        state.Next();

        state.Previous();

        state.Previous();

        Assert.Equal(0, state.Step);
        Assert.Equal("One", state.CurrentStep?.Comment);
    }

    [Fact]
    public async Task A_New_Indicator_Replaces_The_Open_One()
    {
        var state = new TraceIndicatorState<int>();

        var first = GetIndicator("One");

        state.Show(first);

        var closing = state.GetClose(first.Id)!;

        state.Show(GetIndicator("Two"));

        Assert.Equal(TraceIndicatorClose.Replaced, (await closing).Reason);
        Assert.Equal("Two", state.CurrentStep?.Comment);
    }

    [Fact]
    public void Closing_Says_Why_And_Forgets_The_Open_Indicator()
    {
        var state = new TraceIndicatorState<int>();

        var reasons = new List<TraceIndicatorClose>();

        state.Closed += (_, r) => reasons.Add(r);

        state.Show(GetIndicator("One"));

        Assert.True(state.Close(TraceIndicatorClose.Stopped));
        Assert.False(state.Close(TraceIndicatorClose.Cleared));
        Assert.Equal([TraceIndicatorClose.Stopped], reasons);
    }

    [Fact]
    public void An_Unknown_Indicator_Has_No_Close()
        => Assert.Null(new TraceIndicatorState<int>().GetClose(Guid.NewGuid()));

    private static TraceIndicator<int> GetIndicator(params string[] comments)
        => new(Guid.NewGuid(), [.. comments.Select((c, i) => new TraceIndicatorStep<int>([i], c, i < comments.Length - 1))]);
}
