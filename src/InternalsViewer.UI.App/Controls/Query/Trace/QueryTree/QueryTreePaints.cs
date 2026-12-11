using System.Collections.Generic;
using InternalsViewer.UI.App.Controls.Query.Plan;
using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

internal sealed class QueryTreePaints : IDisposable
{
    public SKColor Line { get; } = new(0xA6, 0xA6, 0xA6);

    public SKColor Node { get; } = new(0xF3, 0xF3, 0xF3);

    public SKColor Value { get; } = SKColors.White;

    public SKColor Stage { get; } = new(0xEB, 0xEB, 0xEB);

    public SKColor Border { get; } = new(0xBD, 0xBD, 0xBD);

    public SKColor Accent { get; set; } = new(0x00, 0x5F, 0xB8);

    public SKColor Link { get; set; } = new(0x00, 0x3E, 0x92);

    public SKColor Text { get; set; } = SKColors.Black;

    public SKColor Heading { get; set; } = new(0x8A, 0x8A, 0x8A);

    public SKColor Current { get; } = new(0xFF, 0xF2, 0xE3);

    public SKColor CallOutOfScope { get; } = SKColors.WhiteSmoke;

    public SKColor Output { get; } = new(0x1E, 0x6B, 0x2E);

    public SKColor OutputRow { get; } = new(0xEA, 0xF6, 0xEA);

    public SKColor Panel { get; } = SKColors.WhiteSmoke;

    public SKColor Container { get; } = new(0xF3, 0xFA, 0xF3);

    public SKColor ContainerHeader { get; } = new(0x00, 0x00, 0x00, 0x0F);

    public SKColor Outside { get; } = new(0xFF, 0xF8, 0xD6);

    public SKColor Reference { get; } = new(0xFF, 0xFC, 0xEB);

    public SKColor Route { get; } = new(0xFF, 0xE4, 0xE4);

    public SKColor RouteLine { get; } = new(0xD3, 0x2F, 0x2F);

    public SKColor RouteSource { get; } = new(0xFD, 0xE4, 0xD0);

    public SKColor RouteSourceLine { get; } = new(0xF0, 0x9B, 0x59);

    public SKColor DataLine { get; } = new(0xB8, 0xAA, 0x6A);

    public SKColor CopyLine { get; } = new(0x7B, 0x3F, 0xC4);

    public SKColor Role { get; } = new(0x00, 0x7C, 0x89);

    public SKColor HoverFill { get; set; } = new(0x00, 0x00, 0x00, 0x09);

    public SKColor Step { get; set; } = new(0x0F, 0x7B, 0x0F);

    public SKColor Progress { get; } = new(0x80, 0x80, 0x80, 0x59);

    public SKColor Active { get; } = new(0x60, 0x60, 0x60);

    public SKColor PinnedBand { get; } = new(0x4A, 0x4A, 0x4A);

    public SKColor PinnedBandText { get; } = SKColors.White;

    public SKColor Change { get; } = new(0xC6, 0xEF, 0xCE);

    public SKColor Breakpoint { get; } = new(0xE5, 0x14, 0x00);

    public SKColor BreakpointGhost { get; } = new(0xC8, 0xC8, 0xC8);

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

    public QueryTreeTextMeasurer Measurer { get; } = new();

    public SKFont NameFont => Measurer.NameFont;

    public SKFont DetailFont => Measurer.DetailFont;

    public SKFont AddressFont => Measurer.AddressFont;

    public SKFont BadgeFont => Measurer.BadgeFont;

    public SKFont OperatorFont => Measurer.OperatorFont;

    public SKFont SubHeaderFont => Measurer.SubHeaderFont;

    private Dictionary<string, SKPicture?> Icons { get; } = [];

    private float DottedThickness { get; set; }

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

        foreach (var icon in Icons.Values)
        {
            icon?.Dispose();
        }

        Icons.Clear();

        Measurer.Dispose();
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
}
