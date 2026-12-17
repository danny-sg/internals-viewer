using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Controls.Query.Timeline;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using SkiaSharp.Views.Windows;
using SkiaSharp;
using static InternalsViewer.UI.App.Controls.Query.Trace.QueryTree.QueryTreeTextMeasurer;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

public sealed partial class QueryTreeControl
{
    private const string ExpressionIcon = "ComputeScalar";

    private const string ExpressionIconPart = "Calculator";

    private const float HeaderHeight = (float)QueryTreeNode.HeaderHeight;

    private const float RowHeight = (float)QueryTreeNode.RowHeight;

    private const float RowBaseline = 14.5f;

    private const float NameBaseline = 15;

    private const float DetailBaseline = 37.5f;

    private const float StageBaselineShift = 0.35f;

    private const float DetailZoom = 0.6f;

    private const float MinimumTextSize = 5;

    private const float MarkWidth = 3;

    private const float HighlightWidth = 2;

    private const float BadgeTop = 4.5f;

    private const float BadgeHeight = 13;

    private const float BadgeBaseline = 14.5f;

    private const float BadgeRadius = 3;

    private const float LabelSize = 11;

    private const byte DimmedAlpha = 0x80;

    private const byte ResizeFillAlpha = 0x20;

    private const float TrimTolerance = 0.5f;

    private const float LabelBaselineShift = 0.35f;

    private const float LabelInset = 2;

    private const float TabIconWidth = 9;

    private const float TabIconHeight = 7;

    private const float TabIconTabWidth = 4;

    private const float TabIconTabHeight = 2;

    private const string Ellipsis = "\u2026";

    private const float StepWidthShare = 0.9f;

    private const int TrimmedLimit = 20000;

    private const float ActivityBandHeight = 4;

    private const float LifetimeHeight = (float)QueryTreeNode.ActivityHeight - ActivityBandHeight;

    private Dictionary<(string Text, float Size, float Width), string> Trimmed { get; } = [];

    private SKColor?[] MarkColumns { get; set; } = [];

    private List<(int Depth, float Left)> ElementCells { get; } = [];

    private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;

        canvas.Clear(SKColors.Transparent);

        if (Scene is not { } scene)
        {
            IndicatorOverlay.Hide();

            return;
        }

        if (IsThemeDirty)
        {
            ApplyTheme();

            IsThemeDirty = false;
        }

        var view = GetView();

        if (GetPinnedBand() is { } band)
        {
            var bottom = MathF.Round(view.Pinned.ToY(scene.PinnedBandHeight));

            var (width, height) = (view.Width * view.Scale, view.Height * view.Scale);

            canvas.Save();

            canvas.ClipRect(new SKRect(0, bottom, width, height));

            DrawScene(canvas, band.Tree, view);

            canvas.Restore();

            canvas.Save();

            canvas.ClipRect(new SKRect(0, 0, width, bottom));

            DrawPinnedBand(canvas, band.Band, view.Pinned);

            DrawScene(canvas, band.Band, view.Pinned);

            canvas.Restore();
        }
        else
        {
            DrawScene(canvas, scene, view);
        }

        if (ResizeNode is { } resized)
        {
            DrawResize(canvas, resized, GetView(resized));
        }

