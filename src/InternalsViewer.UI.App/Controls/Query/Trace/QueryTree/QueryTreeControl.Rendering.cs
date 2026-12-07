using System.Linq;
using System.Collections.Generic;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

public sealed partial class QueryTreeControl
{
    private const float NameSize = 12;

    private const string ExpressionIcon = "ComputeScalar";

    private const string ExpressionIconPart = "Calculator";

    private const float DetailSize = 12;

    private const float TextPadding = 6;

    private const float HeaderHeight = (float)QueryTreeNode.HeaderHeight;

    private const float RowHeight = (float)QueryTreeNode.RowHeight;

    private const float RowBaseline = 14.5f;

    private const float RowColumnGap = 10;

    private const float RowNameShare = 0.55f;

    private const float TableNameShare = 0.4f;

    private const float NameBaseline = 15;

    private const float DetailBaseline = 37.5f;

    private const float StageBaselineShift = 0.35f;

    private const float BadgeShare = 0.55f;

    private const float DetailZoom = 0.6f;

    private const float MinimumTextSize = 5;

    private const float MarkWidth = 3;

    private const float HighlightWidth = 2;

    private const float BadgeSize = 9;

    private const float BadgePadding = 5;

    private const float BadgeTop = 4.5f;

    private const float BadgeHeight = 13;

    private const float BadgeBaseline = 14.5f;

    private const float BadgeRadius = 3;

    private const float BadgeGap = 4;

    private const float LabelSize = 11;

    private const byte DimmedAlpha = 0x80;

    private const byte ResizeFillAlpha = 0x20;

    private const float FitExtent = 100000;

