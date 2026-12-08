using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Timeline;

internal sealed class TraceTimelinePaints : IDisposable
{
    private const byte MarksAlpha = 204;

    public SKColor LaneHeader { get; private set; } = new(255, 255, 255, 14);

    public SKColor Unknown { get; } = new(128, 128, 128);

    public SKColor Accent { get; private set; } = new(0, 103, 192);

    public SKColor Dim { get; private set; } = new(0, 0, 0, 150);

    public SKColor LatchKeep { get; } = new(38, 166, 154);

    public SKColor LatchShared { get; } = new(66, 165, 245);

    public SKColor LatchExclusive { get; } = new(239, 83, 80);

    public SKColor LatchWaiting { get; } = new(255, 167, 38);

    public SKColor LatchReleased { get; } = new(128, 128, 128);

    public SKColor Breakpoint { get; } = new(0xE5, 0x14, 0x00);

    public byte MarkAlpha { get; } = 0x80;

    public SKPaint Fill { get; } = new() { Style = SKPaintStyle.Fill };

    public SKPaint Text { get; } = new() { IsAntialias = true };

    public SKPaint Label { get; } = new() { IsAntialias = true, Color = SKColors.LightGray };

    public SKPaint SecondaryText { get; } = new() { IsAntialias = true, Color = new SKColor(255, 255, 255, 0xC5) };

    public SKPaint Tick { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 1f, Color = new SKColor(60, 60, 60) };

    public SKPaint Hover { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 1f, Color = SKColors.White };

    public SKPaint Selection { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 2f, Color = new SKColor(255, 200, 0) };

    public SKPaint DragFill { get; } = new() { Style = SKPaintStyle.Fill, Color = new SKColor(80, 160, 255, 50) };

    public SKPaint DragStroke { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1f,
        Color = new SKColor(80, 160, 255)
    };

    public SKPaint Face { get; } = new() { Style = SKPaintStyle.Fill, IsAntialias = true };

    public SKPaint Edge { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1f,
        IsAntialias = true,
        Color = new SKColor(0, 0, 0, 90)
    };

    public SKPaint LabelBackground { get; } = new() { Style = SKPaintStyle.Fill, Color = new SKColor(32, 32, 32, 200) };

    public SKPaint AreaLine { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1f,
        IsAntialias = true,
        Color = new SKColor(0x80, 0x80, 0x80)
    };

    public SKPaint InUseLine { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1.5f,
        IsAntialias = true,
        Color = new SKColor(0, 103, 192)
    };

    public SKPaint InUseText { get; } = new() { IsAntialias = true, Color = new SKColor(0, 103, 192) };

    public SKPaint GrantFill { get; } = new() { Style = SKPaintStyle.Fill, Color = new SKColor(0, 103, 192, 28) };

    public SKPaint GrantEdge { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 1f, Color = new SKColor(0, 103, 192, 140) };

    public SKPaint Playhead { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 2f, Color = new SKColor(230, 60, 60) };

    public SKPaint PlayheadFill { get; } = new() { Style = SKPaintStyle.Fill, IsAntialias = true, Color = new SKColor(230, 60, 60) };

    public SKPaint PlayheadText { get; } = new() { IsAntialias = true, Color = SKColors.White };

    public SKPaint Outline { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 1f, IsAntialias = true };

    public SKPaint Mark { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 2f, Color = new SKColor(0x00, 0xC8, 0x53) };

    public SKPaint Marks { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1f,
        Color = new SKColor(0x00, 0xC8, 0x53, MarksAlpha)
    };

    public SKPaint CallLink { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 1f };

    public SKPaint DottedCallLink { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1f,
        PathEffect = SKPathEffect.CreateDash([2f, 2f], 0)
    };

    public SKPaint Cut { get; } = new()
    {
        Style = SKPaintStyle.Stroke,
        StrokeWidth = 1f,
        Color = new SKColor(255, 255, 255, 40),
        PathEffect = SKPathEffect.CreateDash([1f, 2f], 0)
    };

    public SKPaint TickHighlight { get; } = new() { Style = SKPaintStyle.Stroke, StrokeWidth = 2f, Color = new SKColor(230, 60, 60) };