        DrawIndicator(canvas, scene);
    }

    private void DrawScene(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        DrawContainers(canvas, scene, view);

        DrawLines(canvas, scene, view);

        DrawArrows(canvas, scene, view);

        DrawDataPaths(canvas, scene, view);

        DrawRoute(canvas, scene, view);

        DrawFlows(canvas, scene, view);

        if (HoveredNode is { } hovered)
        {
            DrawConnections(canvas, scene, hovered, view);
        }

        foreach (var connection in GetMarkedConnections())
        {
            if (FindConnection(scene, connection) is { } shown)
            {
                DrawConnection(canvas, scene, shown, view);
            }
        }

        DrawContainerHeaders(canvas, scene, view);

        DrawLabels(canvas, scene, view);

        foreach (var node in scene.Nodes)
        {
            if (view.IsVisible(node) && node is not { IsContainerCollapsed: true, Operator: not null })
            {
                DrawNode(canvas, node, scene, view);
            }
        }

        DrawSelection(canvas, scene, view);
    }

    private void DrawResize(SKCanvas canvas, QueryTreeNode node, SceneView view)
    {
        var rect = GetNodeRect(node, view);

        rect.Right = MathF.Round(view.ToX(node.X + ResizeWidth));

        Paints.Fill.Color = Paints.Accent.WithAlpha(ResizeFillAlpha);

        canvas.DrawRect(rect, Paints.Fill);

        Paints.SetDotted(view.Thickness);

        Paints.DottedStroke.Color = Paints.Accent;

        canvas.DrawRect(rect, Paints.DottedStroke);
    }

    private void DrawPinnedBand(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        if (scene.PinnedBandHeight <= 0)
        {
            return;
        }

        Paints.Fill.Color = Paints.PinnedBand;

        canvas.DrawRect(new SKRect(0,
                                   MathF.Round(view.ToY(0)),
                                   MathF.Ceiling(view.Width * view.Scale),
                                   MathF.Round(view.ToY(scene.PinnedBandHeight))),
                        Paints.Fill);
    }

    private void DrawContainers(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        foreach (var container in scene.Containers)
        {
            Paints.Fill.Color = GetContainerFill(container);

            canvas.DrawRect(new SKRect(MathF.Round(view.ToX(container.X)),
                                       MathF.Round(view.ToY(container.Y)),
                                       MathF.Round(view.ToX(container.X + container.Width)),
                                       MathF.Round(view.ToY(container.Y + container.Height))),
                            Paints.Fill);
        }

        foreach (var container in scene.Containers)
        {
            if (container.IsHeaderVertical)
            {
                DrawVerticalHeader(canvas, container, view);
            }
        }
    }

    private SKColor GetContainerFill(QueryTreeContainer container)
        => container.IsPanel
            ? Paints.Panel
            : container.Colour is { } colour
                ? new SKColor(colour.R, colour.G, colour.B, colour.A)
                : Paints.Container;

    private void DrawContainerHeaders(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        var unit = view.Zoom * view.Scale;

        foreach (var container in scene.Containers)
        {
            if (container.Operator is not { } name || container.IsHeaderVertical)
            {
                continue;
            }

            var rect = new SKRect(MathF.Round(view.ToX(container.X)),
                                  MathF.Round(view.ToY(container.HeaderTop)),
                                  MathF.Round(view.ToX(container.HeaderRight)),
                                  MathF.Round(view.ToY(container.HeaderTop + QueryTreeNode.OperatorHeight)));

            Paints.Fill.Color = GetContainerFill(container);

            canvas.DrawRect(rect, Paints.Fill);

            Paints.Fill.Color = Paints.ContainerHeader;

            canvas.DrawRect(rect, Paints.Fill);

            var space = QueryTreeNode.ChevronSpace + ChevronMargin;

            if (NameSize * unit >= MinimumTextSize * view.Scale)
            {
                var nameRect = rect;

                var right = rect.Right - (float)GetContainerHeaderInset(container) * unit;

                if (container.Watch is { } watch)
                {
                    var isHovered = HoveredContainerHeader == container.Node;

                    DrawBreakpoint(canvas, watch, isHovered, right, rect.MidY, unit, GetContainerFill(container));

                    right -= HeaderBreakpointSpace * unit;

                    nameRect.Right = right;
                }

                if (container.Badge is { } badge)
                {
                    nameRect.Right = DrawContainerBadge(canvas, badge, right, rect.Width * BadgeShare, rect.MidY, unit);
                }

                var font = container.IsSubHeader ? Paints.SubHeaderFont : Paints.OperatorFont;

                DrawOperator(canvas, container.OperatorIcon, name, nameRect, font, unit);
            }

            if (container.IsInTab)
            {
                DrawTabIcon(canvas, rect.Right, rect.MidY, space, unit);
            }
            else if (container.Toggle is not null)
            {
                DrawContainerChevron(canvas, container, rect.Right, rect.MidY, space, unit);
            }
        }
    }

    private void DrawVerticalHeader(SKCanvas canvas, QueryTreeContainer container, SceneView view)
    {
        var unit = view.Zoom * view.Scale;

        var rect = new SKRect(MathF.Round(view.ToX(container.X)),
                              MathF.Round(view.ToY(container.HeaderTop)),
                              MathF.Round(view.ToX(container.X + container.Width)),
                              MathF.Round(view.ToY(container.HeaderTop + container.HeaderHeight)));

        Paints.Fill.Color = Paints.ContainerHeader;

        canvas.DrawRect(rect, Paints.Fill);

        var space = QueryTreeNode.ChevronSpace + ChevronMargin;

        var cell = (float)QueryTreeNode.OperatorHeight * unit;

        var right = rect.MidX + (float)space * unit / 2;

        if (container.IsInTab)
        {
            DrawTabIcon(canvas, right, rect.Top + cell / 2, space, unit);
        }
        else if (container.Toggle is not null)
        {
            DrawContainerChevron(canvas, container, right, rect.Top + cell / 2, space, unit);
        }

        if (container.Operator is not { } name || NameSize * unit < MinimumTextSize * view.Scale)
        {
            return;
        }

        var top = rect.Top + cell;

        if (container.OperatorIcon is { } icon)
        {
            var size = (float)QueryTreeNode.IconSize * unit;

            DrawIcon(canvas, icon, rect.MidX - size / 2, top + size / 2, size);

            top += size;
        }

        using var restore = new SKAutoCanvasRestore(canvas);

        canvas.Translate(rect.Right, rect.Top);

        canvas.RotateDegrees(90);

        var header = new SKRect(top - rect.Top, 0, rect.Height, rect.Width);

        DrawOperator(canvas, null, name, header, Paints.SubHeaderFont, unit);
    }

    private void DrawContainerChevron(SKCanvas canvas, QueryTreeContainer container, float right, float middle, double space, float unit)
    {
        if (container.IsSubHeader)
        {
            DrawChevron(canvas, right, middle, space, container.IsCollapsed ? 1 : -1, 0, unit);
        }
        else
        {
            DrawChevron(canvas, right, middle, space, 0, container.IsCollapsed ? -1 : 1, unit);
        }
    }

    private void DrawLabels(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        var unit = view.Zoom * view.Scale;

        if (LabelSize * unit < MinimumTextSize * view.Scale)
        {
            return;
        }

        Paints.DetailFont.Size = LabelSize * unit;

        foreach (var label in scene.Labels)
        {
            var rect = new SKRect(MathF.Round(view.ToX(label.X)),
                                  MathF.Round(view.ToY(label.Y)),
                                  MathF.Round(view.ToX(label.X + label.Width)),
                                  MathF.Round(view.ToY(label.Y + label.Height)));

            Paints.TextPaint.Color = scene.IsInPinnedBand(label.Y + label.Height / 2) ? Paints.PinnedBandText : Paints.Text;

            var (x, align) = label.Align switch
            {
                GraphLabelAlign.Left => (rect.Left + LabelInset * unit, SKTextAlign.Left),
                GraphLabelAlign.Right => (rect.Right - LabelInset * unit, SKTextAlign.Right),
                _ => (rect.MidX, SKTextAlign.Center)
            };

            canvas.DrawText(label.Text,
                            x,
                            MathF.Round(rect.MidY + LabelSize * unit * LabelBaselineShift),
                            align,
                            Paints.DetailFont,
                            Paints.TextPaint);
        }
    }

    private bool IsDimmed => SelectedConnection is not null || SelectedRoute.Boxes.Count > 0;

    private SKColor Dim(SKColor colour, bool isIdle = false) => IsDimmed || isIdle ? colour.WithAlpha(DimmedAlpha) : colour;

    private void DrawArrows(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        foreach (var connection in scene.Connections)
        {
            if (!IsData(connection))
            {
                DrawArrows(canvas, scene, connection, view, view.Thickness, Dim(Paints.Line, scene.Lineage.IsIdle(connection)));
            }
        }
    }

    private void DrawArrows(SKCanvas canvas,
                            QueryTreeScene scene,
                            GraphConnection connection,
                            SceneView view,
                            float thickness,
                            SKColor colour,
                            bool isRoute = false)
    {
        if (!isRoute && !IsData(connection))
        {
            return;
        }

        var arrow = Flow.GetArrow(connection.Source, connection.Target, connection.From, connection.To, isRoute);

        DrawArrow(canvas, scene.GetArrowLine(connection, arrow), view, thickness, colour);
    }

    private void DrawArrow(SKCanvas canvas, GraphLine? line, SceneView view, float thickness, SKColor colour)
    {
        if (line is not { } lead || !view.IsVisible(lead))
        {
            return;
        }

        Paints.Shape.Color = colour;

        DrawArrow(canvas, lead.X1, lead.Y1, lead.X2, lead.Y2, view, thickness);
    }

    private void DrawArrow(SKCanvas canvas, double fromX, double fromY, double toX, double toY, SceneView view, float thickness)
    {
        var unit = view.Zoom * view.Scale;

        var (dx, dy) = ((float)Math.Sign(toX - fromX), (float)Math.Sign(toY - fromY));

        var (x, y) = (view.SnapX(toX, thickness), view.SnapY(toY, thickness));

        var lead = Math.Abs(toX - fromX) + Math.Abs(toY - fromY);

        var length = (float)Math.Min(GraphConnection.ArrowLength, lead) * unit;

        var half = (float)GraphConnection.ArrowHalfWidth * unit;

        var builder = Paints.PathBuilder;

        builder.MoveTo(x, y);

        builder.LineTo(x - dx * length - dy * half, y - dy * length + dx * half);

        builder.LineTo(x - dx * length + dy * half, y - dy * length - dx * half);

        builder.Close();

        using var path = builder.Detach();

        canvas.DrawPath(path, Paints.Shape);
    }

    private bool IsData(GraphConnection connection) => Flow.IsData(connection.Source, connection.Target);

    private void DrawLines(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        var thickness = view.Thickness;

        Paints.Stroke.StrokeWidth = thickness;

        Paints.SetDotted(thickness);

        Paints.Stroke.Color = Dim(Paints.Line, true);

        Paints.DottedStroke.Color = Dim(Paints.Line, true);

        DrawVisibleLines(canvas, scene, scene.IdleLines, view, thickness, Paints.Stroke, Paints.DottedStroke);

        Paints.Stroke.Color = Dim(Paints.Line);

        Paints.DottedStroke.Color = Dim(Paints.Line);

        var lines = scene.Lines.Where(l => !scene.IdleLines.Contains(l));

        DrawVisibleLines(canvas, scene, lines, view, thickness, Paints.Stroke, Paints.DottedStroke);

        foreach (var connection in scene.Connections)
        {
            if (!connection.IsOutput && !connection.IsCopy)
            {
                continue;
            }

            var colour = Dim(connection.IsCopy ? Paints.CopyLine : Paints.Output, scene.Lineage.IsIdle(connection));

            Paints.Stroke.Color = colour;

            Paints.DottedStroke.Color = colour;

            DrawVisibleLines(canvas, scene, connection.Lines, view, thickness, Paints.Stroke, Paints.DottedStroke);

            if (connection.IsCopy)
            {
                DrawArrow(canvas, scene.GetArrowLine(connection, GraphArrow.Target), view, thickness, colour);
            }
        }
    }

    private void DrawVisibleLines(SKCanvas canvas,
                                  QueryTreeScene scene,
                                  IEnumerable<GraphLine> lines,
                                  SceneView view,
                                  float thickness,
                                  SKPaint paint,
                                  SKPaint? dottedPaint = null)
    {
        foreach (var line in lines)
        {
            if (view.IsVisible(line))
            {
                DrawLine(canvas, scene, line, view, thickness, line.IsDotted && dottedPaint is not null ? dottedPaint : paint);
            }
        }
    }

    private static float GetHighlightThickness(SceneView view) => Math.Max(view.Thickness, MathF.Round(HighlightWidth * view.Scale));

    private void DrawLine(SKCanvas canvas,
                          QueryTreeScene scene,
                          GraphLine line,
                          SceneView view,
                          float thickness,
                          SKPaint paint)
    {
        var (x1, y1) = (view.SnapX(line.X1, thickness), view.SnapY(line.Y1, thickness));

        var (x2, y2) = (view.SnapX(line.X2, thickness), view.SnapY(line.Y2, thickness));

        var hops = scene.GetHops(line);

        if (hops.Length == 0)
        {
            canvas.DrawLine(x1, y1, x2, y2, paint);

            return;
        }

        var radius = (float)GraphHop.Radius * view.Zoom * view.Scale;

        var builder = Paints.PathBuilder;

        builder.MoveTo(Math.Min(x1, x2), y1);

        foreach (var hop in hops)
        {
            var (left, right) = (view.SnapX(hop.Left, thickness), view.SnapX(hop.Right, thickness));

            builder.LineTo(left, y1);

            if (hop.IsStep)
            {
                builder.ArcTo(new SKRect(left, y1 - radius, left + 2 * radius, y1 + radius), 180, 90, false);

                builder.LineTo(right - radius, y1 - radius);

                builder.ArcTo(new SKRect(right - 2 * radius, y1 - radius, right, y1 + radius), 270, 90, false);
            }
            else
            {
                builder.ArcTo(new SKRect(left, y1 - radius, right, y1 + radius), 180, 180, false);
            }
        }

        builder.LineTo(Math.Max(x1, x2), y1);

        using var path = builder.Detach();

        paint.IsAntialias = true;

        canvas.DrawPath(path, paint);

        paint.IsAntialias = false;
    }

    private void DrawConnections(SKCanvas canvas, QueryTreeScene scene, QueryTreeNode hovered, SceneView view)
    {
        var row = HoveredRow is { } found ? GetRowIndex(hovered, found) : -1;

        foreach (var connection in scene.Connections)
        {
            var isHovered = row >= 0
                ? connection.Source == hovered.Id && connection.Row == row
                : connection.Source == hovered.Id || connection.Target == hovered.Id;

            if (isHovered)
            {
                DrawConnection(canvas, scene, connection, view);
            }
        }
    }

    private void DrawDataPaths(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        if (!Flow.HasData)
        {
            return;
        }

        var thickness = view.Thickness;

        Paints.Stroke.StrokeWidth = thickness;

        Paints.SetDotted(thickness);

        foreach (var connection in scene.Connections.Where(IsData))
        {
            var colour = Dim(Paints.DataLine, scene.Lineage.IsIdle(connection));

            Paints.Stroke.Color = colour;

            Paints.DottedStroke.Color = colour;

            DrawVisibleLines(canvas, scene, connection.Lines, view, thickness, Paints.Stroke, Paints.DottedStroke);

            DrawArrows(canvas, scene, connection, view, thickness, colour);
        }
    }

    private void DrawRoute(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        if (SelectedRoute.Boxes.Count == 0)
        {
            return;
        }

        var thickness = GetHighlightThickness(view);

        Paints.HighlightStroke.StrokeWidth = thickness;

        var connections = scene.Connections.Where(c => SelectedRoute.IsOnRoute(c) && !SelectedRoute.IsObjectLink(c))
                                           .ToLookup(SelectedRoute.IsActual);

        Paints.HighlightStroke.Color = Paints.RouteSourceLine;

        DrawRouteLines(canvas, scene, view, thickness, connections[false]);

        Paints.HighlightStroke.Color = Paints.RouteLine;

        DrawRouteLines(canvas, scene, view, thickness, connections[true]);
    }

    private void DrawRouteLines(SKCanvas canvas,
                                QueryTreeScene scene,
                                SceneView view,
                                float thickness,
                                IEnumerable<GraphConnection> connections)
    {
        foreach (var connection in connections)
        {
            DrawHighlight(canvas, scene, connection, view, thickness, true);
        }
    }

    private void DrawFlows(SKCanvas canvas, QueryTreeScene scene, SceneView view)
    {
        if (FlowFades.Count == 0)
        {
            return;
        }

        var now = Environment.TickCount64;

        var thickness = GetHighlightThickness(view);

        Paints.HighlightStroke.StrokeWidth = thickness;

        Paints.HighlightStroke.Color = Paints.RouteSourceLine;

        DrawFlowLines(canvas, scene, view, thickness, now, false, false);

        Paints.HighlightStroke.Color = Paints.RouteLine;

        DrawFlowLines(canvas, scene, view, thickness, now, true, false);

        Paints.HighlightStroke.Color = Paints.CopyLine;

        DrawFlowLines(canvas, scene, view, thickness, now, false, true);
    }

    private void DrawFlowLines(SKCanvas canvas,
                               QueryTreeScene scene,
                               SceneView view,
                               float thickness,
                               long now,
                               bool isActual,
                               bool isCopy)
    {
        foreach (var connection in scene.Connections)
        {
            if (connection.Lines.Count == 0
                || !FlowFades.TryGetValue(GetFlowKey(connection), out var flash)
                || flash.IsCopy != isCopy
                || (!isCopy && flash.IsActual != isActual)
                || flash.Fade.GetOpacity(now) is not (> 0 and var opacity))
            {
                continue;
            }

            var isFading = opacity < 1;

            if (isFading)
            {
                Paints.Layer.Color = SKColors.Black.WithAlpha((byte)Math.Round(opacity * byte.MaxValue));

                canvas.SaveLayer(GetFlowBounds(connection, view, thickness), Paints.Layer);
            }

            DrawVisibleLines(canvas, scene, connection.Lines, view, thickness, Paints.HighlightStroke);

            DrawArrow(canvas, scene.GetArrowLine(connection, flash.Arrow), view, thickness, Paints.HighlightStroke.Color);

            if (isFading)
            {
                canvas.Restore();
            }
        }
    }

    private static SKRect GetFlowBounds(GraphConnection connection, SceneView view, float thickness)
    {
        var (left, top, right, bottom) = (float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);

        foreach (var line in connection.Lines)
        {
            left = Math.Min(left, Math.Min(view.ToX(line.X1), view.ToX(line.X2)));

            top = Math.Min(top, Math.Min(view.ToY(line.Y1), view.ToY(line.Y2)));

            right = Math.Max(right, Math.Max(view.ToX(line.X1), view.ToX(line.X2)));

            bottom = Math.Max(bottom, Math.Max(view.ToY(line.Y1), view.ToY(line.Y2)));
        }

        var margin = thickness + (float)(GraphConnection.ArrowLength + GraphHop.Radius) * view.Zoom * view.Scale;

        return new SKRect(left - margin, top - margin, right + margin, bottom + margin);
    }

    private IEnumerable<GraphConnection> GetMarkedConnections()
        => new[] { HoveredConnection, SelectedConnection }.OfType<GraphConnection>().Distinct();

    private SKColor GetRouteFill(long node) => SelectedRoute.Sourced.Contains(node) ? Paints.RouteSource : Paints.Route;

    private bool IsMarkedNode(QueryTreeNode node)
        => GetMarkedConnections().Any(c => c.Target == node.Id && c.TargetRow < 0 || c.Source == node.Id && c.Row < 0);

    private bool IsMarkedRow(QueryTreeNode node, int index)
        => GetMarkedConnections().Any(c => c.Source == node.Id && c.Row == index || c.Target == node.Id && c.TargetRow == index);

    private void DrawConnection(SKCanvas canvas, QueryTreeScene scene, GraphConnection connection, SceneView view)
    {
        var thickness = GetHighlightThickness(view);

        Paints.HighlightStroke.Color = Paints.Accent;

        Paints.HighlightStroke.StrokeWidth = thickness;

        DrawHighlight(canvas, scene, connection, view, thickness);
    }

    private void DrawHighlight(SKCanvas canvas,
                               QueryTreeScene scene,
                               GraphConnection connection,
                               SceneView view,
                               float thickness,
                               bool isRoute = false)
    {
        DrawVisibleLines(canvas, scene, connection.Lines, view, thickness, Paints.HighlightStroke);

        DrawArrows(canvas, scene, connection, view, thickness, Paints.HighlightStroke.Color, isRoute);
    }

    private static int GetRowIndex(QueryTreeNode node, QueryTreeRow row)
    {
        for (var index = 0; index < node.Rows.Count; index++)
        {
            if (ReferenceEquals(node.Rows[index], row))
            {
                return index;
            }
        }

        return -1;
    }

    private SceneView GetView()
        => new((float)TreeCanvas.Dpi,
               Viewport.Zoom,
               Viewport.OffsetX,
               Viewport.OffsetY,
               (float)TreeCanvas.ActualWidth,
               (float)TreeCanvas.ActualHeight);

    private SceneView GetView(QueryTreeNode node) => IsPinned(node) ? GetView().Pinned : GetView();

    private static SKRect GetNodeRect(QueryTreeNode node, SceneView view)
        => new(MathF.Round(view.ToX(node.X)),
               MathF.Round(view.ToY(node.Operator is null ? node.Y : node.Y + QueryTreeNode.OperatorHeight)),
               MathF.Round(view.ToX(node.X + node.Width)),
               MathF.Round(view.ToY(node.Y + node.Height)));

    private void DrawNode(SKCanvas canvas, QueryTreeNode node, QueryTreeScene scene, SceneView view)
    {
        var thickness = view.Thickness;

        var hasValues = scene.IsValueVisible;

        var rect = GetNodeRect(node, view);

        Paints.Fill.Color = node.IsStage ? Paints.Stage : Paints.Node;

        canvas.DrawRect(rect, Paints.Fill);

        RowColumns? columns = !node.IsStage && node.Rows.Count > 0
            ? Paints.Measurer.GetRowColumns(node, rect, view.Zoom * view.Scale)
            : null;

        if (columns is { } found)
        {
            DrawRowCells(canvas, node, rect, found, view.Zoom * view.Scale, thickness, hasValues);
        }
        else if (!node.IsStage && node.Detail.Length > 0)
        {
            var separator = MathF.Round(view.ToY(node.Y + node.ActivitySpace + HeaderHeight));

            Paints.Fill.Color = node.IsData && hasValues
                ? SelectedRoute.Route.Contains(node.Id) ? GetRouteFill(node.Id) : node.IsHeld ? Paints.Outside : Paints.Reference
                : Paints.Value;

            canvas.DrawRect(new SKRect(rect.Left, separator, rect.Right, rect.Bottom), Paints.Fill);

            Paints.Fill.Color = Paints.Border;

            canvas.DrawRect(new SKRect(rect.Left, separator, rect.Right, separator + thickness), Paints.Fill);
        }

        if (node.Activity is { } activity && view.Zoom >= DetailZoom)
        {
            DrawActivity(canvas, activity, rect.Left + thickness, rect.Top + thickness, rect.Right - thickness, view.Zoom * view.Scale);
        }

        var isHovered = ReferenceEquals(node, HoveredNode) || IsMarkedNode(node);

        if (isHovered)
        {
            Paints.Fill.Color = Paints.HoverFill;

            canvas.DrawRect(rect, Paints.Fill);
        }

        var borderColour = isHovered ? Paints.Accent : Paints.Border;

        var borderWidth = isHovered ? thickness * 2 : thickness;

        var border = (node.IsIdle || node.IsEmpty || !hasValues) && !isHovered ? Paints.DottedStroke : Paints.Stroke;

        border.Color = borderColour;

        border.StrokeWidth = borderWidth;

        var inset = borderWidth / 2;

        canvas.DrawRect(new SKRect(rect.Left + inset, rect.Top + inset, rect.Right - inset, rect.Bottom - inset), border);

        if (node.IsActive)
        {
            Paints.Fill.Color = Paints.Accent;

            canvas.DrawRect(new SKRect(rect.Left, rect.Top, rect.Left + MathF.Round(MarkWidth * view.Scale), rect.Bottom), Paints.Fill);
        }

        DrawText(canvas, node, rect, view, columns, hasValues);
    }

    private void DrawActivity(SKCanvas canvas, QueryTreeActivity activity, float left, float top, float right, float unit)
    {
        var width = right - left;

        if (width <= 0)
        {
            return;
        }

        var bandBottom = top + Math.Max(1, MathF.Round(ActivityBandHeight * unit));

        var lineBottom = bandBottom + Math.Max(1, MathF.Round(LifetimeHeight * unit));

        Paints.Fill.Color = Paints.Progress;

        canvas.DrawRect(new SKRect(left, bandBottom, right, lineBottom), Paints.Fill);

        foreach (var span in activity.Spans)
        {
            var from = left + MathF.Round((float)span.Start * width);

            var to = Math.Max(from + 1, left + MathF.Round((float)span.End * width));

            Paints.Fill.Color = span.Colour is { } found ? new SKColor(found.R, found.G, found.B, found.A) : Paints.Active;

            canvas.DrawRect(new SKRect(from, bandBottom, to, lineBottom), Paints.Fill);
        }

        Paints.Fill.Color = Paints.Progress;

        canvas.DrawRect(new SKRect(left, top, left + MathF.Round((float)Progress * width), bandBottom), Paints.Fill);

        var columns = (int)width;

        if (activity.Marks.Length == 0 || columns <= 0)
        {
            return;
        }

        if (MarkColumns.Length < columns)
        {
            MarkColumns = new SKColor?[columns];
        }

        Array.Clear(MarkColumns, 0, columns);

        foreach (var mark in activity.Marks)
        {
            var colour = mark.Colour;

            MarkColumns[Math.Clamp((int)(mark.At * columns), 0, columns - 1)] = new SKColor(colour.R, colour.G, colour.B, colour.A);
        }

        for (var column = 0; column < columns; column++)
        {
            if (MarkColumns[column] is not { } colour)
            {
                continue;
            }

            var start = column;

            while (column + 1 < columns && MarkColumns[column + 1] == colour)
            {
                column++;
            }

            Paints.Fill.Color = colour;

            canvas.DrawRect(new SKRect(left + start, top, left + column + 1, bandBottom), Paints.Fill);
        }
    }

    private void DrawText(SKCanvas canvas, QueryTreeNode node, SKRect rect, SceneView view, RowColumns? columns, bool hasValues)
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

        if (node.IsStage)
        {
            canvas.DrawText(Trim(node.Name, Paints.NameFont, right - left),
                            left,
                            MathF.Round(rect.MidY + NameSize * unit * StageBaselineShift),
                            SKTextAlign.Left,
                            Paints.NameFont,
                            Paints.TextPaint);

            canvas.Restore();

            return;
        }

        var isDetailed = view.Zoom >= DetailZoom;

        var titleTop = MathF.Round(rect.Top + (float)node.ActivitySpace * unit);

        var titleRight = right;

        var titleMiddle = titleTop + HeaderHeight * unit / 2;

        if (node.ToggleSummary is not null)
        {
            DrawChevron(canvas, right, titleMiddle, QueryTreeNode.ChevronSpace, 0, node.IsSummary ? -1 : 1, unit);

            titleRight -= (float)QueryTreeNode.ChevronSpace * unit;
        }

        if (isDetailed && node.Watch is { } watch)
        {
            DrawBreakpoint(canvas, watch, HoveredNodeHeader == node.Id, titleRight, titleMiddle, unit, Paints.Value);

            titleRight -= HeaderBreakpointSpace * unit;
        }

        var badgesRight = titleRight - GetHeaderChevronGap(node) * unit;

        var nameRight = isDetailed ? DrawBadges(canvas, node, badgesRight, (right - left) * BadgeShare, titleTop, unit) : titleRight;

        var nameLeft = left;

        if (node.HasExpression)
        {
            DrawExpressionIcon(canvas, left, titleMiddle, unit);

            nameLeft += (float)(QueryTreeNode.ExpressionIconSize + QueryTreeNode.IconGap) * unit;
        }

        Paints.NameFont.Size = NameSize * unit;

        Paints.TextPaint.Color = Paints.Text;

        canvas.DrawText(Trim(node.Name, Paints.NameFont, nameRight - nameLeft),
                        nameLeft,
                        MathF.Round(titleTop + NameBaseline * unit),
                        SKTextAlign.Left,
                        Paints.NameFont,
                        Paints.TextPaint);

        if (isDetailed && columns is { } found)
        {
            DrawRows(canvas, node, rect, found, right, unit, view.Thickness, hasValues);
        }
        else if (isDetailed && node.Detail.Length > 0 && node.Operator is null && (hasValues || !node.IsData))
        {
            Paints.DetailFont.Size = DetailSize * unit;

            Paints.TextPaint.Color = Paints.Text;

            canvas.DrawText(Trim(node.Detail, Paints.DetailFont, right - left),
                            left,
                            MathF.Round(titleTop + DetailBaseline * unit),
                            SKTextAlign.Left,
                            Paints.DetailFont,
                            Paints.TextPaint);
        }

        canvas.Restore();
    }

    private void DrawStep(SKCanvas canvas, float left, float middle, float height, bool isBack, SKColor colour)
    {
        var (back, point) = isBack ? (left + height * StepWidthShare, left) : (left, left + height * StepWidthShare);

        var builder = Paints.PathBuilder;

        builder.MoveTo(back, middle - height / 2);

        builder.LineTo(point, middle);

        builder.LineTo(back, middle + height / 2);

        builder.Close();

        using var path = builder.Detach();

        Paints.Shape.Color = colour;

        canvas.DrawPath(path, Paints.Shape);
    }

    private void DrawOperator(SKCanvas canvas, string? icon, string name, SKRect rect, SKFont font, float unit)
    {
        var size = (float)QueryTreeNode.IconSize * unit;

        var left = rect.Left + TextPadding * unit;

        var right = rect.Right - TextPadding * unit;

        var middle = rect.MidY;

        if (icon is not null)
        {
            DrawIcon(canvas, icon, left, middle, size);
        }

        var textLeft = icon is null ? left : left + size + (float)QueryTreeNode.IconGap * unit;

        font.Size = NameSize * unit;

        Paints.TextPaint.Color = Paints.Text;

        canvas.DrawText(Trim(name, font, right - textLeft),
                        textLeft,
                        MathF.Round(middle + NameSize * unit * StageBaselineShift),
                        SKTextAlign.Left,
                        font,
                        Paints.TextPaint);
    }

    private void DrawIcon(SKCanvas canvas, string icon, float left, float middle, float size)
    {
        if (Paints.GetIcon(icon) is not { CullRect: { Width: > 0, Height: > 0 } bounds } picture)
        {
            return;
        }

        var scale = size / Math.Max(bounds.Width, bounds.Height);

        var x = left + (size - bounds.Width * scale) / 2 - bounds.Left * scale;

        var y = middle - size / 2 + (size - bounds.Height * scale) / 2 - bounds.Top * scale;

        var matrix = SKMatrix.CreateScaleTranslation(scale, scale, x, y);

        canvas.DrawPicture(picture, in matrix);
    }

    private float GetValueLine(QueryTreeRow row, RowColumns columns, float unit)
        => row.ValueName is null
            ? columns.GetLine(row.Depth)
            : MathF.Round(columns.Values[row.Depth] + Paints.Measurer.GetValueNameSpace(row, unit) - columns.Gap / 2);

    private void DrawValue(SKCanvas canvas,
                           string text,
                           bool isAddress,
                           bool isId,
                           Action? open,
                           float left,
                           float right,
                           float baseline)
    {
        var length = GetIdLength(text, isAddress, isId);

        if (length > 0)
        {
            var address = text[..length];

            Paints.TextPaint.Color = open is null ? Paints.Text : Paints.Link;

            canvas.DrawText(Trim(address, Paints.AddressFont, right - left),
                            left,
                            baseline,
                            SKTextAlign.Left,
                            Paints.AddressFont,
                            Paints.TextPaint);

            left += Paints.AddressFont.MeasureText(address);
        }

        if (length < text.Length && left < right)
        {
            Paints.TextPaint.Color = Paints.Text;

            canvas.DrawText(Trim(text[length..], Paints.DetailFont, right - left),
                            left,
                            baseline,
                            SKTextAlign.Left,
                            Paints.DetailFont,
                            Paints.TextPaint);
        }

        Paints.TextPaint.Color = Paints.Text;
    }

    private void DrawRowCells(SKCanvas canvas,
                              QueryTreeNode node,
                              SKRect rect,
                              RowColumns columns,
                              float unit,
                              float thickness,
                              bool hasValues)
    {
        ElementCells.Clear();

        for (var index = 0; index < node.Rows.Count; index++)
        {
            var row = node.Rows[index];

            var (top, bottom) = GetRowBounds(node, rect, index, unit);

            while (ElementCells.Count > 0 && ElementCells[^1].Depth >= row.Depth)
            {
                ElementCells.RemoveAt(ElementCells.Count - 1);
            }

            if (row.CurrentCall is { } call)
            {
                FillElementCells(canvas, columns, top, bottom);

                var callKey = (node.Id, index);

                DrawCurrentCallCell(canvas, callKey, GetCallFill(callKey, call), rect, columns, row, top, bottom, thickness);

                DrawElementCellLines(canvas, columns, top, bottom, thickness);

                continue;
            }

            var isSpanning = IsSpanning(row);

            var isTable = columns.IsTable(row.Depth) && !isSpanning && QueryTreeRowLabel.IsInElement(node.Rows, index, row.Depth);

            var isHeading = row.Headings.Count > 0 && row.Depth + 1 < columns.Starts.Length;

            var fillLeft = isTable
                ? columns.GetIndexLine(row.Depth)
                : row.IsNameOnly || row.IsValue ? GetCellLeft(rect, columns, row.Depth) : columns.GetLine(row.Depth);

            if (!isHeading && !row.IsHeader)
            {
                Paints.Fill.Color = Paints.Value;

                canvas.DrawRect(new SKRect(fillLeft, top, rect.Right, bottom), Paints.Fill);
            }

            if (row.CallColour is { } callColour)
            {
                Paints.Fill.Color = new SKColor(callColour.R, callColour.G, callColour.B, callColour.A);

                canvas.DrawRect(new SKRect(GetCellLeft(rect, columns, row.CallDepth), top, columns.GetLeftLine(row.CallDepth + 1), bottom),
                                Paints.Fill);
            }

            FillElementCells(canvas, columns, top, bottom);

            if (row.IsCurrent || row.IsOutput)
            {
                Paints.Fill.Color = row.IsCurrent ? Paints.Current : Paints.OutputRow;

                canvas.DrawRect(new SKRect(GetCellLeft(rect, columns, row.Depth), top, rect.Right, bottom), Paints.Fill);
            }

            if (!isHeading && !row.IsData)
            {
                DrawChanges(canvas, node, row, index, rect, columns, top, bottom, unit);
            }

            if (row.IsData && hasValues && !row.IsNameOnly && !isHeading)
            {
                Paints.Fill.Color = row.Node is { } rowNode && SelectedRoute.Route.Contains(rowNode)
                    ? GetRouteFill(rowNode)
                    : row.IsHeld ? Paints.Outside : Paints.Reference;

                var dataLeft = row.IsValue ? GetCellLeft(rect, columns, row.Depth) : GetValueLine(row, columns, unit);

                canvas.DrawRect(new SKRect(dataLeft, top, rect.Right, bottom), Paints.Fill);

                DrawChanges(canvas, node, row, index, rect, columns, top, bottom, unit);
            }
            else if (row is { IsData: false, IsHeld: true, Node: { } held }
                     && SelectedRoute.Route.Contains(held)
                     && hasValues
                     && !isHeading)
            {
                Paints.Fill.Color = GetRouteFill(held);

                var left = row.IsNameOnly ? GetCellLeft(rect, columns, row.Depth) : GetValueLine(row, columns, unit);

                canvas.DrawRect(new SKRect(left, top, rect.Right, bottom), Paints.Fill);
            }

            var hasValueName = row.ValueName is not null && !row.IsNameOnly && !isHeading;

            if (hasValueName)
            {
                Paints.Fill.Color = Paints.Node;

                canvas.DrawRect(new SKRect(columns.GetLine(row.Depth), top, GetValueLine(row, columns, unit), bottom), Paints.Fill);
            }

            if (columns.HasOffsets)
            {
                Paints.Fill.Color = Paints.Node;

                canvas.DrawRect(new SKRect(rect.Left, top, columns.OffsetLine, bottom), Paints.Fill);
            }

            if (row.IsBoxTitle)
            {
                Paints.Fill.Color = Paints.Node;

                canvas.DrawRect(new SKRect(columns.GetLine(row.Depth), top, rect.Right, bottom), Paints.Fill);
            }

            if (row.IsBoxTitle || (isTable && row.Index.Length > 0 && QueryTreeRowLabel.GetTableSpan(node.Rows, index) > 1))
            {
                ElementCells.Add((row.Depth, fillLeft));
            }

            Paints.Fill.Color = Paints.Border;

            var lineLeft = GetCellLeft(rect, columns, QueryTreeRowLabel.GetLineDepth(row));

            canvas.DrawRect(new SKRect(lineLeft, top, rect.Right, top + thickness), Paints.Fill);

            if (columns.HasOffsets)
            {
                DrawColumnLine(canvas, columns.OffsetLine, top, bottom, thickness);

                if (lineLeft > rect.Left)
                {
                    canvas.DrawRect(new SKRect(rect.Left, top, columns.OffsetLine, top + thickness), Paints.Fill);
                }
            }

            for (var depth = 1; depth <= row.Depth; depth++)
            {
                DrawColumnLine(canvas, columns.GetLeftLine(depth), top, bottom, thickness);
            }

            DrawElementCellLines(canvas, columns, top, bottom, thickness);

            if (!row.IsNameOnly && !row.IsValue)
            {
                DrawColumnLine(canvas, columns.GetLine(row.Depth), top, bottom, thickness);
            }

            if (isTable)
            {
                DrawColumnLine(canvas, columns.GetIndexLine(row.Depth), top, bottom, thickness);
            }

            if (!isSpanning)
            {
                DrawCellLines(canvas, columns, row.Depth, top, bottom, thickness);
            }

            if (hasValueName)
            {
                DrawColumnLine(canvas, GetValueLine(row, columns, unit), top, bottom, thickness);
            }

            if (isHeading)
            {
                if (columns.IsTable(row.Depth + 1))
                {
                    DrawColumnLine(canvas, columns.GetIndexLine(row.Depth + 1), top, bottom, thickness);
                }

                DrawColumnLine(canvas, columns.GetLine(row.Depth + 1), top, bottom, thickness);

                DrawCellLines(canvas, columns, row.Depth + 1, top, bottom, thickness);
            }
        }
    }

    private void DrawCurrentCallCell(SKCanvas canvas,
                                     (long Node, int Row) key,
                                     SKColor fill,
                                     SKRect rect,
                                     RowColumns columns,
                                     QueryTreeRow row,
                                     float top,
                                     float bottom,
                                     float thickness)
    {
        var left = GetCellLeft(rect, columns, row.Depth);

        var right = row.CurrentCall?.Return is null ? rect.Right : columns.GetLine(row.Depth);

        Paints.Fill.Color = fill;

        canvas.DrawRect(new SKRect(left, top, right, bottom), Paints.Fill);

        if (right < rect.Right)
        {
            Paints.Fill.Color = Paints.Value;

            canvas.DrawRect(new SKRect(right, top, rect.Right, bottom), Paints.Fill);

            DrawChange(canvas, (key.Node, key.Row, -1), new SKRect(right, top, rect.Right, bottom), Environment.TickCount64);
        }

        Paints.Fill.Color = Paints.Border;

        var lineLeft = GetCellLeft(rect, columns, QueryTreeRowLabel.GetLineDepth(row));

        canvas.DrawRect(new SKRect(lineLeft, top, rect.Right, top + thickness), Paints.Fill);

        if (right < rect.Right)
        {
            DrawColumnLine(canvas, right, top, bottom, thickness);
        }

        for (var line = 1; line <= row.Depth; line++)
        {
            DrawColumnLine(canvas, columns.GetLeftLine(line), top, bottom, thickness);
        }
    }

    private void FillElementCells(SKCanvas canvas, RowColumns columns, float top, float bottom)
    {
        Paints.Fill.Color = Paints.Value;

        foreach (var (depth, left) in ElementCells)
        {
            canvas.DrawRect(new SKRect(left, top, columns.GetLine(depth), bottom), Paints.Fill);
        }
    }

    private void DrawElementCellLines(SKCanvas canvas, RowColumns columns, float top, float bottom, float thickness)
    {
        Paints.Fill.Color = Paints.Border;

        foreach (var (depth, _) in ElementCells)
        {
            if (columns.IsTable(depth))
            {
                DrawColumnLine(canvas, columns.GetIndexLine(depth), top, bottom, thickness);
            }

            DrawCellLines(canvas, columns, depth, top, bottom, thickness);
        }
    }

    private void DrawCellLines(SKCanvas canvas, RowColumns columns, int depth, float top, float bottom, float thickness)
    {
        for (var cell = 0; cell < columns.GetCellCount(depth); cell++)
        {
            DrawColumnLine(canvas, columns.GetCellLine(depth, cell), top, bottom, thickness);
        }
    }

    private static float GetCellLeft(SKRect rect, RowColumns columns, int depth) => depth == 0 ? rect.Left : columns.GetLeftLine(depth);

    private void DrawColumnLine(SKCanvas canvas, float x, float top, float bottom, float thickness)
        => canvas.DrawRect(new SKRect(x, top, x + thickness, bottom), Paints.Fill);

    private void DrawRows(SKCanvas canvas,
                          QueryTreeNode node,
                          SKRect rect,
                          RowColumns columns,
                          float right,
                          float unit,
                          float thickness,
                          bool hasValues)
    {
        Paints.NameFont.Size = DetailSize * unit;

        Paints.DetailFont.Size = DetailSize * unit;

        Paints.AddressFont.Size = DetailSize * unit;

        Paints.TextPaint.Color = Paints.Text;

        for (var index = 0; index < node.Rows.Count; index++)
        {
            var row = node.Rows[index];

            var baseline = MathF.Round(GetRowTop(node, rect, index, unit) + RowBaseline * unit);

            var nameLeft = row.Depth > 0 && (IsSpanning(row) || !QueryTreeRowLabel.IsInElement(node.Rows, index, row.Depth))
                ? columns.Lefts[row.Depth]
                : columns.Starts[row.Depth];

            var valueLeft = row.IsValue ? nameLeft : columns.Values[row.Depth];

            if (row.CurrentCall is { } call)
            {
                var (callTop, callBottom) = GetRowBounds(node, rect, index, unit);

                var callRight = call.Return is null ? rect.Right - TextPadding * unit : columns.GetNameRight(row.Depth);

                DrawCurrentCall(canvas, call, new SKRect(nameLeft, callTop, callRight, callBottom), unit);

                var returnRight = rect.Right - TextPadding * unit;

                if (call.Return is not null && GetValueWatch(row) is { } callWatch)
                {
                    var middle = GetRowTop(node, rect, index, unit) + RowHeight * unit / 2;

                    returnRight = DrawWatch(canvas, callWatch, ReferenceEquals(row, HoveredRow), returnRight, middle, unit);
                }

                if (call.Return is { Length: > 0 } returned)
                {
                    canvas.DrawText(Trim(returned, Paints.DetailFont, returnRight - valueLeft),
                                    valueLeft,
                                    baseline,
                                    SKTextAlign.Left,
                                    Paints.DetailFont,
                                    Paints.TextPaint);
                }

                DrawRowLabels(canvas, node, rect, columns, index, unit);

                continue;
            }

            if (row.Index.Length > 0)
            {
                canvas.DrawText(row.Index,
                                columns.IndexRights[row.Depth],
                                baseline,
                                SKTextAlign.Right,
                                Paints.DetailFont,
                                Paints.TextPaint);
            }

            if (row.Offset is not null && columns.HasOffsets)
            {
                Paints.TextPaint.Color = Paints.Heading;

                canvas.DrawText(row.OffsetText, columns.OffsetRight, baseline, SKTextAlign.Right, Paints.AddressFont, Paints.TextPaint);

                Paints.TextPaint.Color = Paints.Text;
            }

            if (row.Headings.Count > 0 && row.Depth + 1 < columns.Starts.Length)
            {
                DrawHeadings(canvas, row, columns, baseline, right);
            }

            DrawRowLabels(canvas, node, rect, columns, index, unit);

            var valueRight = right;

            var textRight = row.IsLinked ? valueRight - (float)QueryTreeNode.ChevronSpace * unit : valueRight;

            if (row.IsExpression && row.IsLinked)
            {
                textRight -= (float)QueryTreeNode.ExpressionIconSize * unit;

                DrawExpressionIcon(canvas, textRight, GetRowTop(node, rect, index, unit) + RowHeight * unit / 2, unit);

                textRight -= 2 * unit;
            }

            var rowTop = GetRowTop(node, rect, index, unit);

            if (GetValueWatch(row) is { } watch && (hasValues || !row.IsData))
            {
                textRight = DrawWatch(canvas, watch, ReferenceEquals(row, HoveredRow), textRight, rowTop + RowHeight * unit / 2, unit);
            }

            if (row.IsVertical)
            {
                var rowBottom = rowTop + QueryTreeRowLabel.GetTableSpan(node.Rows, index) * RowHeight * unit;

                DrawVertical(canvas, row.Name, nameLeft, columns.GetNameRight(row.Depth), rowTop, rowBottom);
            }
            else
            {
                canvas.DrawText(Trim(row.Name, Paints.NameFont, (row.IsNameOnly ? textRight : columns.GetNameRight(row.Depth)) - nameLeft),
                                nameLeft,
                                baseline,
                                SKTextAlign.Left,
                                Paints.NameFont,
                                Paints.TextPaint);
            }

            if (row.IsInTab)
            {
                DrawTabIcon(canvas, valueRight, rowTop + RowHeight * unit / 2, QueryTreeNode.ChevronSpace, unit);
            }
            else if (row.IsLinked)
            {
                DrawRowChevron(canvas, valueRight, GetRowTop(node, rect, index, unit) + RowHeight * unit / 2, row.IsCollapsed, unit);
            }

            if (row.ValueName is { } valueName && !row.IsNameOnly && valueLeft < textRight)
            {
                canvas.DrawText(Trim(valueName, Paints.NameFont, textRight - valueLeft),
                                valueLeft,
                                baseline,
                                SKTextAlign.Left,
                                Paints.NameFont,
                                Paints.TextPaint);
            }

            var detailLeft = valueLeft + Paints.Measurer.GetValueNameSpace(row, unit);

            if (row.IsBoxTitle && detailLeft < textRight)
            {
                canvas.DrawText(Trim(row.Detail, Paints.NameFont, textRight - detailLeft),
                                detailLeft,
                                baseline,
                                SKTextAlign.Left,
                                Paints.NameFont,
                                Paints.TextPaint);
            }
            else if (row is { IsRole: true, Detail.Length: > 0 } && detailLeft < textRight)
            {
                Paints.TextPaint.Color = Paints.Role;

                canvas.DrawText(Trim(row.Detail, Paints.DetailFont, textRight - detailLeft),
                                detailLeft,
                                baseline,
                                SKTextAlign.Left,
                                Paints.DetailFont,
                                Paints.TextPaint);

                Paints.TextPaint.Color = Paints.Text;
            }
            else if (row.Detail.Length > 0 && !row.IsNameOnly && detailLeft < textRight && (hasValues || !row.IsData))
            {
                DrawValue(canvas, row.Detail, row.IsAddress, row.IsId, row.Open, detailLeft, textRight, baseline);
            }

            for (var cell = 0; cell < Math.Min(row.Cells.Count, columns.GetCellCount(row.Depth)); cell++)
            {
                var found = row.Cells[cell];

                var cellRight = columns.GetCellRight(row.Depth, cell);

                if (found.Watch is { } cellWatch)
                {
                    cellRight = DrawWatch(canvas,
                                          cellWatch,
                                          ReferenceEquals(found, HoveredCell),
                                          cellRight,
                                          rowTop + RowHeight * unit / 2,
                                          unit);
                }

                DrawValue(canvas,
                          found.Text,
                          found.IsAddress,
                          found.IsId,
                          found.Open,
                          columns.Cells[row.Depth][cell],
                          cellRight,
                          baseline);
            }

            var isHovered = ReferenceEquals(row, HoveredRow) && HoveredLabel is null || IsMarkedRow(node, index);

            if (!isHovered)
            {
                continue;
            }

            var (top, bottom) = GetRowBounds(node, rect, index, unit);

            var cellLeft = GetCellLeft(rect, columns, row.Depth);

            var inset = thickness;

            Paints.Stroke.Color = Paints.Accent;

            Paints.Stroke.StrokeWidth = thickness;

            canvas.DrawRect(new SKRect(cellLeft + inset, top + inset, rect.Right - inset, bottom - inset), Paints.Stroke);
        }

        DrawLabelScope(canvas, node, rect, columns, unit, thickness);
    }

    private void DrawCurrentCall(SKCanvas canvas, QueryTreeCurrentCall call, SKRect bar, float unit)
    {
        if (GetCurrentCallColour(call) is not { } colour || call.Name.Length == 0 || bar.Width <= 0)
        {
            return;
        }

        var font = Paints.DetailFont;

        font.Size = DetailSize * unit;

        var metrics = font.Metrics;

        var baseline = bar.Top + (bar.Height - (metrics.Descent - metrics.Ascent)) / 2 - metrics.Ascent;

        Paints.TextPaint.Color = TimelineColours.IsLight(colour) ? SKColors.Black : SKColors.White;

        using (new SKAutoCanvasRestore(canvas))
        {
            canvas.ClipRect(bar);

            canvas.DrawText(call.Name,
                            bar.Left,
                            baseline,
                            SKTextAlign.Left,
                            font,
                            Paints.TextPaint);
        }

        Paints.TextPaint.Color = Paints.Text;
    }

    private static SKColor? GetCurrentCallColour(QueryTreeCurrentCall call)
        => call.Colour is { } colour ? new SKColor(colour.R, colour.G, colour.B, colour.A) : null;

    private SKColor GetCurrentCallFill(QueryTreeCurrentCall call) => GetCurrentCallColour(call) ?? Paints.CallOutOfScope;

    private SKColor GetCallFill((long Node, int Row) key, QueryTreeCurrentCall call)
        => CallFades.TryGetValue(key, out var fade) ? fade.GetColour(Environment.TickCount64) : GetCurrentCallFill(call);

    private void DrawRowLabels(SKCanvas canvas, QueryTreeNode node, SKRect rect, RowColumns columns, int index, float unit)
    {
        var row = node.Rows[index];

        if (row.Label.Length == 0 || row.Depth == 0)
        {
            return;
        }

        for (var column = Math.Max(QueryTreeRowLabel.GetFirstColumn(row), 0); column < row.Depth; column++)
        {
            DrawLabel(canvas, node, rect, columns, index, column, unit);
        }
    }

    private void DrawLabel(SKCanvas canvas, QueryTreeNode node, SKRect rect, RowColumns columns, int index, int column, float unit)
    {
        var row = node.Rows[index];

        var labelLeft = QueryTreeRowLabel.IsInElement(node.Rows, index, column) ? columns.Starts[column] : columns.Lefts[column];

        var labelRight = columns.GetLabelRight(column);

        if (QueryTreeRowLabel.GetToggleList(row, column) is not null)
        {
            DrawRowChevron(canvas,
                           labelRight,
                           GetRowTop(node, rect, index, unit) + RowHeight * unit / 2,
                           QueryTreeRowLabel.IsListCollapsed(row, column),
                           unit);

            labelRight -= (float)QueryTreeNode.ChevronSpace * unit;
        }

        var lines = Paints.Measurer.GetLabelLines(node, index, column);

        for (var line = 0; line < lines.Count; line++)
        {
            canvas.DrawText(Trim(lines[line], Paints.NameFont, labelRight - labelLeft),
                            labelLeft,
                            MathF.Round(GetRowTop(node, rect, index + line, unit) + RowBaseline * unit),
                            SKTextAlign.Left,
                            Paints.NameFont,
                            Paints.TextPaint);
        }
    }

    private void DrawLabelScope(SKCanvas canvas, QueryTreeNode node, SKRect rect, RowColumns columns, float unit, float thickness)
    {
        if (HoveredLabel is not { } label || GetRowIndex(node, label.Row) is not (>= 0 and var index))
        {
            return;
        }

        var (top, _) = GetRowBounds(node, rect, index, unit);

        var (_, bottom) = GetRowBounds(node, rect, index + QueryTreeRowLabel.GetSpan(node.Rows, index, label.Column) - 1, unit);

        var left = GetCellLeft(rect, columns, label.Column);

        Paints.Stroke.Color = Paints.Accent;

        Paints.Stroke.StrokeWidth = thickness;

        canvas.DrawRect(new SKRect(left + thickness, top + thickness, rect.Right - thickness, bottom - thickness), Paints.Stroke);
    }

    private void DrawExpressionIcon(SKCanvas canvas, float left, float middle, float unit)
    {
        if (Paints.GetIcon(ExpressionIcon, ExpressionIconPart) is not { CullRect: { Width: > 0, Height: > 0 } bounds } picture)
        {
            return;
        }

        var size = (float)QueryTreeNode.ExpressionIconSize * unit;

        var scale = size / Math.Max(bounds.Width, bounds.Height);

        var x = left + (size - bounds.Width * scale) / 2 - bounds.Left * scale;

        var y = middle - size / 2 + (size - bounds.Height * scale) / 2 - bounds.Top * scale;

        var matrix = SKMatrix.CreateScaleTranslation(scale, scale, x, y);

        canvas.DrawPicture(picture, in matrix);
    }

    private void DrawVertical(SKCanvas canvas, string text, float left, float right, float top, float bottom)
    {
        var (x, y) = ((left + right) / 2, (top + bottom) / 2);

        canvas.Save();

        canvas.RotateDegrees(-90, x, y);

        canvas.DrawText(text,
                        x,
                        MathF.Round(y + Paints.NameFont.Size * StageBaselineShift),
                        SKTextAlign.Center,
                        Paints.NameFont,
                        Paints.TextPaint);

        canvas.Restore();
    }

    private void DrawChevron(SKCanvas canvas, float right, float middle, double space, int dx, int dy, float unit)
    {
        var centre = right - (float)space * unit / 2;

        var half = 2 * unit;

        var (x, y) = (centre - dx * half, middle - dy * half);

        var (spreadX, spreadY) = (Math.Abs(dy) * 2 * half, Math.Abs(dx) * 2 * half);

        Paints.ChevronStroke.Color = Paints.Heading;

        Paints.ChevronStroke.StrokeWidth = Math.Max(1, 1.2f * unit);

        var builder = Paints.PathBuilder;

        builder.MoveTo(x - spreadX, y - spreadY);

        builder.LineTo(centre + dx * half, middle + dy * half);

        builder.LineTo(x + spreadX, y + spreadY);

        using var path = builder.Detach();

        canvas.DrawPath(path, Paints.ChevronStroke);
    }

    private void DrawRowChevron(SKCanvas canvas, float right, float middle, bool isCollapsed, float unit)
        => DrawChevron(canvas, right, middle, QueryTreeNode.ChevronSpace, isCollapsed ? 1 : -1, 0, unit);

    private void DrawTabIcon(SKCanvas canvas, float right, float middle, double space, float unit)
    {
        var left = right - (float)space * unit / 2 - TabIconWidth * unit / 2;

        var top = middle - TabIconHeight * unit / 2;

        var (iconRight, bottom) = (left + TabIconWidth * unit, top + TabIconHeight * unit);

        var (tabRight, tabBottom) = (left + TabIconTabWidth * unit, top + TabIconTabHeight * unit);

        Paints.ChevronStroke.Color = Paints.Heading;

        Paints.ChevronStroke.StrokeWidth = Math.Max(1, 1.2f * unit);

        var builder = Paints.PathBuilder;

        builder.MoveTo(left, bottom);

        builder.LineTo(left, top);

        builder.LineTo(tabRight, top);

        builder.LineTo(tabRight, tabBottom);

        builder.LineTo(iconRight, tabBottom);

        builder.LineTo(iconRight, bottom);

        builder.Close();

        using var path = builder.Detach();

        canvas.DrawPath(path, Paints.ChevronStroke);
    }

    private void DrawHeadings(SKCanvas canvas, QueryTreeRow row, RowColumns columns, float baseline, float right)
    {
        var depth = row.Depth + 1;

        Paints.TextPaint.Color = Paints.Heading;

        canvas.DrawText(Trim(row.Headings[0], Paints.NameFont, columns.GetNameRight(depth) - columns.Starts[depth]),
                        columns.Starts[depth],
                        baseline,
                        SKTextAlign.Left,
                        Paints.NameFont,
                        Paints.TextPaint);

        if (row.Headings.Count > 1 && columns.Values[depth] < right)
        {
            canvas.DrawText(Trim(row.Headings[1], Paints.NameFont, right - columns.Values[depth]),
                            columns.Values[depth],
                            baseline,
                            SKTextAlign.Left,
                            Paints.NameFont,
                            Paints.TextPaint);
        }

        for (var cell = 0; cell < Math.Min(row.TableCellCount, columns.GetCellCount(depth)); cell++)
        {
            var cellLeft = columns.Cells[depth][cell];

            canvas.DrawText(Trim(row.Headings[QueryTreeRow.FirstCellHeading + cell],
                                 Paints.NameFont,
                                 columns.GetCellRight(depth, cell) - cellLeft),
                            cellLeft,
                            baseline,
                            SKTextAlign.Left,
                            Paints.NameFont,
                            Paints.TextPaint);
        }

        Paints.TextPaint.Color = Paints.Text;
    }

    private static (float Top, float Bottom) GetRowBounds(QueryTreeNode node, SKRect rect, int index, float unit)
        => (GetRowTop(node, rect, index, unit), index == node.Rows.Count - 1 ? rect.Bottom : GetRowTop(node, rect, index + 1, unit));

    private static float GetRowTop(QueryTreeNode node, SKRect rect, int index, float unit)
        => MathF.Round(rect.Top + ((float)node.ActivitySpace + HeaderHeight + index * RowHeight) * unit);

    private float DrawBadges(SKCanvas canvas, QueryTreeNode node, float right, float maximumWidth, float top, float unit)
    {
        Paints.BadgeFont.Size = BadgeSize * unit;

        var widths = new List<float>();

        var total = 0f;

        foreach (var badge in node.Badges)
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
            DrawBadge(canvas, node.Badges[index], x, widths[index], top, unit);

            x += widths[index] + BadgeGap * unit;
        }

        return start - BadgeGap * unit;
    }

    private float DrawContainerBadge(SKCanvas canvas, QueryTreeBadge badge, float right, float maximumWidth, float middle, float unit)
    {
        Paints.BadgeFont.Size = BadgeSize * unit;

        var width = Paints.BadgeFont.MeasureText(badge.Name) + BadgePadding * 2 * unit;

        if (width > maximumWidth)
        {
            return right;
        }

        DrawBadge(canvas, badge, right - width, width, middle - (BadgeTop + BadgeHeight / 2) * unit, unit);

        return right - width - BadgeGap * unit;
    }

    private void DrawBadge(SKCanvas canvas, QueryTreeBadge badge, float left, float width, float top, float unit)
    {
        var bounds = new SKRect(left, top + BadgeTop * unit, left + width, top + (BadgeTop + BadgeHeight) * unit);

        Paints.Shape.Color = new SKColor(badge.Colour.R, badge.Colour.G, badge.Colour.B, badge.Colour.A);

        canvas.DrawRoundRect(bounds, BadgeRadius * unit, BadgeRadius * unit, Paints.Shape);

        Paints.TextPaint.Color = SKColors.White;

        canvas.DrawText(badge.Name,
                        left + BadgePadding * unit,
                        MathF.Round(top + BadgeBaseline * unit),
                        SKTextAlign.Left,
                        Paints.BadgeFont,
                        Paints.TextPaint);
    }

    private string Trim(string text, SKFont font, float width)
    {
        var key = (text, font.Size, width);

        if (Trimmed.TryGetValue(key, out var trimmed))
        {
            return trimmed;
        }

        trimmed = text;

        if (font.MeasureText(text) > width + TrimTolerance)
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

        public SceneView Pinned => this with { OffsetX = 0, OffsetY = 0 };

        private SKRect Visible => new(OffsetX / Zoom, OffsetY / Zoom, (OffsetX + Width) / Zoom, (OffsetY + Height) / Zoom);

        public float ToX(double x) => (float)((x * Zoom - OffsetX) * Scale);

        public float ToY(double y) => (float)((y * Zoom - OffsetY) * Scale);

        public float SnapX(double x, float thickness) => Snap(ToX(x), thickness);

        public float SnapY(double y, float thickness) => Snap(ToY(y), thickness);

        public bool IsVisible(QueryTreeNode node)
            => Visible.IntersectsWith(new SKRect((float)node.X,
                                                 (float)node.Y,
                                                 (float)(node.X + node.Width),
                                                 (float)(node.Y + node.Height)));

        public bool IsVisible(GraphLine line)
            => Visible.IntersectsWith(new SKRect((float)Math.Min(line.X1, line.X2),
                                                 (float)Math.Min(line.Y1, line.Y2),
                                                 (float)Math.Max(line.X1, line.X2) + 1,
                                                 (float)Math.Max(line.Y1, line.Y2) + 1));

        private static float Snap(float value, float thickness) => thickness % 2 == 1 ? MathF.Floor(value) + 0.5f : MathF.Round(value);
    }
}
