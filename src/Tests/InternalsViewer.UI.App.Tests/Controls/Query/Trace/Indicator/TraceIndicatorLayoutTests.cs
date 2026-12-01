using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using SkiaSharp;

namespace InternalsViewer.UI.App.Tests.Controls.Query.Trace.Indicator;

public class TraceIndicatorLayoutTests
{
    private static readonly SKRect Area = new(0, 100, 800, 500);

    [Fact]
    public void The_Callout_Goes_Above_The_Targets_When_There_Is_Room()
    {
        SKRect[] targets = [GetCall(300, 400), GetCall(500, 300)];

        var (callout, isAbove) = TraceIndicatorLayout.Place(new SKSize(200, 60), targets, Area, 8, 28);

        Assert.True(isAbove);
        Assert.Equal(300 - 28 - 60, callout.Top);
        Assert.Equal(400 - 100, callout.Left);
    }

    [Fact]
    public void The_Callout_Goes_Below_Targets_Near_The_Top()
    {
        var (callout, isAbove) = TraceIndicatorLayout.Place(new SKSize(200, 60), [GetCall(400, 120)], Area, 8, 28);

        Assert.False(isAbove);
        Assert.Equal(120 + 20 + 28, callout.Top);
    }

    [Fact]
    public void The_Callout_Stays_Inside_The_Pane()
    {
        var (callout, _) = TraceIndicatorLayout.Place(new SKSize(200, 60), [GetCall(790, 400)], Area, 8, 28);

        Assert.Equal(800 - 200 - 8, callout.Left);
    }

    [Fact]
    public void A_Dragged_Callout_Is_Kept_Inside_The_Pane()
    {
        var kept = TraceIndicatorLayout.Keep(new SKPoint(750, 50), new SKSize(200, 60), Area);

        Assert.Equal((600f, 100f), (kept.Left, kept.Top));
    }

    [Fact]
    public void An_Arrow_Leaves_The_Side_Of_The_Callout_Facing_Its_Call()
    {
        var callout = SKRect.Create(300, 200, 200, 60);

        var below = TraceIndicatorLayout.GetArrow(callout, new SKRect(400, 300, 400, 320), 8);

        var above = TraceIndicatorLayout.GetArrow(callout, new SKRect(400, 120, 400, 140), 8);

        var left = TraceIndicatorLayout.GetArrow(callout, new SKRect(100, 220, 100, 240), 8);

        Assert.Equal((new SKPoint(400, 260), new SKPoint(400, 300)), below);
        Assert.Equal((new SKPoint(400, 200), new SKPoint(400, 140)), above);
        Assert.Equal((new SKPoint(300, 230), new SKPoint(100, 230)), left);
    }

    [Fact]
    public void A_Call_Under_The_Callout_Gets_No_Arrow()
        => Assert.Null(TraceIndicatorLayout.GetArrow(SKRect.Create(300, 200, 200, 60), new SKRect(400, 210, 400, 230), 8));

    [Fact]
    public void The_Callout_Sits_In_The_Middle_Of_The_Pane_By_Default()
    {
        var callout = TraceIndicatorLayout.GetDefault(new SKSize(200, 60), [new SKRect(100, 450, 100, 470)], Area, 8, 28);

        Assert.Equal((300f, 270f), (callout.Left, callout.Top));
    }

    [Fact]
    public void The_Callout_Moves_Off_A_Call_It_Would_Cover_In_The_Middle()
    {
        var target = new SKRect(400, 290, 400, 310);

        var callout = TraceIndicatorLayout.GetDefault(new SKSize(200, 60), [target], Area, 8, 28);

        Assert.False(TraceIndicatorLayout.Covers(callout, target));
        Assert.Equal(290 - 28 - 60, callout.Top);
    }

    [Fact]
    public void The_Callout_Sits_In_The_Middle_Of_The_Pane_With_No_Targets()
    {
        var callout = TraceIndicatorLayout.GetDefault(new SKSize(200, 60), [], Area, 8, 28);

        Assert.Equal((300f, 270f), (callout.Left, callout.Top));
    }

    [Fact]
    public void An_Arrow_Points_At_The_Near_Edge_Of_A_Box_Beside_The_Callout()
    {
        var callout = SKRect.Create(300, 200, 200, 60);

        var right = TraceIndicatorLayout.GetArrow(callout, new SKRect(600, 210, 760, 250), 8);

        var left = TraceIndicatorLayout.GetArrow(callout, new SKRect(40, 210, 200, 250), 8);

        Assert.Equal((new SKPoint(500, 230), new SKPoint(600, 230)), right);
        Assert.Equal((new SKPoint(300, 230), new SKPoint(200, 230)), left);
    }

    [Fact]
    public void An_Arrow_To_A_Wide_Box_Ends_Above_The_Callout_Where_It_Can()
    {
        var callout = SKRect.Create(300, 200, 200, 60);

        var arrow = TraceIndicatorLayout.GetArrow(callout, new SKRect(350, 320, 900, 340), 8);

        Assert.Equal((new SKPoint(400, 260), new SKPoint(400, 320)), arrow);
    }

    private static SKRect GetCall(float x, float top) => new(x, top, x, top + 20);
}