    public SKPaint SearchMatch { get; } = new() { Style = SKPaintStyle.Fill, Color = new SKColor(255, 214, 0, 191) };

    public SKFont Font { get; } = new(SKTypeface.Default, 10f);

    public SKFont HeaderFont { get; } = new(SKTypeface.Default, 11f);

    public SKFont HeaderBoldFont { get; } = new(BoldTypeface, 11f);

    public SKFont TiltedFont { get; } = new(SKTypeface.Default, 10f)
    {
        Edging = SKFontEdging.Antialias,
        Hinting = SKFontHinting.None,
        Subpixel = true,
        BaselineSnap = false,
        LinearMetrics = true
    };

    public SKFont OperatorFont { get; } = new(SKTypeface.Default, 12f);

    public SKFont OperatorBoldFont { get; } = new(BoldTypeface, 12f);

    private static SKTypeface BoldTypeface { get; } = SKTypeface.FromFamilyName(SKTypeface.Default.FamilyName, SKFontStyle.Bold);

    public void Apply(bool isDark)
    {
        LaneHeader = isDark ? new SKColor(255, 255, 255, 14) : new SKColor(0, 0, 0, 12);

        Accent = isDark ? new SKColor(110, 180, 255) : new SKColor(0, 103, 192);

        Dim = isDark ? new SKColor(0, 0, 0, 150) : new SKColor(255, 255, 255, 170);

        Label.Color = isDark ? new SKColor(0xD8, 0xD8, 0xD8) : new SKColor(0x30, 0x30, 0x30);
        SecondaryText.Color = isDark ? new SKColor(255, 255, 255, 0xC5) : new SKColor(0, 0, 0, 0x9E);
        Tick.Color = isDark ? new SKColor(0x70, 0x70, 0x70) : SKColors.LightGray;
        Cut.Color = isDark ? new SKColor(255, 255, 255, 40) : new SKColor(0, 0, 0, 36);
        Hover.Color = isDark ? SKColors.White : SKColors.Black;
        Selection.Color = isDark ? new SKColor(255, 200, 0) : new SKColor(0xE0, 0x7A, 0x00);
        Edge.Color = isDark ? new SKColor(255, 255, 255, 70) : new SKColor(0, 0, 0, 90);
        LabelBackground.Color = isDark ? new SKColor(32, 32, 32, 210) : new SKColor(255, 255, 255, 220);
        AreaLine.Color = isDark ? new SKColor(0xA0, 0xA0, 0xA0) : new SKColor(0x80, 0x80, 0x80);
        InUseLine.Color = Accent;
        InUseText.Color = Accent;
        GrantFill.Color = Accent.WithAlpha(isDark ? (byte)40 : (byte)28);
        GrantEdge.Color = Accent.WithAlpha(140);
        Mark.Color = isDark ? new SKColor(0x00, 0xE6, 0x76) : new SKColor(0x00, 0xC8, 0x53);
        Marks.Color = Mark.Color.WithAlpha(MarksAlpha);
    }

    public void Dispose()
    {
        Fill.Dispose();
        Text.Dispose();
        Label.Dispose();
        SecondaryText.Dispose();
        Tick.Dispose();
        Hover.Dispose();
        Selection.Dispose();
        DragFill.Dispose();
        DragStroke.Dispose();
        Face.Dispose();
        Edge.Dispose();
        LabelBackground.Dispose();
        AreaLine.Dispose();
        InUseLine.Dispose();
        InUseText.Dispose();
        GrantFill.Dispose();
        GrantEdge.Dispose();
        Playhead.Dispose();
        PlayheadFill.Dispose();
        PlayheadText.Dispose();
        Outline.Dispose();
        Mark.Dispose();
        Marks.Dispose();
        CallLink.Dispose();
        DottedCallLink.PathEffect?.Dispose();
        DottedCallLink.Dispose();
        TickHighlight.Dispose();
        SearchMatch.Dispose();
        HeaderBoldFont.Dispose();
        Font.Dispose();
        TiltedFont.Dispose();
        OperatorFont.Dispose();
        OperatorBoldFont.Dispose();
    }
}
