using System;
using System.Collections.Generic;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Compilation;

public sealed partial class CompilationTreeControl
{
    private const float NameSize = 12;

    private const float DetailSize = 11;

    private const float TextPadding = 6;

    private const float HeaderHeight = 22;

    private const float NameBaseline = 15;

    private const float DetailBaseline = 37;

    private const float StageBaselineShift = 0.35f;

    private const float BadgeShare = 0.55f;

    private const float DetailZoom = 0.6f;

    private const float MinimumTextSize = 5;

    private const float MarkWidth = 3;

    private const float CrossWidth = 1.5f;

    private const double ToggleWidth = 22;

    private const float BadgeSize = 9;

    private const float BadgePadding = 5;

    private const float BadgeTop = 4.5f;

    private const float BadgeHeight = 13;

    private const float BadgeBaseline = 14.5f;

    private const float BadgeRadius = 3;

    private const float BadgeGap = 4;

    private const float ChevronHalfWidth = 2;

    private const float ChevronHalfLength = 4;

    private const float ChevronThickness = 1.2f;

    private const string Ellipsis = "\u2026";

    private const int TrimmedLimit = 20000;

    private Dictionary<(string Text, float Size, float Width), string> Trimmed { get; } = [];

    private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;

        canvas.Clear(SKColors.Transparent);

        if (Scene is not { } scene)
        {
            return;
        }

        if (IsThemeDirty)
        {
            ApplyTheme();

            IsThemeDirty = false;
        }

        var view = new SceneView((float)TreeCanvas.Dpi,
                                Viewport.Zoom,
                                Viewport.OffsetX,
                                Viewport.OffsetY,
                                (float)TreeCanvas.ActualWidth,
                                (float)TreeCanvas.ActualHeight);

        DrawLines(canvas, scene, view);

        if (HoveredBox is { } hovered)
        {
            DrawCrossLinks(canvas, scene, hovered, view);
        }

