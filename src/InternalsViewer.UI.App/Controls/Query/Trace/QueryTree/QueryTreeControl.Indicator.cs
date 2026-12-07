using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using SkiaSharp;
using Windows.Foundation;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

public sealed partial class QueryTreeControl
{
    private TraceIndicatorState<QueryTreeIndicatorTarget>? Indicator { get; set; }

    private bool IsRevealPending { get; set; }

    public void SetIndicator(TraceIndicatorState<QueryTreeIndicatorTarget>? indicator)
    {
        if (ReferenceEquals(indicator, Indicator))
        {
            return;
        }

        if (Indicator is { } previous)
        {
            previous.StepChanged -= OnIndicatorStepChanged;

            previous.Closed -= OnIndicatorClosed;
        }

        Indicator = indicator;

        IndicatorOverlay.Close(false);

        if (indicator is not null)
        {
            indicator.StepChanged += OnIndicatorStepChanged;

            indicator.Closed += OnIndicatorClosed;

            if (indicator.CurrentStep is { } step)
            {
                IndicatorOverlay.SetText(step.Comment);

                RevealIndicator(step);
            }
        }

        TreeCanvas.Invalidate();
    }

    private void OnIndicatorStepChanged(object? sender, TraceIndicatorStep<QueryTreeIndicatorTarget> step)
    {
        IndicatorOverlay.SetText(step.Comment);

        RevealIndicator(step);

        IsRevealPending = step.Playhead is not null;

        TreeCanvas.Invalidate();
    }

    private void OnIndicatorClosed(object? sender, TraceIndicatorClose reason)
    {
        IndicatorOverlay.Close(reason == TraceIndicatorClose.Next);

        IsRevealPending = false;

        TreeCanvas.Invalidate();
    }

    private void RevealPendingIndicator()
    {
        if (!IsRevealPending || Indicator?.CurrentStep is not { } step)
        {
            return;
        }

        IsRevealPending = false;

        RevealIndicator(step);
    }

    private void RevealIndicator(TraceIndicatorStep<QueryTreeIndicatorTarget> step)
    {
        if (Scene is not { } scene)
        {
            return;
        }

        var targets = step.Targets.Select(t => GetTargetRect(scene, t))
                                  .OfType<SKRect>()
                                  .Where(r => !scene.IsInPinnedBand(r.Top))
                                  .ToList();

        if (targets.Count == 0)
        {
            return;
        }

        var bounds = targets.Aggregate(SKRect.Union);

        var zoom = Viewport.Zoom;

        var visible = SKRect.Create(Viewport.OffsetX / zoom,
                                    Viewport.OffsetY / zoom,
                                    (float)TreeCanvas.ActualWidth / zoom,
                                    (float)TreeCanvas.ActualHeight / zoom);

        if (visible.Contains(bounds))
        {
            return;
        }

        var isFitting = bounds.Width * zoom <= TreeCanvas.ActualWidth - 2 * FocusMargin
                        && bounds.Height * zoom <= TreeCanvas.ActualHeight - 2 * FocusMargin;

        var isMoved = isFitting
            ? Viewport.CentreOn(new SKPoint(bounds.MidX, bounds.MidY))
            : Viewport.SetOffset(targets[0].Left * zoom - FocusMargin, targets[0].Top * zoom - FocusMargin);

        if (isMoved)
        {
            SyncScrollBars();
        }
    }

    private void DrawIndicator(SKCanvas canvas, QueryTreeScene scene)
    {
        var area = new SKRect(0, 0, (float)TreeCanvas.ActualWidth, (float)TreeCanvas.ActualHeight);

        if (Indicator is not { CurrentStep: { } step } indicator || area.Width <= 0 || area.Height <= 0)
        {
            IndicatorOverlay.Hide();

            return;
        }

        var zoom = Viewport.Zoom;

        var anchors = new List<TraceIndicatorAnchor>(step.Targets.Length);

        foreach (var target in step.Targets)
        {
            if (GetTargetRect(scene, target) is { } rect)
            {
                var (offsetX, offsetY) = scene.IsInPinnedBand(rect.Top) ? (0f, 0f) : (Viewport.OffsetX, Viewport.OffsetY);

                var shown = new SKRect(rect.Left * zoom - offsetX,
                                       rect.Top * zoom - offsetY,
                                       rect.Right * zoom - offsetX,
                                       rect.Bottom * zoom - offsetY);

                anchors.Add(new TraceIndicatorAnchor(shown, target.Label));
            }
        }

        canvas.Save();

        canvas.Scale((float)TreeCanvas.Dpi);

        IndicatorOverlay.Draw(canvas, area, anchors, indicator);

        canvas.Restore();
    }

    private static SKRect? GetTargetRect(QueryTreeScene scene, QueryTreeIndicatorTarget target)
    {
        if (scene.Nodes.FirstOrDefault(n => n.Id == target.Node) is not { } node)
        {
            return null;
        }

        var left = (float)node.X;

        var right = (float)(node.X + node.Width);

        if (target.Row >= 0 && target.Row < node.Rows.Count)
        {
            var top = (float)(node.Y + node.RowsTop + target.Row * QueryTreeNode.RowHeight);

            return new SKRect(left, top, right, top + RowHeight);
        }

        return new SKRect(left, (float)node.Y, right, (float)(node.Y + node.Height));
    }

    private static SKPoint ToSkPoint(Point point) => new((float)point.X, (float)point.Y);
}