    private const float FitSlack = 2;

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
    }

    private double GetFitWidth(QueryTreeNode node, QueryTreeRow? row)
        => row is not null ? Math.Ceiling(GetRowsRight(node, row) + TextPadding + FitSlack) : GetFitWidth(node);

    private double GetFitWidth(QueryTreeNode node)
    {
        Paints.NameFont.Size = NameSize;

        var badges = GetBadgesWidth(node);

        var steps = node.IsSteppable ? (float)QueryTreeNode.StepButtonsWidth : 0;

        var title = steps + Paints.NameFont.MeasureText(node.Name) + (badges > 0 ? BadgeGap + badges : 0);

        var width = TextPadding + Math.Max(title, badges / BadgeShare) + TextPadding;

        if (node.Rows.Count > 0)
        {
            width = Math.Max(width, GetRowsRight(node, null) + TextPadding);
        }
        else if (node.Detail.Length > 0 && node.Operator is null)
        {
            Paints.DetailFont.Size = DetailSize;

            width = Math.Max(width, TextPadding + Paints.DetailFont.MeasureText(node.Detail) + TextPadding);
        }

        return Math.Ceiling(width + FitSlack);
    }

    private float GetBadgesWidth(QueryTreeNode node)
    {
        Paints.BadgeFont.Size = BadgeSize;

        var total = 0f;

        foreach (var badge in node.Badges)
        {
            total += (total > 0 ? BadgeGap : 0) + Paints.BadgeFont.MeasureText(badge.Name) + BadgePadding * 2;
        }

        return total;
    }

    private float GetRowsRight(QueryTreeNode node, QueryTreeRow? only)
    {
        var columns = GetRowColumns(node, new SKRect(0, 0, FitExtent, 0), 1);

        var right = 0f;

        foreach (var row in node.Rows)
        {
            if (only is not null && !ReferenceEquals(row, only))
            {
                continue;
            }

            var nameLeft = IsSpanning(row) && row.Depth > 0 ? columns.Values[row.Depth - 1] : columns.Starts[row.Depth];

            var valueLeft = row.IsValue ? nameLeft : columns.Values[row.Depth];

            var marks = (row.IsLinked ? (float)QueryTreeNode.ChevronSpace : 0)
                        + (row.IsExpression && row.IsLinked ? (float)QueryTreeNode.ExpressionIconSize + 2 : 0)
                        + GetValueWatchSpace(row);

            var end = row.IsNameOnly
                ? nameLeft + Paints.NameFont.MeasureText(row.Name)
                : row.Detail.Length > 0 || row.MaximumDetailLength > 0
                    ? valueLeft
                      + GetValueNameSpace(row, 1)
                      + Math.Max(MeasureValue(row.Detail, row.IsAddress, row.IsId)
                                 + GetGrowth(row.Detail.Length, row.MaximumDetailLength, QueryTreeNode.RowValueCharacterWidth, 1),
                                 row.IsData ? (float)QueryTreeNode.GetMinimumValueWidth(row, QueryTreeNode.DataValueWidth) : 0)
                    : valueLeft;

            right = Math.Max(right, end + marks);

            if (row.Headings.Count > 1 && row.Depth + 1 < columns.Starts.Length)
            {
                right = Math.Max(right, columns.Values[row.Depth + 1] + Paints.NameFont.MeasureText(row.Headings[1]));
            }
        }

        return right;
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
            if (container.Operator is not { } name)
            {
                continue;
            }

            var rect = new SKRect(MathF.Round(view.ToX(container.X)),
                                  MathF.Round(view.ToY(container.Y)),
                                  MathF.Round(view.ToX(container.X + container.Width)),
                                  MathF.Round(view.ToY(container.Y + QueryTreeNode.OperatorHeight)));

            Paints.Fill.Color = GetContainerFill(container);

            canvas.DrawRect(rect, Paints.Fill);

            Paints.Fill.Color = Paints.ContainerHeader;

            canvas.DrawRect(rect, Paints.Fill);

            if (NameSize * unit >= MinimumTextSize * view.Scale)
            {
                DrawOperator(canvas, container.OperatorIcon, name, rect, unit);
            }

            var space = QueryTreeNode.ChevronSpace + ChevronMargin;

            if (container.IsInTab)
            {
                DrawTabIcon(canvas, rect.Right, rect.MidY, space, unit);
            }
            else if (container.Toggle is not null)
            {
                DrawChevron(canvas, rect.Right, rect.MidY, space, 0, container.IsCollapsed ? -1 : 1, unit);
            }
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
                QueryTreeLabelAlign.Left => (rect.Left + LabelInset * unit, SKTextAlign.Left),
                QueryTreeLabelAlign.Right => (rect.Right - LabelInset * unit, SKTextAlign.Right),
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
                DrawArrows(canvas, connection, view, view.Thickness, Dim(Paints.Line, scene.Lineage.IsIdle(connection)));
            }
        }
    }

    private void DrawArrows(SKCanvas canvas,
                            QueryTreeConnection connection,
                            SceneView view,
                            float thickness,
                            SKColor colour,
                            bool isRoute = false)
    {
        if (connection.Lines.Count == 0 || (!isRoute && !connection.HasArrow && !IsData(connection)))
        {
            return;
        }

        Paints.Shape.Color = colour;

        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        var arrow = Flow.GetArrow(connection.Source, connection.Target, connection.From, connection.To, connection.HasArrow || isRoute);

        if (arrow == QueryTreeArrow.Target && view.IsVisible(last))
        {
            DrawArrow(canvas, last.X1, last.Y1, last.X2, last.Y2, view, thickness);
        }
        else if (arrow == QueryTreeArrow.Source && view.IsVisible(first))
        {
            DrawArrow(canvas, first.X2, first.Y2, first.X1, first.Y1, view, thickness);
        }
    }

    private void DrawArrow(SKCanvas canvas, double fromX, double fromY, double toX, double toY, SceneView view, float thickness)
    {
        var unit = view.Zoom * view.Scale;

        var (dx, dy) = ((float)Math.Sign(toX - fromX), (float)Math.Sign(toY - fromY));

        var (x, y) = (view.SnapX(toX, thickness), view.SnapY(toY, thickness));

        var lead = Math.Abs(toX - fromX) + Math.Abs(toY - fromY);

        var length = (float)Math.Min(QueryTreeConnection.ArrowLength, lead) * unit;

        var half = (float)QueryTreeConnection.ArrowHalfWidth * unit;

        var builder = Paints.PathBuilder;

        builder.MoveTo(x, y);

        builder.LineTo(x - dx * length - dy * half, y - dy * length + dx * half);

        builder.LineTo(x - dx * length + dy * half, y - dy * length - dx * half);

        builder.Close();

        using var path = builder.Detach();

        canvas.DrawPath(path, Paints.Shape);
    }

    private bool IsData(QueryTreeConnection connection) => Flow.IsData(connection.Source, connection.Target);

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
            if (!connection.IsOutput)
            {
                continue;
            }

            Paints.Stroke.Color = Dim(Paints.Output, scene.Lineage.IsIdle(connection));

            DrawVisibleLines(canvas, scene, connection.Lines, view, thickness, Paints.Stroke);
        }
    }

    private void DrawVisibleLines(SKCanvas canvas,
                                  QueryTreeScene scene,
                                  IEnumerable<QueryTreeLine> lines,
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
                          QueryTreeLine line,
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

        var radius = (float)QueryTreeHop.Radius * view.Zoom * view.Scale;

        var builder = Paints.PathBuilder;

        builder.MoveTo(Math.Min(x1, x2), y1);

        foreach (var hop in hops)
        {
            var (left, right) = (view.SnapX(hop.Left, thickness), view.SnapX(hop.Right, thickness));

            builder.LineTo(left, y1);

            builder.ArcTo(new SKRect(left, y1 - radius, right, y1 + radius), 180, 180, false);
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

            DrawArrows(canvas, connection, view, thickness, colour);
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
                                IEnumerable<QueryTreeConnection> connections)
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

        DrawFlowLines(canvas, scene, view, thickness, now, false);

        Paints.HighlightStroke.Color = Paints.RouteLine;

        DrawFlowLines(canvas, scene, view, thickness, now, true);
    }

    private void DrawFlowLines(SKCanvas canvas, QueryTreeScene scene, SceneView view, float thickness, long now, bool isActual)
    {
        foreach (var connection in scene.Connections)
        {
            if (connection.Lines.Count == 0
                || !FlowFades.TryGetValue(GetFlowKey(connection), out var flash)
                || flash.IsActual != isActual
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

            DrawHighlight(canvas, scene, connection, view, thickness, true);

            if (isFading)
            {
                canvas.Restore();
            }
        }
    }

    private static SKRect GetFlowBounds(QueryTreeConnection connection, SceneView view, float thickness)
    {
        var (left, top, right, bottom) = (float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);

        foreach (var line in connection.Lines)
        {
            left = Math.Min(left, Math.Min(view.ToX(line.X1), view.ToX(line.X2)));

            top = Math.Min(top, Math.Min(view.ToY(line.Y1), view.ToY(line.Y2)));

            right = Math.Max(right, Math.Max(view.ToX(line.X1), view.ToX(line.X2)));

            bottom = Math.Max(bottom, Math.Max(view.ToY(line.Y1), view.ToY(line.Y2)));
        }

        var margin = thickness + (float)(QueryTreeConnection.ArrowLength + QueryTreeHop.Radius) * view.Zoom * view.Scale;

        return new SKRect(left - margin, top - margin, right + margin, bottom + margin);
    }

    private IEnumerable<QueryTreeConnection> GetMarkedConnections()
        => new[] { HoveredConnection, SelectedConnection }.OfType<QueryTreeConnection>().Distinct();

    private SKColor GetRouteFill(long node) => SelectedRoute.Sourced.Contains(node) ? Paints.RouteSource : Paints.Route;

    private bool IsMarkedNode(QueryTreeNode node)
        => GetMarkedConnections().Any(c => c.Target == node.Id && c.TargetRow < 0 || c.Source == node.Id && c.Row < 0);

    private bool IsMarkedRow(QueryTreeNode node, int index)
        => GetMarkedConnections().Any(c => c.Source == node.Id && c.Row == index || c.Target == node.Id && c.TargetRow == index);

    private void DrawConnection(SKCanvas canvas, QueryTreeScene scene, QueryTreeConnection connection, SceneView view)
    {
        var thickness = GetHighlightThickness(view);

        Paints.HighlightStroke.Color = Paints.Accent;

        Paints.HighlightStroke.StrokeWidth = thickness;

        DrawHighlight(canvas, scene, connection, view, thickness);
    }

    private void DrawHighlight(SKCanvas canvas,
                               QueryTreeScene scene,
                               QueryTreeConnection connection,
                               SceneView view,
                               float thickness,
                               bool isRoute = false)
    {
        DrawVisibleLines(canvas, scene, connection.Lines, view, thickness, Paints.HighlightStroke);

        DrawArrows(canvas, connection, view, thickness, Paints.HighlightStroke.Color, isRoute);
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

        var hasValues = !scene.ValuesHidden.Contains(node.Id);

        var rect = GetNodeRect(node, view);

        Paints.Fill.Color = node.IsStage ? Paints.Stage : node.IsOutside ? Paints.Outside : Paints.Node;

        canvas.DrawRect(rect, Paints.Fill);

        RowColumns? columns = !node.IsStage && node.Rows.Count > 0 ? GetRowColumns(node, rect, view.Zoom * view.Scale) : null;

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

        var border = (node.IsOutside || node.IsIdle || node.IsEmpty || !hasValues) && !isHovered ? Paints.DottedStroke : Paints.Stroke;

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

        if (node.IsStage || node.IsOutside)
        {
            canvas.DrawText(Trim(node.Name, Paints.NameFont, right - left),
                            node.IsOutside ? rect.MidX : left,
                            MathF.Round(rect.MidY + NameSize * unit * StageBaselineShift),
                            node.IsOutside ? SKTextAlign.Center : SKTextAlign.Left,
                            Paints.NameFont,
                            Paints.TextPaint);

            canvas.Restore();

            return;
        }

        var isDetailed = view.Zoom >= DetailZoom;

        var titleTop = MathF.Round(rect.Top + (float)node.ActivitySpace * unit);

        var nameRight = isDetailed ? DrawBadges(canvas, node, right, (right - left) * BadgeShare, titleTop, unit) : right;

        var nameLeft = left;

        if (node.IsSteppable)
        {
            var middle = titleTop + HeaderHeight * unit / 2;

            var advance = (float)(QueryTreeNode.StepSize + QueryTreeNode.StepGap) * unit;

            DrawStep(canvas, left, middle, node.StepBack is not null && hasValues, true, unit);

            DrawStep(canvas, left + advance, middle, node.Step is not null && hasValues, false, unit);

            nameLeft += (float)QueryTreeNode.StepButtonsWidth * unit;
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

    private void DrawStep(SKCanvas canvas, float left, float middle, bool isEnabled, bool isBack, float unit)
    {
        var height = (float)QueryTreeNode.StepSize * unit;

        var (back, point) = isBack ? (left + height * StepWidthShare, left) : (left, left + height * StepWidthShare);

        var builder = Paints.PathBuilder;

        builder.MoveTo(back, middle - height / 2);

        builder.LineTo(point, middle);

        builder.LineTo(back, middle + height / 2);

        builder.Close();

        using var path = builder.Detach();

        Paints.Shape.Color = isEnabled ? Paints.Step : Paints.Heading;

        canvas.DrawPath(path, Paints.Shape);
    }

    private void DrawOperator(SKCanvas canvas, string? icon, string name, SKRect rect, float unit)
    {
        var size = (float)QueryTreeNode.IconSize * unit;

        var left = rect.Left + TextPadding * unit;

        var right = rect.Right - TextPadding * unit;

        var middle = rect.MidY;

        if (icon is not null && Paints.GetIcon(icon) is { CullRect: { Width: > 0, Height: > 0 } bounds } picture)
        {
            var scale = size / Math.Max(bounds.Width, bounds.Height);

            var x = left + (size - bounds.Width * scale) / 2 - bounds.Left * scale;

            var y = middle - size / 2 + (size - bounds.Height * scale) / 2 - bounds.Top * scale;

            var matrix = SKMatrix.CreateScaleTranslation(scale, scale, x, y);

            canvas.DrawPicture(picture, in matrix);
        }

        var textLeft = icon is null ? left : left + size + (float)QueryTreeNode.IconGap * unit;

        Paints.OperatorFont.Size = NameSize * unit;

        Paints.TextPaint.Color = Paints.Text;

        canvas.DrawText(Trim(name, Paints.OperatorFont, right - textLeft),
                        textLeft,
                        MathF.Round(middle + NameSize * unit * StageBaselineShift),
                        SKTextAlign.Left,
                        Paints.OperatorFont,
                        Paints.TextPaint);
    }

    private RowColumns GetRowColumns(QueryTreeNode node, SKRect rect, float unit)
    {
        Paints.NameFont.Size = DetailSize * unit;

        var left = rect.Left + TextPadding * unit;

        var right = rect.Right - TextPadding * unit;

        var gap = RowColumnGap * unit;

        var depths = 0;

        Paints.DetailFont.Size = DetailSize * unit;

        Paints.AddressFont.Size = DetailSize * unit;

        var offsetWidth = 0f;

        foreach (var row in node.Rows)
        {
            depths = Math.Max(depths, row.Depth + 1);

            if (row.Offset is not null)
            {
                offsetWidth = Math.Max(offsetWidth, Paints.AddressFont.MeasureText(row.OffsetText));
            }
        }

        var offsetRight = offsetWidth > 0 ? left + offsetWidth : 0;

        if (offsetWidth > 0)
        {
            left = offsetRight + gap;
        }

        var indexWidths = new float[depths];

        foreach (var row in node.Rows)
        {
            if (row.Index.Length > 0)
            {
                indexWidths[row.Depth] = Math.Max(indexWidths[row.Depth], Paints.DetailFont.MeasureText(row.Index));
            }
        }

        var indexRight = left + indexWidths[0];

        if (indexWidths[0] > 0)
        {
            left = indexRight + gap;
        }

        var starts = new float[depths];

        var values = new float[depths];

        var indexRights = new float[depths];

        for (var depth = 0; depth < depths; depth++)
        {
            var start = depth == 0 ? left : values[depth - 1];

            indexRights[depth] = depth == 0 ? indexRight : start + indexWidths[depth];

            starts[depth] = depth > 0 && indexWidths[depth] > 0 ? indexRights[depth] + gap : start;

            var widest = 0f;

            for (var index = 0; index < node.Rows.Count; index++)
            {
                var row = node.Rows[index];

                if (row.Depth == depth && !row.IsNameOnly)
                {
                    var width = row.IsVertical
                        ? (float)QueryTreeNode.VerticalNameWidth * unit
                        : Paints.NameFont.MeasureText(row.Name)
                          + GetGrowth(row.Name.Length, row.MaximumNameLength, QueryTreeNode.RowNameCharacterWidth, unit);

                    widest = Math.Max(widest, width);
                }
                else if (row.Depth == depth - 1 && row.Headings.Count > 0)
                {
                    widest = Math.Max(widest, Paints.NameFont.MeasureText(row.Headings[0]));
                }
                else if (QueryTreeRowLabel.HasLabel(row, depth))
                {
                    var chevron = row.ToggleList is null || depth != row.Depth - 1 ? 0 : (float)QueryTreeNode.ChevronSpace * unit;

                    widest = GetLabelLines(node, index, depth)
                        .Aggregate(widest, (w, l) => Math.Max(w, Paints.NameFont.MeasureText(l) + chevron));
                }
            }

            var share = node.Rows.Any(row => row.Depth == depth - 1 && row.Headings.Count > 0) ? TableNameShare : RowNameShare;

            var available = Math.Max(0, right - starts[depth]);

            var room = Math.Max(available * share, available - GetValueSpace(node, depth, unit) - gap);

            values[depth] = starts[depth] + Math.Min(widest, room) + gap;
        }

        var cells = new float[depths][];

        for (var depth = 0; depth < depths; depth++)
        {
            cells[depth] = new float[GetCellCount(node, depth)];

            for (var cell = 0; cell < cells[depth].Length; cell++)
            {
                cells[depth][cell] = values[depth];

                values[depth] += GetCellWidth(node, depth, cell, unit);
            }
        }

        return new RowColumns(starts, values, gap, indexRight, indexRights, cells, offsetRight);
    }

    private float GetValueSpace(QueryTreeNode node, int depth, float unit)
    {
        var widest = 0f;

        foreach (var row in node.Rows)
        {
            if (row.Depth == depth && !row.IsNameOnly && (row.Detail.Length > 0 || row.MaximumDetailLength > 0))
            {
                var chevron = row.IsLinked ? (float)QueryTreeNode.ChevronSpace * unit : 0;

                var text = MeasureValue(row.Detail, row.IsAddress, row.IsId)
                           + GetGrowth(row.Detail.Length, row.MaximumDetailLength, QueryTreeNode.RowValueCharacterWidth, unit)
                           + chevron
                           + GetValueWatchSpace(row) * unit;

                widest = Math.Max(widest,
                                  GetValueNameSpace(row, unit)
                                  + (row.IsData
                                      ? Math.Max(text, (float)QueryTreeNode.GetMinimumValueWidth(row, QueryTreeNode.DataValueWidth) * unit)
                                      : text));
            }
            else if (row.Depth == depth - 1 && row.Headings.Count > 1)
            {
                widest = Math.Max(widest, Paints.NameFont.MeasureText(row.Headings[1]));
            }
        }

        for (var cell = 0; cell < GetCellCount(node, depth); cell++)
        {
            widest += GetCellWidth(node, depth, cell, unit);
        }

        return widest;
    }

    private static int GetCellCount(QueryTreeNode node, int depth)
    {
        var count = 0;

        foreach (var row in node.Rows)
        {
            if (row.Depth == depth - 1)
            {
                count = Math.Max(count, row.TableCellCount);
            }
        }

        return count;
    }

    private float GetCellWidth(QueryTreeNode node, int depth, int cell, float unit)
    {
        var widest = 0f;

        foreach (var row in node.Rows)
        {
            if (row.Depth == depth && cell < row.Cells.Count)
            {
                var item = row.Cells[cell];

                widest = Math.Max(widest,
                                  MeasureValue(item.Text, item.IsAddress, item.IsId)
                                  + GetGrowth(item.Text.Length, item.MaximumLength, QueryTreeNode.RowValueCharacterWidth, unit)
                                  + (item.Watch is null ? 0 : BreakpointSpace * unit));
            }
            else if (row.Depth == depth - 1 && cell < row.TableCellCount)
            {
                widest = Math.Max(widest, Paints.NameFont.MeasureText(row.Headings[QueryTreeRow.FirstCellHeading + cell]));
            }
        }

        return Math.Max((float)QueryTreeNode.CellWidth * unit, widest + RowColumnGap * unit);
    }

    private static float GetGrowth(int length, int maximum, double characterWidth, float unit)
        => Math.Max(0, maximum - length) * (float)characterWidth * unit;

    private float GetValueNameSpace(QueryTreeRow row, float unit)
        => row.ValueName is { } name ? Paints.NameFont.MeasureText(name) + RowColumnGap * unit : 0;

    private float GetValueLine(QueryTreeRow row, RowColumns columns, float unit)
        => row.ValueName is null
            ? columns.GetLine(row.Depth)
            : MathF.Round(columns.Values[row.Depth] + GetValueNameSpace(row, unit) - columns.Gap / 2);

    private float MeasureValue(string text, bool isAddress, bool isId)
    {
        var length = GetIdLength(text, isAddress, isId);

        return Paints.AddressFont.MeasureText(text[..length]) + Paints.DetailFont.MeasureText(text[length..]);
    }

    private static int GetIdLength(string text, bool isAddress, bool isId)
        => isAddress ? AddressText.GetAddressLength(text) : isId ? AddressText.GetIdLength(text) : 0;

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
        for (var index = 0; index < node.Rows.Count; index++)
        {
            var row = node.Rows[index];

            var (top, bottom) = GetRowBounds(node, rect, index, unit);

            var isSpanning = IsSpanning(row);

            var isTable = columns.IsTable(row.Depth) && !isSpanning;

            var isHeading = row.Headings.Count > 0 && row.Depth + 1 < columns.Starts.Length;

            if (!isHeading && !row.IsHeader)
            {
                Paints.Fill.Color = Paints.Value;

                var fillLeft = isTable
                    ? columns.GetIndexLine(row.Depth)
                    : row.IsNameOnly || row.IsValue ? GetCellLeft(rect, columns, row.Depth) : columns.GetLine(row.Depth);

                canvas.DrawRect(new SKRect(fillLeft, top, rect.Right, bottom), Paints.Fill);
            }

            if (row.IsCurrent || row.IsOutput)
            {
                Paints.Fill.Color = row.IsCurrent ? Paints.Current : Paints.OutputRow;

                canvas.DrawRect(new SKRect(row.Depth == 0 ? rect.Left : columns.GetLine(row.Depth - 1), top, rect.Right, bottom),
                                Paints.Fill);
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

            for (var depth = 0; depth < (row.IsNameOnly || row.IsValue ? row.Depth : row.Depth + 1); depth++)
            {
                DrawColumnLine(canvas, columns.GetLine(depth), top, bottom, thickness);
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

    private void DrawCellLines(SKCanvas canvas, RowColumns columns, int depth, float top, float bottom, float thickness)
    {
        for (var cell = 0; cell < columns.GetCellCount(depth); cell++)
        {
            DrawColumnLine(canvas, columns.GetCellLine(depth, cell), top, bottom, thickness);
        }
    }

    private static float GetCellLeft(SKRect rect, RowColumns columns, int depth) => depth == 0 ? rect.Left : columns.GetLine(depth - 1);

    private static bool IsSpanning(QueryTreeRow row) => row.IsNameOnly && row.Index.Length == 0;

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

            var nameLeft = IsSpanning(row) && row.Depth > 0 ? columns.Values[row.Depth - 1] : columns.Starts[row.Depth];

            var valueLeft = row.IsValue ? nameLeft : columns.Values[row.Depth];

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

            if (row.Label.Length > 0 && row.Depth > 0)
            {
                for (var column = Math.Max(QueryTreeRowLabel.GetFirstColumn(row), 0); column < row.Depth; column++)
                {
                    DrawLabel(canvas, node, rect, columns, index, column, unit);
                }
            }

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
                DrawBreakpoint(canvas, watch, ReferenceEquals(row, HoveredRow), textRight, rowTop + RowHeight * unit / 2, unit);

                textRight -= BreakpointSpace * unit;
            }

            if (row.IsVertical)
            {
                var rowBottom = rowTop + GetTableSpan(node, index) * RowHeight * unit;

                DrawVertical(canvas, row.Name, nameLeft, valueLeft - columns.Gap, rowTop, rowBottom);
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

            var detailLeft = valueLeft + GetValueNameSpace(row, unit);

            if (row.Detail.Length > 0 && !row.IsNameOnly && detailLeft < textRight && (hasValues || !row.IsData))
            {
                DrawValue(canvas, row.Detail, row.IsAddress, row.IsId, row.Open, detailLeft, textRight, baseline);
            }

            for (var cell = 0; cell < Math.Min(row.Cells.Count, columns.GetCellCount(row.Depth)); cell++)
            {
                var found = row.Cells[cell];

                var cellRight = columns.GetCellRight(row.Depth, cell);

                if (found.Watch is { } cellWatch)
                {
                    DrawBreakpoint(canvas, cellWatch, ReferenceEquals(found, HoveredCell), cellRight, rowTop + RowHeight * unit / 2, unit);

                    cellRight -= BreakpointSpace * unit;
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

            var cellLeft = row.Depth == 0 ? rect.Left : columns.GetLine(row.Depth - 1);

            var inset = thickness;

            Paints.Stroke.Color = Paints.Accent;

            Paints.Stroke.StrokeWidth = thickness;

            canvas.DrawRect(new SKRect(cellLeft + inset, top + inset, rect.Right - inset, bottom - inset), Paints.Stroke);
        }

        DrawLabelScope(canvas, node, rect, columns, unit, thickness);
    }

    private void DrawLabel(SKCanvas canvas, QueryTreeNode node, SKRect rect, RowColumns columns, int index, int column, float unit)
    {
        var row = node.Rows[index];

        var labelLeft = columns.Starts[column];

        var labelRight = columns.GetNameRight(column);

        if (row.ToggleList is not null && column == row.Depth - 1)
        {
            DrawRowChevron(canvas,
                           labelRight,
                           GetRowTop(node, rect, index, unit) + RowHeight * unit / 2,
                           row.IsListCollapsed,
                           unit);

            labelRight -= (float)QueryTreeNode.ChevronSpace * unit;
        }

        var lines = GetLabelLines(node, index, column);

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

    private static int GetTableSpan(QueryTreeNode node, int index)
    {
        var span = 1;

        while (index + span < node.Rows.Count && node.Rows[index + span].Depth > node.Rows[index].Depth)
        {
            span++;
        }

        return span;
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

    private IReadOnlyList<string> GetLabelLines(QueryTreeNode node, int index, int column)
        => QueryTreeRowLabel.Wrap(QueryTreeRowLabel.GetText(node.Rows[index], column),
                                  QueryTreeRowLabel.GetSpan(node.Rows, index, column),
                                  l => Paints.NameFont.MeasureText(l));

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
            var badge = node.Badges[index];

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

    private readonly record struct RowColumns(float[] Starts,
                                              float[] Values,
                                              float Gap,
                                              float IndexRight,
                                              float[] IndexRights,
                                              float[][] Cells,
                                              float OffsetRight)
    {
        public bool HasOffsets => OffsetRight > 0;

        public float OffsetLine => MathF.Round(OffsetRight + Gap / 2);

        public int GetCellCount(int depth) => depth < Cells.Length ? Cells[depth].Length : 0;

        public float GetNameRight(int depth) => (GetCellCount(depth) > 0 ? Cells[depth][0] : Values[depth]) - Gap;

        public float GetCellLine(int depth, int cell) => MathF.Round(Cells[depth][cell] - Gap / 2);

        public float GetCellRight(int depth, int cell) => (cell + 1 < Cells[depth].Length ? Cells[depth][cell + 1] : Values[depth]) - Gap;

        public float GetLine(int depth) => MathF.Round(Values[depth] - Gap / 2);

        public float GetIndexLine(int depth) => MathF.Round(IndexRights[depth] + Gap / 2);

        public bool IsTable(int depth) => depth > 0 && depth < Starts.Length && Starts[depth] > Values[depth - 1];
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

        public bool IsVisible(QueryTreeLine line)
            => Visible.IntersectsWith(new SKRect((float)Math.Min(line.X1, line.X2),
                                                 (float)Math.Min(line.Y1, line.Y2),
                                                 (float)Math.Max(line.X1, line.X2) + 1,
                                                 (float)Math.Max(line.Y1, line.Y2) + 1));

        private static float Snap(float value, float thickness) => thickness % 2 == 1 ? MathF.Floor(value) + 0.5f : MathF.Round(value);
    }
}
