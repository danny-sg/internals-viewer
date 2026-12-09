namespace InternalsViewer.UI.App.Controls.Query;

internal sealed class HighlightFade
{
    private static readonly TimeSpan MinimumFade = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan MaximumFade = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan FlashFade = TimeSpan.FromMilliseconds(1000);

    public bool IsLit { get; private set; }

    public TimeSpan Duration { get; private set; } = MaximumFade;

    public bool IsFadeVisible => Duration >= MinimumFade;

    private long? LitAt { get; set; }

    private long FadedAt { get; set; }

    public void Light(long now)
    {
        if (!IsLit)
        {
            Duration = LitAt is { } previous
                ? TimeSpan.FromMilliseconds(Math.Min(now - previous, MaximumFade.TotalMilliseconds))
                : MaximumFade;

            LitAt = now;
        }

        IsLit = true;
    }

    public void Flash(long now)
    {
        IsLit = false;

        Duration = FlashFade;

        LitAt = now;

        FadedAt = now;
    }

    public void Fade(long now)
    {
        if (!IsLit)
        {
            return;
        }

        IsLit = false;

        FadedAt = now;
    }

    public double GetOpacity(long now)
    {
        if (IsLit)
        {
            return 1;
        }

        if (LitAt is null || !IsFadeVisible)
        {
            return 0;
        }

        var progress = (now - FadedAt) / Duration.TotalMilliseconds;

        return progress >= 1 ? 0 : 1 - progress * progress;
    }

    public bool IsFading(long now) => !IsLit && GetOpacity(now) > 0;
}
