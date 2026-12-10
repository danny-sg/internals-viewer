using System.Drawing;
using InternalsViewer.UI.App.Helpers;

namespace InternalsViewer.UI.App.Tests.Helpers;

[Trait("Category", "Unit")]
[Trait("Area", "Helpers")]
public class ColourHelpersTests
{
    [Fact]
    public void A_Hex_Colour_Is_Read_With_Or_Without_Its_Hash()
    {
        Assert.Equal(Windows.UI.Color.FromArgb(0xFF, 0x44, 0x72, 0xC4), ColourHelpers.FromHex("#4472C4"));
        Assert.Equal(Windows.UI.Color.FromArgb(0xFF, 0x44, 0x72, 0xC4), ColourHelpers.FromHex("4472C4"));
    }

    [Theory]
    [InlineData(null, 255, 191, 191)]
    [InlineData(0.85, 255, 216, 216)]
    public void Lightening_Moves_A_Colour_Towards_White_By_The_Amount_Given(double? amount, int red, int green, int blue)
    {
        var colour = Color.FromArgb(255, 0, 0);

        var lightened = amount is { } value ? ColourHelpers.Lighten(colour, value) : ColourHelpers.Lighten(colour);

        Assert.Equal((red, green, blue), (lightened.R, lightened.G, lightened.B));
    }

    [Fact]
    public void An_Eight_Digit_Hex_Colour_Is_Read_With_Its_Alpha_First()
    {
        Assert.Equal(Windows.UI.Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF), ColourHelpers.FromHex("#40FFFFFF"));
    }

    [Fact]
    public void A_Hex_Colour_That_Is_Not_Six_Or_Eight_Digits_Is_Not_Read()
    {
        Assert.Null(ColourHelpers.FromHex(null));
        Assert.Null(ColourHelpers.FromHex("#FFF"));
        Assert.Null(ColourHelpers.FromHex("#FFFFFFF"));
        Assert.Null(ColourHelpers.FromHex("#GGGGGG"));
    }

    [Fact]
    public void A_Colour_Far_From_Its_Background_Is_Kept()
    {
        var slot = Color.Red.ContrastingWith(Color.Navy);

        Assert.Equal(Color.Red.ToArgb(), slot.ToArgb());
    }

    [Fact]
    public void A_Colour_Drawn_On_Itself_Falls_Back_To_A_Contrasting_One()
    {
        var slot = Color.Red.ContrastingWith(Color.Red);

        Assert.NotEqual(Color.Red.ToArgb(), slot.ToArgb());
    }

    [Fact]
    public void A_Dark_Background_Takes_White()
    {
        var slot = Color.Red.ContrastingWith(Color.DarkRed);

        Assert.Equal(Color.FromArgb(255, 255, 255, 255).ToArgb(), slot.ToArgb());
    }

    [Fact]
    public void A_Light_Background_Takes_Black()
    {
        var slot = Color.White.ContrastingWith(Color.White);

        Assert.Equal(Color.FromArgb(255, 0, 0, 0).ToArgb(), slot.ToArgb());
    }

    [Fact]
    public void Every_Shade_In_A_Crowded_Series_Is_Different()
    {
        var shades = Enumerable.Range(0, 14).Select(i => ColourHelpers.GetShade(Color.SeaGreen, i, 14, 24, 56, 5).ToArgb());

        Assert.Equal(14, shades.Distinct().Count());
    }

    [Fact]
    public void A_Shade_Stays_Inside_Its_Lightness_Range()
    {
        var shades = Enumerable.Range(0, 5).Select(i => ColourHelpers.GetShade(Color.Gold, i, 5, 24, 56, 5));

        Assert.All(shades, s => Assert.InRange(ColourHelpers.LabToLch(ColourHelpers.RgbToLab(s)).l, 23, 57));
    }

    [Fact]
    public void A_Series_Of_One_Keeps_Its_Base_Colour()
    {
        Assert.Equal(Color.SeaGreen.ToArgb(), ColourHelpers.GetSeriesColour(Color.SeaGreen, 0, 1).ToArgb());
    }

    [Theory]
    [InlineData(nameof(Color.Navy))]
    [InlineData(nameof(Color.Green))]
    [InlineData(nameof(Color.Teal))]
    [InlineData(nameof(Color.Orange))]
    public void Every_Object_Colour_Leaves_The_Marker_Visible(string background)
    {
        var colour = Color.FromName(background);

        var slot = Color.Red.ContrastingWith(colour);

        Assert.True(Distance(slot, colour) > 150, $"{slot.Name} is not visible on {background}");
    }

    private static double Distance(Color left, Color right)
    {
        var redMean = (left.R + right.R) / 2.0;

        double red = left.R - right.R;
        double green = left.G - right.G;
        double blue = left.B - right.B;

        return Math.Sqrt((((512 + redMean) * red * red) / 256)
                         + (4 * green * green)
                         + (((767 - redMean) * blue * blue) / 256));
    }
}