        foreach (var box in scene.Boxes)
        {
            if (view.IsVisible(box, scene))
            {
                DrawBox(canvas, box, scene, view);
            }
        }
    }

    private void DrawLines(SKCanvas canvas, CompilationTreeScene scene, SceneView view)
    {
        var thickness = view.Thickness;

        Paints.Stroke.StrokeWidth = thickness;

        foreach (var isNew in (ReadOnlySpan<bool>)[false, true])
        {
            Paints.Stroke.Color = isNew ? Paints.New : Paints.Line;

            foreach (var line in scene.Lines)
            {
                if (line.IsNew != isNew || !view.IsVisible(line))
                {
                    continue;
                }

                canvas.DrawLine(view.SnapX(line.X1, thickness),
                                view.SnapY(line.Y1, thickness),
                                view.SnapX(line.X2, thickness),
                                view.SnapY(line.Y2, thickness),
                                Paints.Stroke);
            }
        }
    }

    private void DrawCrossLinks(SKCanvas canvas, CompilationTreeScene scene, CompilationTreeBox hovered, SceneView view)
    {
        Paints.CrossStroke.Color = Paints.Accent;

        Paints.CrossStroke.StrokeWidth = Math.Max(1, CrossWidth * view.Scale);

        var fromX = view.ToX(hovered.X + scene.BoxWidth / 2);

        var fromY = view.ToY(hovered.Y + scene.BoxHeight / 2);

        foreach (var other in hovered.Links)
        {
            canvas.DrawLine(fromX,
                            fromY,
                            view.ToX(other.X + scene.BoxWidth / 2),
                            view.ToY(other.Y + scene.BoxHeight / 2),
                            Paints.CrossStroke);
        }
    }

    private void DrawBox(SKCanvas canvas, CompilationTreeBox box, CompilationTreeScene scene, SceneView view)
    {
        var thickness = view.Thickness;

        var rect = new SKRect(MathF.Round(view.ToX(box.X)),
                              MathF.Round(view.ToY(box.Y)),
                              MathF.Round(view.ToX(box.X + scene.BoxWidth)),
                              MathF.Round(view.ToY(box.Y + scene.BoxHeight)));

        Paints.Fill.Color = box.IsStage ? Paints.Stage : Paints.Node;

        canvas.DrawRect(rect, Paints.Fill);

        var separator = MathF.Round(view.ToY(box.Y + HeaderHeight));

        if (!box.IsStage)
        {
            Paints.Fill.Color = Paints.Value;

            canvas.DrawRect(new SKRect(rect.Left, separator, rect.Right, rect.Bottom), Paints.Fill);

            Paints.Fill.Color = Paints.Border;

            canvas.DrawRect(new SKRect(rect.Left, separator, rect.Right, separator + thickness), Paints.Fill);
        }

        var isHovered = ReferenceEquals(box, HoveredBox) || HoveredBox?.Links.Contains(box) == true;

        if (isHovered)
        {
            Paints.Fill.Color = Paints.HoverFill;

            canvas.DrawRect(rect, Paints.Fill);
        }

        var borderColour = box.IsNew ? Paints.New : isHovered ? Paints.Accent : Paints.Border;

        var borderWidth = box.IsNew || isHovered ? thickness * 2 : thickness;

        Paints.Stroke.Color = borderColour;

        Paints.Stroke.StrokeWidth = borderWidth;

        var inset = borderWidth / 2;

        canvas.DrawRect(new SKRect(rect.Left + inset, rect.Top + inset, rect.Right - inset, rect.Bottom - inset), Paints.Stroke);

        if (box.IsActive)
        {
            Paints.Fill.Color = Paints.Accent;

            canvas.DrawRect(new SKRect(rect.Left, rect.Top, rect.Left + MathF.Round(MarkWidth * view.Scale), rect.Bottom), Paints.Fill);
        }

        DrawText(canvas, box, rect, separator, view);
    }

    private void DrawText(SKCanvas canvas, CompilationTreeBox box, SKRect rect, float separator, SceneView view)
    {
        var unit = view.Zoom * view.Scale;

        if (NameSize * unit < MinimumTextSize * view.Scale)
        {
            return;
        }

        var padding = TextPadding * unit;

        var left = rect.Left + padding;

        var right = rect.Right - padding;

        canvas.Save();

        canvas.ClipRect(rect);

        Paints.NameFont.Size = NameSize * unit;

        Paints.TextPaint.Color = Paints.Text;

        if (box.IsStage)
        {
            canvas.DrawText(Trim(box.Name, Paints.NameFont, right - left),
                            left,
                            MathF.Round(rect.MidY + NameSize * unit * StageBaselineShift),
                            SKTextAlign.Left,
                            Paints.NameFont,
                            Paints.TextPaint);

            canvas.Restore();

            return;
        }

        var isDetailed = view.Zoom >= DetailZoom;

        var nameRight = isDetailed ? DrawBadges(canvas, box, right, (right - left) * BadgeShare, rect.Top, unit) : right;

        Paints.TextPaint.Color = Paints.Text;

        canvas.DrawText(Trim(box.Name, Paints.NameFont, nameRight - left),
                        left,
                        MathF.Round(rect.Top + NameBaseline * unit),
                        SKTextAlign.Left,
                        Paints.NameFont,
                        Paints.TextPaint);

        var valueRight = right - (box.Toggle is null ? 0 : (float)ToggleWidth * unit);

        if (isDetailed && box.Detail.Length > 0 && left < valueRight)
        {
            Paints.DetailFont.Size = DetailSize * unit;

            Paints.TextPaint.Color = Paints.Text;

            canvas.DrawText(Trim(box.Detail, Paints.DetailFont, valueRight - left),
                            left,
                            MathF.Round(rect.Top + DetailBaseline * unit),
                            SKTextAlign.Left,
                            Paints.DetailFont,
                            Paints.TextPaint);
        }

        canvas.Restore();

        if (box.Toggle is not null)
        {
            DrawChevron(canvas, rect, separator, box.IsCollapsed, unit, view.Scale);
        }
    }

    private float DrawBadges(SKCanvas canvas, CompilationTreeBox box, float right, float maximumWidth, float top, float unit)
    {
        Paints.BadgeFont.Size = BadgeSize * unit;

        var widths = new List<float>();

        var total = 0f;

        foreach (var badge in box.Badges)
        {
            var width = Paints.BadgeFont.MeasureText(badge.Name) + BadgePadding * 2 * unit;

            var next = total + (widths.Count > 0 ? BadgeGap * unit : 0) + width;

            if (next > maximumWidth)
            {
                break;
            }

            widths.Add(width);

            total = next;
        }

        if (widths.Count == 0)
        {
            return right;
        }

        var start = right - total;

        var x = start;

        for (var index = 0; index < widths.Count; index++)
        {
            var badge = box.Badges[index];

            var width = widths[index];

            var bounds = new SKRect(x, top + BadgeTop * unit, x + width, top + (BadgeTop + BadgeHeight) * unit);

            Paints.Shape.Color = new SKColor(badge.Colour.R, badge.Colour.G, badge.Colour.B, badge.Colour.A);

            canvas.DrawRoundRect(bounds, BadgeRadius * unit, BadgeRadius * unit, Paints.Shape);

            Paints.TextPaint.Color = SKColors.White;

            canvas.DrawText(badge.Name,
                            x + BadgePadding * unit,
                            MathF.Round(top + BadgeBaseline * unit),
                            SKTextAlign.Left,
                            Paints.BadgeFont,
                            Paints.TextPaint);

            x += width + BadgeGap * unit;
        }

        return start - BadgeGap * unit;
    }

    private void DrawChevron(SKCanvas canvas, SKRect rect, float separator, bool isCollapsed, float unit, float scale)
    {
        var centreX = rect.Right - (float)ToggleWidth / 2 * unit;

        var centreY = (separator + rect.Bottom) / 2;

        var half = ChevronHalfWidth * unit;

        var length = ChevronHalfLength * unit;

        Paints.Glyph.Color = Paints.SecondaryText;

        Paints.Glyph.StrokeWidth = Math.Max(1, ChevronThickness * scale);

        if (isCollapsed)
        {
            canvas.DrawLine(centreX - half, centreY - length, centreX + half, centreY, Paints.Glyph);

            canvas.DrawLine(centreX + half, centreY, centreX - half, centreY + length, Paints.Glyph);
        }
        else
        {
            canvas.DrawLine(centreX - length, centreY - half, centreX, centreY + half, Paints.Glyph);

            canvas.DrawLine(centreX, centreY + half, centreX + length, centreY - half, Paints.Glyph);
        }
    }

    private string Trim(string text, SKFont font, float width)
    {
        var key = (text, font.Size, width);

        if (Trimmed.TryGetValue(key, out var trimmed))
        {
            return trimmed;
        }

        trimmed = text;

        if (font.MeasureText(text) > width)
        {
            var low = 0;

            var high = text.Length;

            while (low < high)
            {
                var middle = (low + high + 1) / 2;

                if (font.MeasureText(text[..middle] + Ellipsis) <= width)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            trimmed = text[..low] + Ellipsis;
        }

        if (Trimmed.Count > TrimmedLimit)
        {
            Trimmed.Clear();
        }

        Trimmed[key] = trimmed;

        return trimmed;
    }

    private readonly record struct SceneView(float Scale, float Zoom, float OffsetX, float OffsetY, float Width, float Height)
    {
        public float Thickness => Math.Max(1, MathF.Round(Scale));

        private SKRect Visible => new(OffsetX / Zoom, OffsetY / Zoom, (OffsetX + Width) / Zoom, (OffsetY + Height) / Zoom);

        public float ToX(double x) => (float)((x * Zoom - OffsetX) * Scale);

        public float ToY(double y) => (float)((y * Zoom - OffsetY) * Scale);

        public float SnapX(double x, float thickness) => Snap(ToX(x), thickness);

        public float SnapY(double y, float thickness) => Snap(ToY(y), thickness);

        public bool IsVisible(CompilationTreeBox box, CompilationTreeScene scene)
            => Visible.IntersectsWith(new SKRect((float)box.X,
                                                 (float)box.Y,
                                                 (float)(box.X + scene.BoxWidth),
                                                 (float)(box.Y + scene.BoxHeight)));

        public bool IsVisible(CompilationTreeLine line)
            => Visible.IntersectsWith(new SKRect((float)Math.Min(line.X1, line.X2),
                                                 (float)Math.Min(line.Y1, line.Y2),
                                                 (float)Math.Max(line.X1, line.X2) + 1,
                                                 (float)Math.Max(line.Y1, line.Y2) + 1));

        private static float Snap(float value, float thickness) => thickness % 2 == 1 ? MathF.Floor(value) + 0.5f : MathF.Round(value);
    }
}
