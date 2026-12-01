using System;
using System.Linq;
using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Indicator;

internal static class TraceIndicatorLayout
{
    public static SKRect GetDefault(SKSize size, SKRect[] targets, SKRect area, float gap, float arrow)
    {
        var centred = SKRect.Create(area.MidX - size.Width / 2, area.MidY - size.Height / 2, size.Width, size.Height);

        var kept = Keep(new SKPoint(centred.Left, centred.Top), size, area);

        if (!targets.Any(t => Covers(kept, t)))
        {
            return kept;
        }

        return Place(size, targets, area, gap, arrow).Callout;
    }

    public static bool Covers(SKRect callout, SKRect target)
        => target.Right >= callout.Left && target.Left <= callout.Right && target.Top <= callout.Bottom && target.Bottom >= callout.Top;

    public static (SKRect Callout, bool IsAbove) Place(SKSize size, SKRect[] targets, SKRect area, float gap, float arrow)
    {
        var centre = targets.Average(t => t.MidX);

        var left = Math.Clamp(centre - size.Width / 2, area.Left + gap, Math.Max(area.Left + gap, area.Right - size.Width - gap));

        var above = targets.Min(t => t.Top) - arrow - size.Height;

        if (above >= area.Top + gap)
        {
            return (SKRect.Create(left, above, size.Width, size.Height), true);
        }

        var below = Math.Min(targets.Max(t => t.Bottom) + arrow, area.Bottom - size.Height - gap);

        return (SKRect.Create(left, Math.Max(area.Top + gap, below), size.Width, size.Height), false);
    }

    public static SKRect Keep(SKPoint position, SKSize size, SKRect area)
    {
        var left = Math.Clamp(position.X, area.Left, Math.Max(area.Left, area.Right - size.Width));

        var top = Math.Clamp(position.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height));

        return SKRect.Create(left, top, size.Width, size.Height);
    }

    public static (SKPoint From, SKPoint To)? GetArrow(SKRect callout, SKRect target, float inset)
    {
        var targetX = target.Width > 2 * inset ? Math.Clamp(callout.MidX, target.Left + inset, target.Right - inset) : target.MidX;

        var x = Math.Clamp(targetX, callout.Left + inset, Math.Max(callout.Left + inset, callout.Right - inset));

        if (callout.Bottom <= target.Top)
        {
            return (new SKPoint(x, callout.Bottom), new SKPoint(targetX, target.Top));
        }

        if (callout.Top >= target.Bottom)
        {
            return (new SKPoint(x, callout.Top), new SKPoint(targetX, target.Bottom));
        }

        var middle = target.MidY;

        var y = Math.Clamp(middle, callout.Top + inset, Math.Max(callout.Top + inset, callout.Bottom - inset));

        if (target.Right < callout.Left)
        {
            return (new SKPoint(callout.Left, y), new SKPoint(target.Right, middle));
        }

        if (target.Left > callout.Right)
        {
            return (new SKPoint(callout.Right, y), new SKPoint(target.Left, middle));
        }

        return null;
    }
}
