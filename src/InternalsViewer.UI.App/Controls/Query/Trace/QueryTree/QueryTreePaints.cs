using System.Collections.Generic;
using InternalsViewer.UI.App.Controls.Query.Plan;
using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

internal sealed class QueryTreePaints : IDisposable
{
    public SKColor Line { get; set; } = new(0xA6, 0xA6, 0xA6);

    public SKColor Node { get; set; } = new(0xF3, 0xF3, 0xF3);

    public SKColor Value { get; set; } = SKColors.White;

    public SKColor Stage { get; set; } = new(0xEB, 0xEB, 0xEB);

    public SKColor Border { get; set; } = new(0xBD, 0xBD, 0xBD);

    public SKColor Accent { get; set; } = new(0x00, 0x5F, 0xB8);

    public SKColor Link { get; set; } = new(0x00, 0x3E, 0x92);

    public SKColor Text { get; set; } = SKColors.Black;

    public SKColor Heading { get; set; } = new(0x8A, 0x8A, 0x8A);

    public SKColor Current { get; set; } = new(0xFF, 0xF2, 0xE3);

    public SKColor Output { get; set; } = new(0x1E, 0x6B, 0x2E);

    public SKColor OutputRow { get; set; } = new(0xEA, 0xF6, 0xEA);

    public SKColor Panel { get; set; } = new(0xF3, 0xFA, 0xF3);

    public SKColor Container { get; set; } = new(0xEF, 0xF5, 0xFC);

    public SKColor ContainerHeader { get; set; } = new(0x00, 0x00, 0x00, 0x0F);

    public SKColor Outside { get; set; } = new(0xFF, 0xF8, 0xD6);

    public SKColor Reference { get; set; } = new(0xFF, 0xFC, 0xEB);

    public SKColor Route { get; set; } = new(0xFF, 0xE4, 0xE4);

    public SKColor RouteLine { get; set; } = new(0xD3, 0x2F, 0x2F);

    public SKColor RouteSource { get; set; } = new(0xFD, 0xE4, 0xD0);

    public SKColor RouteSourceLine { get; set; } = new(0xF0, 0x9B, 0x59);

    public SKColor DataLine { get; set; } = new(0xB8, 0xAA, 0x6A);

    public SKColor HoverFill { get; set; } = new(0x00, 0x00, 0x00, 0x09);

    public SKColor Step { get; set; } = new(0x0F, 0x7B, 0x0F);

    public SKColor Progress { get; set; } = new(0x80, 0x80, 0x80, 0x59);

    public SKColor Active { get; set; } = new(0x60, 0x60, 0x60);

    public SKColor PinnedBand { get; set; } = new(0x4A, 0x4A, 0x4A);

    public SKColor PinnedBandText { get; set; } = SKColors.White;

    public SKColor Change { get; set; } = new(0xC6, 0xEF, 0xCE);

    public SKColor Breakpoint { get; set; } = new(0xE5, 0x14, 0x00);

    public SKColor BreakpointGhost { get; set; } = new(0xC8, 0xC8, 0xC8);

    public SKPaint Fill { get; } = new() { Style = SKPaintStyle.Fill, IsAntialias = false };

    public SKPaint Stroke { get; } = new() { Style = SKPaintStyle.Stroke, IsAntialias = false };

    public SKPaint HighlightStroke { get; } = new() { Style = SKPaintStyle.Stroke, IsAntialias = false, StrokeCap = SKStrokeCap.Square };

    public SKPaint Layer { get; } = new();

    public SKPaint TextPaint { get; } = new() { IsAntialias = true };

    public SKPaint Shape { get; } = new() { Style = SKPaintStyle.Fill, IsAntialias = true };

    public SKPathBuilder PathBuilder { get; } = new();

    public SKPaint DottedStroke { get; } = new() { Style = SKPaintStyle.Stroke, IsAntialias = false };

    public SKPaint ChevronStroke { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        IsAntialias = true,
        StrokeCap = SKStrokeCap.Round,
        StrokeJoin = SKStrokeJoin.Round
    };

    public SKFont NameFont { get; } = CreateFont(TextTypeface);

    public SKFont DetailFont { get; } = CreateFont(TextTypeface);

    public SKFont AddressFont { get; } = CreateFont(AddressTypeface);

    public SKFont BadgeFont { get; } = CreateFont(BadgeTypeface);

    public SKFont OperatorFont { get; } = CreateFont(OperatorTypeface);

    private Dictionary<string, SKPicture?> Icons { get; } = [];

    private float DottedThickness { get; set; }

    private static SKTypeface TextTypeface { get; } = SKTypeface.FromFamilyName("Segoe UI Variable Text") ?? SKTypeface.Default;

    private static SKTypeface AddressTypeface { get; } = SKTypeface.FromFamilyName("Consolas") ?? SKTypeface.Default;

    private static SKTypeface OperatorTypeface { get; } =
        SKTypeface.FromFamilyName("Segoe UI Variable Text", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
        ?? SKTypeface.Default;

    private static SKTypeface BadgeTypeface { get; } =
        SKTypeface.FromFamilyName("Segoe UI Variable Text", SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
        ?? SKTypeface.Default;

    public SKPicture? GetIcon(string name, string? part = null)
    {
        var key = part is null ? name : $"{name}.{part}";

        if (!Icons.TryGetValue(key, out var icon))
        {
            icon = PlanIconPicture.Load(PlanIconResolver.GetPath(name), part);

            Icons[key] = icon;
        }

        return icon;
    }

    public void Dispose()
    {
        Fill.Dispose();

        Stroke.Dispose();

        HighlightStroke.Dispose();

        Layer.Dispose();

        TextPaint.Dispose();

        Shape.Dispose();

        PathBuilder.Dispose();

        ChevronStroke.Dispose();

        DottedStroke.PathEffect?.Dispose();

        DottedStroke.Dispose();

        BadgeFont.Dispose();

        OperatorFont.Dispose();

        foreach (var icon in Icons.Values)
        {
            icon?.Dispose();
        }

        Icons.Clear();

        NameFont.Dispose();

        DetailFont.Dispose();

        AddressFont.Dispose();
    }

    public void SetDotted(float thickness)
    {
        if (DottedThickness == thickness)
        {
            return;
        }

        DottedThickness = thickness;

        var previous = DottedStroke.PathEffect;

        DottedStroke.PathEffect = SKPathEffect.CreateDash([2 * thickness, 2 * thickness], 0);

        DottedStroke.StrokeWidth = thickness;

        previous?.Dispose();
    }

    private static SKFont CreateFont(SKTypeface typeface) => new(typeface)
    {
        Edging = SKFontEdging.Antialias,
        Hinting = SKFontHinting.None,
        Subpixel = true,
        BaselineSnap = true
    };
}
