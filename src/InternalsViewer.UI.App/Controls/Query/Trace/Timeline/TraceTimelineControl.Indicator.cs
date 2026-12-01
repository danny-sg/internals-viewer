using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;
using SkiaSharp;
using Windows.Foundation;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Timeline;

public sealed partial class TraceTimelineControl
{
    public TraceIndicator<TraceIndicatorTarget>? Indicator => _indicator.Indicator;

    public int IndicatorStep => _indicator.Step;

    public void ShowIndicator(TraceIndicator<TraceIndicatorTarget> indicator) => _indicator.Show(indicator);

    public bool CloseIndicator(TraceIndicatorClose reason) => _indicator.Close(reason);

    public Task<TraceIndicatorResult>? GetIndicatorClose(Guid id) => _indicator.GetClose(id);

    private void OnIndicatorStepChanged(object? sender, TraceIndicatorStep<TraceIndicatorTarget> step)
    {
        _indicatorOverlay.SetText(step.Comment);

        RevealIndicator(step);

        _canvas.Invalidate();
    }

    private void OnIndicatorClosed(object? sender, TraceIndicatorClose reason)
    {
        _indicatorOverlay.Close(reason == TraceIndicatorClose.Next);

        _canvas.Invalidate();
    }

    private void RevealIndicator(TraceIndicatorStep<TraceIndicatorTarget> step)
    {
        double? start = null;

        double? end = null;

        FlameHit? firstHit = null;

        foreach (var target in step.Targets)
        {
            if (RevealSpan(target.Node, target.CallIndex) is not { } span)
            {
                continue;
            }

            var from = TraceScale.GetValue(span.From, _axis);

            var to = TraceScale.GetValue(span.To, _axis);

            start = Math.Min(start ?? from, from);

            end = Math.Max(end ?? to, to);

            firstHit ??= _visible is { } visible ? FindCall(visible, target.Node, target.CallIndex) : null;
        }

        if (firstHit is { } hit)
        {
            BringIntoView(hit);
        }

        if (start is { } first && end is { } last)
        {
            ZoomTo(first, last);
        }

        if (step.Playhead is { } point)
        {
            StopPlay();

            PlacePlayhead(TraceScale.GetValue(point, _axis));
        }
    }

    private bool PressIndicator(SKPoint point) => _indicatorOverlay.Press(point, _indicator);

    private bool DragIndicator(SKPoint point) => _indicatorOverlay.Drag(point);

    private bool ReleaseIndicator() => _indicatorOverlay.Release();

    private TraceIndicatorHit? GetIndicatorHit(SKPoint point) => _indicatorOverlay.GetHit(point);

    private void DrawIndicator(SKCanvas canvas, int width, int height)
    {
        if (_indicator.CurrentStep is not { } step || !ShowFlameChart)
        {
            _indicatorOverlay.Hide();

            return;
        }

        var area = new SKRect(0, ContentTop, width, height - BandHeight);

        var anchors = area.Height > 0 ? GetIndicatorAnchors(step, area, width) : [];

        if (anchors.Count == 0)
        {
            _indicatorOverlay.Hide();

            return;
        }

        _indicatorOverlay.Draw(canvas, area, anchors, _indicator);
    }

    private List<TraceIndicatorAnchor> GetIndicatorAnchors(TraceIndicatorStep<TraceIndicatorTarget> step, SKRect area, int width)
    {
        var anchors = new List<TraceIndicatorAnchor>(step.Targets.Length);

        var pixelsPerUnit = PixelsPerUnit(width);

        foreach (var target in step.Targets)
        {
            if (GetCall(target.Node, target.CallIndex) is not { } marked)
            {
                continue;
            }

            var left = (float)((TraceScale.GetValue(marked.Span.From, _axis) - _viewStart) * pixelsPerUnit);

            var right = (float)((TraceScale.GetValue(marked.Span.To, _axis) - _viewStart) * pixelsPerUnit);

            var x = Math.Clamp((Math.Max(left, 0) + Math.Min(right, width)) / 2, 0, width);

            var top = GetMarkedTop(marked) is { } rowTop ? Math.Clamp(rowTop, area.Top, area.Bottom) : area.Top;

            var bottom = Math.Min(top + _rowHeight, area.Bottom);

            anchors.Add(new TraceIndicatorAnchor(new SKRect(x, top, x, bottom), target.Label));
        }

        return anchors;
    }

    private static SKPoint ToSkPoint(Point point) => new((float)point.X, (float)point.Y);
}
