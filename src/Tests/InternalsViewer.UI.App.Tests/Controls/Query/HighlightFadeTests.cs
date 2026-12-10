using InternalsViewer.UI.App.Controls.Query;

namespace InternalsViewer.UI.App.Tests.Controls.Query;

public class HighlightFadeTests
{
    [Fact]
    public void A_Highlight_Lit_For_The_First_Time_Fades_Over_The_Longest_Time()
    {
        var fade = new HighlightFade();

        fade.Light(1000);

        fade.Fade(1100);

        Assert.Equal((250d, 1d, 0.75, 0d),
                     (fade.Duration.TotalMilliseconds, fade.GetOpacity(1100), fade.GetOpacity(1225), fade.GetOpacity(1350)));
    }

    [Fact]
    public void A_Highlight_Lit_Again_Fades_As_Fast_As_It_Came_Back()
    {
        var fade = new HighlightFade();

        fade.Light(0);

        fade.Fade(10);

        fade.Light(100);

        fade.Fade(150);

        Assert.Equal((100d, 0.75, 0d), (fade.Duration.TotalMilliseconds, fade.GetOpacity(200), fade.GetOpacity(250)));
    }

    [Fact]
    public void A_Highlight_Lit_Again_Faster_Than_The_Shortest_Fade_Goes_Out_At_Once()
    {
        var fade = new HighlightFade();

        fade.Light(0);

        fade.Fade(10);

        fade.Light(30);

        fade.Fade(40);

        Assert.Equal((false, 0d, false), (fade.IsFadeVisible, fade.GetOpacity(40), fade.IsFading(40)));
    }

    [Fact]
    public void A_Flash_Fades_On_Its_Own_Over_A_Second()
    {
        var fade = new HighlightFade();

        fade.Flash(1000);

        Assert.Equal((false, 1d, 0.75, true, 0d, false),
                     (fade.IsLit,
                      fade.GetOpacity(1000),
                      fade.GetOpacity(1500),
                      fade.IsFading(1500),
                      fade.GetOpacity(2000),
                      fade.IsFading(2000)));
    }

    [Fact]
    public void A_Flash_After_A_Quick_Highlight_Still_Lasts_A_Second()
    {
        var fade = new HighlightFade();

        fade.Light(0);

        fade.Fade(10);

        fade.Light(30);

        fade.Flash(40);

        Assert.Equal((1000d, 0.75), (fade.Duration.TotalMilliseconds, fade.GetOpacity(540)));
    }

    [Fact]
    public void A_Highlight_Stays_Lit_Until_It_Fades_And_Is_Dark_Before_It_Is_Lit()
    {
        var (lit, unlit) = (new HighlightFade(), new HighlightFade());

        lit.Light(0);

        unlit.Fade(0);

        Assert.Equal((1d, false, 0d, false), (lit.GetOpacity(10_000), lit.IsFading(10_000), unlit.GetOpacity(0), unlit.IsFading(0)));
    }
}
