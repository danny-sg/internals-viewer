using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CommunityToolkit.WinUI.Controls;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;
using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;
using Windows.Foundation;
using Windows.UI;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Indicator;

internal sealed class TraceIndicatorOverlay : IDisposable
{
    private const float TextWidth = 320f;

    private const double FontSize = 12;

    private const string CodeFont = "Consolas";

    private const float Padding = 12f;

    private const float Gap = 8f;

    private const float ArrowLength = 28f;

    private const float ArrowHead = 12f;

    private const float LineHeight = 17f;

    private const float ButtonHeight = 24f;

    private const float ButtonPadding = 10f;

    private const float CloseSize = 6f;

    private const float CloseHit = 18f;

    private const string NextLabel = "Next";

    private const string FinishLabel = "Finish";

    private const string PreviousLabel = "Previous";

    public TraceIndicatorOverlay(Action invalidate)
    {
        Invalidate = invalidate;

        Text.SizeChanged += OnTextSizeChanged;
    }

    public MarkdownTextBlock Text { get; } = new()
    {
        IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        MaxWidth = TextWidth,
        Visibility = Visibility.Collapsed,
        FontSize = FontSize,
        Resources =
        {
            [typeof(TextBlock)] = new Style(typeof(TextBlock))
            {
                Setters = { new Setter(TextBlock.FontFamilyProperty, new FontFamily(CodeFont)) }
            }
        },
        Config = new MarkdownConfig
        {
            Themes = new MarkdownThemes
            {
                ParagraphMargin = new Thickness(0),
                InlineCodeFontSize = FontSize,
                InlineCodeBackground = new SolidColorBrush(Colors.Gainsboro),
                InlineCodeForeground = new SolidColorBrush(Color.FromArgb(255, 0x1F, 0x1F, 0x1F)),
                InlineCodeBorderThickness = new Thickness(0),
                InlineCodePadding = new Thickness(3, 0, 3, 1)
            }
        }
    };

    public TraceIndicatorPaints Paints { get; } = new();

    private Action Invalidate { get; }

    private SKPathBuilder PathBuilder { get; } = new();

    private SKSize TextSize { get; set; }

    private CalloutLayout? Layout { get; set; }

    private SKPoint? Position { get; set; }

    private SKPoint? Grab { get; set; }

    public void SetText(string comment)
    {
        Text.Text = comment;

        Text.Visibility = Visibility.Visible;

        Text.Measure(new Size(TextWidth, double.PositiveInfinity));

        TextSize = GetSize(Text.DesiredSize);
    }

    public void Close(bool isKeepingPosition)
    {
        Layout = null;

        Text.Visibility = Visibility.Collapsed;

        Grab = null;

        if (!isKeepingPosition)
        {
            Position = null;
        }
    }

    public void Hide()
    {
        Layout = null;

        Text.Visibility = Visibility.Collapsed;
    }

    public bool Press<TTarget>(SKPoint point, TraceIndicatorState<TTarget> state)
    {
        switch (GetHit(point))
        {
            case TraceIndicatorHit.Next:
                state.Next();

                return true;

            case TraceIndicatorHit.Previous:
                state.Previous();

                return true;

            case TraceIndicatorHit.Close:
                state.Close(TraceIndicatorClose.Stopped);

                return true;

            case TraceIndicatorHit.Body when Layout is { } layout:
                Grab = new SKPoint(point.X - layout.Callout.Left, point.Y - layout.Callout.Top);

                return true;

            default:
                return false;
        }
    }

    public bool Drag(SKPoint point)
    {
        if (Grab is not { } grab)
        {
            return false;
        }

        Position = new SKPoint(point.X - grab.X, point.Y - grab.Y);

        Invalidate();

        return true;
    }

    public bool Release()
    {
        var isDragging = Grab is not null;

        Grab = null;

        return isDragging;
    }

