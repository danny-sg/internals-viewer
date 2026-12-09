using InternalsViewer.UI.App.Controls.Query;
using SkiaSharp;

namespace InternalsViewer.UI.App.Tests.Controls.Query;

public class ColourFadeTests
{
    private static readonly SKColor Black = new(0, 0, 0);

    private static readonly SKColor White = new(255, 255, 255);

    private static readonly SKColor Blue = new(0, 0, 255);

    [Fact]
    public void A_New_Colour_Fades_In_Over_The_Old_One_Like_A_Highlight()
    {
        var fade = new ColourFade(Black);

        fade.Set(White, 1000);

        Assert.Equal((Black, new SKColor(64, 64, 64), White, true, false),
                     (fade.GetColour(1000), fade.GetColour(1125), fade.GetColour(1250), fade.IsFading(1100), fade.IsFading(1250)));
    }

    [Fact]
    public void A_Colour_Changed_Mid_Fade_Fades_In_From_The_Colour_On_Screen()
    {
        var fade = new ColourFade(Black);

        fade.Set(White, 0);

        fade.Set(Blue, 125);

        Assert.Equal((new SKColor(64, 64, 64), Blue), (fade.GetColour(125), fade.GetColour(250)));
    }

    [Fact]
    public void The_Same_Colour_Again_Does_Not_Fade()
    {
        var fade = new ColourFade(White);

        fade.Set(White, 0);

        Assert.Equal((White, false), (fade.GetColour(0), fade.IsFading(0)));
    }
}
