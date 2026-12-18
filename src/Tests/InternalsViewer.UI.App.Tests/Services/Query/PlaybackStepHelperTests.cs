using InternalsViewer.UI.App.Services.Query;

namespace InternalsViewer.UI.App.Tests.Services.Query;

[Trait("Category", "Unit")]
public class PlaybackStepHelperTests
{
    private const double Range = 600;

    private const double SweepDurationMs = 10_000;

    [Theory]
    [InlineData(10_000, 10)]
    [InlineData(10_000, 16)]
    [InlineData(10_000, 40)]
    [InlineData(30_000, 16)]
    [InlineData(30_000, 40)]
    [InlineData(30_000, 100)]
    public void Playback_Crosses_The_Range_In_Its_Sweep_Duration_However_Often_The_Timer_Ticks(int sweepDurationMs, int tickMs)
    {
        var step = PlaybackStepHelper.GetStep(Range, sweepDurationMs, TimeSpan.FromMilliseconds(tickMs), speed: 1);

        Assert.Equal(Range, step * sweepDurationMs / tickMs, 6);
    }

    [Fact]
    public void Playback_Speed_Scales_The_Step()
    {
        var elapsed = TimeSpan.FromMilliseconds(30);

        Assert.Equal(PlaybackStepHelper.GetStep(Range, SweepDurationMs, elapsed, 1) * 5,
                     PlaybackStepHelper.GetStep(Range, SweepDurationMs, elapsed, 5),
                     6);
    }

    [Fact]
    public void Playback_Does_Not_Jump_After_A_Long_Pause_Between_Ticks()
        => Assert.Equal(PlaybackStepHelper.GetStep(Range, SweepDurationMs, TimeSpan.FromMilliseconds(100), 1),
                        PlaybackStepHelper.GetStep(Range, SweepDurationMs, TimeSpan.FromSeconds(10), 1));
}