    public TraceIndicatorHit? GetHit(SKPoint point)
    {
        if (Layout is not { } layout)
        {
            return null;
        }

        if (layout.Next is { } next && next.Contains(point))
        {
            return TraceIndicatorHit.Next;
        }

        if (layout.Previous is { } previous && previous.Contains(point))
        {
            return TraceIndicatorHit.Previous;
        }

        if (layout.Close.Contains(point))
        {
            return TraceIndicatorHit.Close;
        }

        return layout.Callout.Contains(point) ? TraceIndicatorHit.Body : null;
    }

    public void Draw<TTarget>(SKCanvas canvas, SKRect area, List<TraceIndicatorAnchor> anchors, TraceIndicatorState<TTarget> state)
    {
        Layout = null;

        if (state.Indicator is not { } indicator || state.CurrentStep is not { } step)
        {
            Text.Visibility = Visibility.Collapsed;

            return;
        }

        var stepCount = indicator.Steps.Length;

        var font = Paints.Font;

        var textWidth = TextSize.Width + CloseSize + Padding;

        var isLast = state.Step == stepCount - 1;

        var button = step.HasNext ? NextLabel : isLast && stepCount > 1 ? FinishLabel : null;

        var buttonWidth = button is null ? 0 : font.MeasureText(button) + ButtonPadding * 2;

        var back = state.Step > 0 ? PreviousLabel : null;

        var backWidth = back is null ? 0 : font.MeasureText(back) + ButtonPadding * 2;

        var buttonsWidth = buttonWidth + backWidth + (button is not null && back is not null ? Gap : 0);

        var counter = stepCount > 1 ? $"{state.Step + 1} of {stepCount}" : null;

        var counterWidth = counter is null ? 0 : font.MeasureText(counter) + Gap;

        var footer = button is not null || back is not null || counter is not null ? ButtonHeight + Gap : 0;

        var size = new SKSize(Math.Max(textWidth, counterWidth + buttonsWidth) + Padding * 2, TextSize.Height + Padding * 2 + footer);

        var placed = TraceIndicatorLayout.GetDefault(size, [.. anchors.Select(a => a.Target)], area, Gap, ArrowLength);

        var callout = SnapToPixels(Position is { } position ? TraceIndicatorLayout.Keep(position, size, area) : placed);

        canvas.Save();

        canvas.ClipRect(area);

        var arrows = new List<(SKPoint From, SKPoint To, string? Label)>(anchors.Count);

        foreach (var anchor in anchors)
        {
            if (TraceIndicatorLayout.GetArrow(callout, anchor.Target, Padding) is var (from, to))
            {
                arrows.Add((from, to, anchor.Label));
            }
        }

        canvas.SaveLayer(Paints.ArrowShadow);

        foreach (var (from, to, _) in arrows)
        {
            DrawArrow(canvas, from, to);
        }

        canvas.Restore();

        foreach (var (from, to, label) in arrows)
        {
            if (label is { Length: > 0 })
            {
                DrawLabel(canvas, label, to, to.Y >= from.Y, area);
            }
        }

        canvas.DrawRect(callout, Paints.Fill);

        canvas.DrawRect(GetBorder(callout), Paints.Edge);

        Text.Translation = new Vector3(callout.Left + Padding, callout.Top + Padding, 0);

        Text.Visibility = Visibility.Visible;

        var close = DrawClose(canvas, callout);

        if (counter is not null)
        {
            canvas.DrawText(counter,
                            callout.Left + Padding,
                            GetBaseline(font, callout.Bottom - Padding - (ButtonHeight + LineHeight) / 2),
                            SKTextAlign.Left,
                            font,
                            Paints.Label);
        }

        var right = callout.Right - Padding;

        SKRect? next = null;

        if (button is not null)
        {
            next = DrawButton(canvas, button, right - buttonWidth, buttonWidth, callout);

            right -= buttonWidth + Gap;
        }

        SKRect? previous = back is null ? null : DrawButton(canvas, back, right - backWidth, backWidth, callout);

        canvas.Restore();

        Layout = new CalloutLayout(callout, close, next, previous);
    }

    public void Dispose()
    {
        Text.SizeChanged -= OnTextSizeChanged;

        PathBuilder.Dispose();

        Paints.Dispose();
    }

