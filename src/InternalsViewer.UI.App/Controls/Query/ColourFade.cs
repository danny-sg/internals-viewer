using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query;

internal sealed class ColourFade(SKColor colour)
{
    public SKColor Colour { get; private set; } = colour;

    private SKColor From { get; set; } = colour;

    private HighlightFade Fade { get; } = new();

    public void Set(SKColor colour, long now)
    {
        if (colour == Colour)
        {
            return;
        }

        From = GetColour(now);

        Colour = colour;

        Fade.Light(now);

        Fade.Fade(now);
    }

    public SKColor GetColour(long now)
    {
        var share = (float)Fade.GetOpacity(now);

        return share <= 0 ? Colour : new SKColor(Mix(From.Red, Colour.Red, share),
                                                 Mix(From.Green, Colour.Green, share),
                                                 Mix(From.Blue, Colour.Blue, share),
                                                 Mix(From.Alpha, Colour.Alpha, share));
    }

    public bool IsFading(long now) => Fade.IsFading(now);

    private static byte Mix(byte from, byte to, float share) => (byte)MathF.Round(to + (from - to) * share);
}
