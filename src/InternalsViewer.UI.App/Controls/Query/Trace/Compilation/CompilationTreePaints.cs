using System;
using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Compilation;

internal sealed class CompilationTreePaints : IDisposable
{
    public SKColor Line { get; set; } = new(0xA6, 0xA6, 0xA6);

    public SKColor New { get; set; } = new(0xC2, 0x5E, 0x00);

    public SKColor Node { get; set; } = new(0xF3, 0xF3, 0xF3);

    public SKColor Value { get; set; } = SKColors.White;

    public SKColor Stage { get; set; } = new(0xEB, 0xEB, 0xEB);

    public SKColor Border { get; set; } = new(0xBD, 0xBD, 0xBD);

    public SKColor Accent { get; set; } = new(0x00, 0x5F, 0xB8);

    public SKColor Text { get; set; } = SKColors.Black;

    public SKColor SecondaryText { get; set; } = new(0x60, 0x60, 0x60);

    public SKColor HoverFill { get; set; } = new(0x00, 0x00, 0x00, 0x09);

    public SKPaint Fill { get; } = new() { Style = SKPaintStyle.Fill, IsAntialias = false };

    public SKPaint Stroke { get; } = new() { Style = SKPaintStyle.Stroke, IsAntialias = false };

    public SKPaint CrossStroke { get; } = new() { Style = SKPaintStyle.Stroke, IsAntialias = true };

    public SKPaint TextPaint { get; } = new() { IsAntialias = true };

    public SKPaint Shape { get; } = new() { Style = SKPaintStyle.Fill, IsAntialias = true };

    public SKPaint Glyph { get; } = new() { Style = SKPaintStyle.Stroke, IsAntialias = true, StrokeCap = SKStrokeCap.Round };

    public SKFont NameFont { get; } = CreateFont(TextTypeface);

    public SKFont DetailFont { get; } = CreateFont(MonoTypeface);

    public SKFont BadgeFont { get; } = CreateFont(BadgeTypeface);

    private static SKTypeface TextTypeface { get; } = SKTypeface.FromFamilyName("Segoe UI Variable Text") ?? SKTypeface.Default;

    private static SKTypeface MonoTypeface { get; } = SKTypeface.FromFamilyName("Consolas") ?? SKTypeface.Default;

    private static SKTypeface BadgeTypeface { get; } =
        SKTypeface.FromFamilyName("Segoe UI Variable Text", SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
        ?? SKTypeface.Default;

    public void Dispose()
    {
        Fill.Dispose();

        Stroke.Dispose();

        CrossStroke.Dispose();

        TextPaint.Dispose();

        Shape.Dispose();

        Glyph.Dispose();

        BadgeFont.Dispose();

        NameFont.Dispose();

        DetailFont.Dispose();
    }

    private static SKFont CreateFont(SKTypeface typeface) => new(typeface)
    {
        Edging = SKFontEdging.Antialias,
        Hinting = SKFontHinting.Normal,
        Subpixel = true,
        BaselineSnap = true
    };
}