    private SKRect DrawButton(SKCanvas canvas, string text, float left, float width, SKRect callout)
    {
        var font = Paints.Font;

        var area = SnapToPixels(SKRect.Create(left, callout.Bottom - Padding - ButtonHeight, width, ButtonHeight));

        canvas.DrawRect(area, Paints.Button);

        canvas.DrawText(text,
                        area.MidX,
                        GetBaseline(font, area.Top + (ButtonHeight - LineHeight) / 2),
                        SKTextAlign.Center,
                        font,
                        Paints.ButtonText);

        return area;
    }

    private void OnTextSizeChanged(object sender, SizeChangedEventArgs e)
    {
        TextSize = GetSize(e.NewSize);

        Invalidate();
    }

    private void DrawArrow(SKCanvas canvas, SKPoint from, SKPoint to)
    {
        var length = SKPoint.Distance(from, to);

        if (length < 1)
        {
            return;
        }

        var directionX = (to.X - from.X) / length;

        var directionY = (to.Y - from.Y) / length;

        var baseX = to.X - directionX * ArrowHead;

        var baseY = to.Y - directionY * ArrowHead;

        if (length > ArrowHead)
        {
            canvas.DrawLine(from.X, from.Y, baseX + directionX, baseY + directionY, Paints.Arrow);
        }

        PathBuilder.MoveTo(to);

        PathBuilder.LineTo(baseX - directionY * ArrowHead / 2, baseY + directionX * ArrowHead / 2);

        PathBuilder.LineTo(baseX + directionY * ArrowHead / 2, baseY - directionX * ArrowHead / 2);

        PathBuilder.Close();

        using var head = PathBuilder.Detach();

        canvas.DrawPath(head, Paints.Head);
    }

    private void DrawLabel(SKCanvas canvas, string label, SKPoint at, bool isAbove, SKRect area)
    {
        var font = Paints.Font;

        var textWidth = font.MeasureText(label) + Padding;

        var left = Math.Clamp(at.X + ArrowHead, area.Left, Math.Max(area.Left, area.Right - textWidth));

        var top = isAbove ? at.Y - LineHeight - ArrowHead : at.Y + ArrowHead;

        canvas.DrawRect(SKRect.Create(left, top, textWidth, LineHeight), Paints.LabelBackground);

        canvas.DrawText(label, left + Padding / 2, GetBaseline(font, top), SKTextAlign.Left, font, Paints.Label);
    }

    private SKRect DrawClose(SKCanvas canvas, SKRect callout)
    {
        var right = callout.Right - Padding;

        var top = callout.Top + Padding;

        canvas.DrawLine(right - CloseSize, top, right, top + CloseSize, Paints.Cross);

        canvas.DrawLine(right, top, right - CloseSize, top + CloseSize, Paints.Cross);

        var centreX = right - CloseSize / 2;

        var centreY = top + CloseSize / 2;

        return SKRect.Create(centreX - CloseHit / 2, centreY - CloseHit / 2, CloseHit, CloseHit);
    }

    private static SKSize GetSize(Size size) => new((float)Math.Ceiling(size.Width), (float)Math.Ceiling(size.Height));

    private static SKRect SnapToPixels(SKRect rect)
        => new(MathF.Round(rect.Left), MathF.Round(rect.Top), MathF.Round(rect.Right), MathF.Round(rect.Bottom));

    private static SKRect GetBorder(SKRect rect) => new(rect.Left + 0.5f, rect.Top + 0.5f, rect.Right - 0.5f, rect.Bottom - 0.5f);

    private static float GetBaseline(SKFont font, float top)
    {
        var metrics = font.Metrics;

        return top + (LineHeight - (metrics.Descent - metrics.Ascent)) / 2 - metrics.Ascent;
    }

    private sealed record CalloutLayout(SKRect Callout, SKRect Close, SKRect? Next, SKRect? Previous);
}

internal readonly record struct TraceIndicatorAnchor(SKRect Target, string? Label);
