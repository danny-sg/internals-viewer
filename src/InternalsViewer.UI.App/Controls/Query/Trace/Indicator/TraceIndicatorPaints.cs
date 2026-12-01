using System;
using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Indicator;

internal sealed class TraceIndicatorPaints : IDisposable
{
    public SKPaint Fill { get; } = new()
    {
        Style = SKPaintStyle.Fill,
        Color = new SKColor(255, 255, 255),
        ImageFilter = CreateCalloutShadow(false)
    };

    public SKPaint Edge { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 1f, Color = GetControlStroke(false) };

    public SKPaint Cross { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1.5f,
        IsAntialias = true,
        Color = new SKColor(0x30, 0x30, 0x30)
    };

    public SKPaint Arrow { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 3.5f,
        IsAntialias = true,
        Color = GetGold(false)
    };

    public SKPaint Head { get; } = new() { Style = SKPaintStyle.Fill, IsAntialias = true, Color = GetGold(false) };

    public SKPaint Button { get; } = new() { Style = SKPaintStyle.Fill, Color = new SKColor(0, 103, 192) };

    public SKPaint ArrowShadow { get; } = new() { ImageFilter = CreateArrowShadow(false) };

    public SKPaint ButtonText { get; } = new() { IsAntialias = true, Color = SKColors.White };

    public SKPaint Label { get; } = new() { IsAntialias = true, Color = SKColors.LightGray };

    public SKPaint LabelBackground { get; } = new() { Style = SKPaintStyle.Fill, Color = new SKColor(32, 32, 32, 200) };

    public SKFont Font { get; } = new(SKTypeface.Default, 12f);

    public void Apply(bool isDark, SKColor accent)
    {
        Label.Color = isDark ? new SKColor(0xD8, 0xD8, 0xD8) : new SKColor(0x30, 0x30, 0x30);
        LabelBackground.Color = isDark ? new SKColor(32, 32, 32, 210) : new SKColor(255, 255, 255, 220);
        Fill.Color = isDark ? new SKColor(43, 43, 43) : new SKColor(255, 255, 255);
        Fill.ImageFilter?.Dispose();
        Fill.ImageFilter = CreateCalloutShadow(isDark);
        Edge.Color = GetControlStroke(isDark);
        Cross.Color = Label.Color;
        Arrow.Color = GetGold(isDark);
        Head.Color = GetGold(isDark);
        Button.Color = accent;
        ArrowShadow.ImageFilter?.Dispose();
        ArrowShadow.ImageFilter = CreateArrowShadow(isDark);
        ButtonText.Color = isDark ? SKColors.Black : SKColors.White;
    }

    public void Dispose()
    {
        Fill.ImageFilter?.Dispose();
        Fill.Dispose();
        Edge.Dispose();
        Cross.Dispose();
        Arrow.Dispose();
        Head.Dispose();
        Button.Dispose();
        ArrowShadow.ImageFilter?.Dispose();
        ArrowShadow.Dispose();
        ButtonText.Dispose();
        Label.Dispose();
        LabelBackground.Dispose();
        Font.Dispose();
    }

    private static SKColor GetControlStroke(bool isDark) => isDark ? new SKColor(255, 255, 255, 0x12) : new SKColor(0, 0, 0, 0x0F);

    private static SKColor GetGold(bool isDark) => isDark ? new SKColor(255, 196, 0) : new SKColor(230, 160, 0);

    private static SKImageFilter CreateArrowShadow(bool isDark)
        => SKImageFilter.CreateDropShadow(0, 2, 3, 3, isDark ? new SKColor(0, 0, 0, 0xA0) : new SKColor(0, 0, 0, 0x50));

    private static SKImageFilter CreateCalloutShadow(bool isDark)
        => SKImageFilter.CreateDropShadow(0, 4, 8, 8, isDark ? new SKColor(0, 0, 0, 0x80) : new SKColor(0, 0, 0, 0x38));
}
