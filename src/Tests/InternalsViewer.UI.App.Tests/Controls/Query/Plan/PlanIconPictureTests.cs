using InternalsViewer.UI.App.Controls.Query.Plan;
using SkiaSharp;

namespace InternalsViewer.UI.App.Tests.Controls.Query.Plan;

[Trait("Category", "Unit")]
public class PlanIconPictureTests
{
    [Fact]
    public void Every_Operator_Icon_Draws_Into_Its_View_Box()
    {
        var empty = new List<string>();

        var icons = Directory.EnumerateFiles(PlanIconResolver.IconFolder, "*.svg")
                             .Where(p => Path.GetFileNameWithoutExtension(p) != PlanIconParts.PageIcon);

        foreach (var path in icons)
        {
            using var picture = PlanIconPicture.Load(path);

            using var bitmap = new SKBitmap(32, 32);

            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.Transparent);

                if (picture is not null)
                {
                    canvas.DrawPicture(picture);
                }
            }

            if (picture is null || bitmap.Pixels.All(p => p.Alpha == 0))
            {
                empty.Add(Path.GetFileName(path));
            }
        }

        Assert.Empty(empty);
    }

    [Fact]
    public void An_Icon_Is_Cropped_To_What_It_Draws()
    {
        using var picture = PlanIconPicture.Load(PlanIconResolver.GetPath("HashMatch"))!;

        Assert.True(picture.CullRect is { Width: < 32, Height: < 32, Left: > 0, Top: > 0 });
    }

    [Fact]
    public void A_Part_Loads_On_Its_Own_Cropped_To_Its_Shapes()
    {
        using var whole = PlanIconPicture.Load(PlanIconResolver.GetPath("ComputeScalar"))!;

        using var calculator = PlanIconPicture.Load(PlanIconResolver.GetPath("ComputeScalar"), "Calculator")!;

        var bounds = calculator.CullRect;

        Assert.Equal((15f, 12f, 29f, 29f, true),
                     (bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, whole.CullRect.Left < bounds.Left));
    }

    [Fact]
    public void A_Hidden_Part_Is_Not_Drawn()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.svg");

        File.WriteAllText(path, """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32">
              <rect x="0" y="0" width="16" height="32" fill="#0078D4"/>
              <rect x="16" y="0" width="16" height="32" fill="#0078D4" display="none"/>
            </svg>
            """);

        try
        {
            using var picture = PlanIconPicture.Load(path)!;

            using var bitmap = new SKBitmap(32, 32);

            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.Transparent);

                canvas.DrawPicture(picture);
            }

            Assert.Equal((255, 0), (bitmap.GetPixel(8, 16).Alpha, bitmap.GetPixel(24, 16).Alpha));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
