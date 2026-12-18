namespace InternalsViewer.UI.App.Services.Query;

internal static class PlaybackStepHelper
{
    private const double MaximumElapsedMs = 100;

    public static double GetStep(double range, double sweepDurationMs, TimeSpan elapsed, double speed)
        => range * Math.Min(elapsed.TotalMilliseconds, MaximumElapsedMs) / sweepDurationMs * speed;
}
