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

    private const float HeaderHeight = (float)CompilationTreeBox.HeaderHeight;

    private const float RowHeight = (float)CompilationTreeBox.RowHeight;

    private const float RowBaseline = 13;

    private const float RowColumnGap = 10;

    private const float RowNameShare = 0.55f;

    private const float NameBaseline = 15;

    private const float DetailBaseline = 37;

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
            DrawConnections(canvas, scene, hovered, view);
        }

        foreach (var box in scene.Boxes)
        {
            if (view.IsVisible(box))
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
                if (line.IsNew != isNew || line.IsDotted || !view.IsVisible(line))
                {
                    continue;
                }

                DrawLine(canvas, scene, line, view, thickness, Paints.Stroke);
            }
        }

        Paints.SetDotted(thickness);

        foreach (var line in scene.Lines)
        {
            if (line.IsDotted && view.IsVisible(line))
            {
                Paints.DottedStroke.Color = line.IsNew ? Paints.New : Paints.Line;

                DrawLine(canvas, scene, line, view, thickness, Paints.DottedStroke);
            }
        }

        Paints.Stroke.Color = Paints.Output;

        foreach (var connection in scene.Connections)
        {
            if (!connection.IsOutput)
            {
                continue;
            }

            foreach (var line in connection.Lines)
            {
                if (view.IsVisible(line))
                {
                    DrawLine(canvas, scene, line, view, thickness, Paints.Stroke);
                }
            }
        }
    }

    private void DrawLine(SKCanvas canvas,
                          CompilationTreeScene scene,
                          CompilationTreeLine line,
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

        var radius = (float)CompilationTreeHop.Radius * view.Zoom * view.Scale;

        var path = Paints.Path;

        path.Rewind();

        path.MoveTo(Math.Min(x1, x2), y1);

        foreach (var hop in hops)
        {
            var (left, right) = (view.SnapX(hop.Left, thickness), view.SnapX(hop.Right, thickness));

            path.LineTo(left, y1);

            path.ArcTo(new SKRect(left, y1 - radius, right, y1 + radius), 180, 180, false);
        }

        path.LineTo(Math.Max(x1, x2), y1);

        paint.IsAntialias = true;

        canvas.DrawPath(path, paint);

        paint.IsAntialias = false;
    }

    private void DrawConnections(SKCanvas canvas, CompilationTreeScene scene, CompilationTreeBox hovered, SceneView view)
    {
        var thickness = Math.Max(view.Thickness, MathF.Round(HighlightWidth * view.Scale));

        Paints.HighlightStroke.Color = Paints.Accent;

        Paints.HighlightStroke.StrokeWidth = thickness;

        var row = HoveredRow is { } found ? GetRowIndex(hovered, found) : -1;

        foreach (var connection in scene.Connections)
        {
            var isHovered = row >= 0
                ? connection.Source == hovered.Node && connection.Row == row
                : connection.Source == hovered.Node || connection.Target == hovered.Node;

            if (!isHovered)
            {
                continue;
            }

            foreach (var line in connection.Lines)
            {
                if (view.IsVisible(line))
                {
                    DrawLine(canvas, scene, line, view, thickness, Paints.HighlightStroke);
                }
            }
        }
    }

    private static int GetRowIndex(CompilationTreeBox box, CompilationTreeRow row)
    {
        for (var index = 0; index < box.Rows.Count; index++)
        {
            if (ReferenceEquals(box.Rows[index], row))
            {
                return index;
            }
        }

        return -1;
    }

    private void DrawBox(SKCanvas canvas, CompilationTreeBox box, CompilationTreeScene scene, SceneView view)
    {
        var thickness = view.Thickness;

        var rect = new SKRect(MathF.Round(view.ToX(box.X)),
                              MathF.Round(view.ToY(box.Y)),
                              MathF.Round(view.ToX(box.X + box.Width)),
                              MathF.Round(view.ToY(box.Y + box.Height)));

        Paints.Fill.Color = box.IsStage ? Paints.Stage : Paints.Node;

        canvas.DrawRect(rect, Paints.Fill);

        RowColumns? columns = !box.IsStage && box.Rows.Count > 0 ? GetRowColumns(box, rect, view.Zoom * view.Scale) : null;

        if (columns is { } found)
        {
            DrawRowCells(canvas, box, rect, found, view.Zoom * view.Scale, thickness);
        }
        else if (!box.IsStage && box.Detail.Length > 0)
        {
            var separator = MathF.Round(view.ToY(box.Y + HeaderHeight));

            Paints.Fill.Color = Paints.Value;

            canvas.DrawRect(new SKRect(rect.Left, separator, rect.Right, rect.Bottom), Paints.Fill);

            Paints.Fill.Color = Paints.Border;

            canvas.DrawRect(new SKRect(rect.Left, separator, rect.Right, separator + thickness), Paints.Fill);
        }

        var isHovered = ReferenceEquals(box, HoveredBox);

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

        DrawText(canvas, box, rect, view, columns);
    }

    private void DrawText(SKCanvas canvas, CompilationTreeBox box, SKRect rect, SceneView view, RowColumns? columns)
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

        if (isDetailed && columns is { } found)
        {
            DrawRows(canvas, box, rect, found, right, unit, view.Thickness);
        }
        else if (isDetailed && box.Detail.Length > 0)
        {
            Paints.DetailFont.Size = DetailSize * unit;

            Paints.TextPaint.Color = Paints.Text;

            canvas.DrawText(Trim(box.Detail, Paints.DetailFont, right - left),
                            left,
                            MathF.Round(rect.Top + DetailBaseline * unit),
                            SKTextAlign.Left,
                            Paints.DetailFont,
                            Paints.TextPaint);
        }

        canvas.Restore();
    }

    private RowColumns GetRowColumns(CompilationTreeBox box, SKRect rect, float unit)
    {
        Paints.NameFont.Size = DetailSize * unit;

        var left = rect.Left + TextPadding * unit;

        var right = rect.Right - TextPadding * unit;

        var gap = RowColumnGap * unit;

        var depths = 0;

        Paints.DetailFont.Size = DetailSize * unit;

        foreach (var row in box.Rows)
        {
            depths = Math.Max(depths, row.Depth + 1);
        }

        var indexWidths = new float[depths];

        foreach (var row in box.Rows)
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

            foreach (var row in box.Rows)
            {
                if (row.Depth == depth)
                {
                    widest = Math.Max(widest, Paints.NameFont.MeasureText(row.Name));
                }
                else if (row.Depth == depth - 1 && row.Headings.Count > 0)
                {
                    widest = Math.Max(widest, Paints.NameFont.MeasureText(row.Headings[0]));
                }
            }

            values[depth] = starts[depth] + Math.Min(widest, Math.Max(0, right - starts[depth]) * RowNameShare) + gap;
        }

        return new RowColumns(starts, values, gap, indexRight, indexRights);
    }

    private void DrawRowCells(SKCanvas canvas, CompilationTreeBox box, SKRect rect, RowColumns columns, float unit, float thickness)
    {
        for (var index = 0; index < box.Rows.Count; index++)
        {
            var row = box.Rows[index];

            var (top, bottom) = GetRowBounds(box, rect, index, unit);

            var isTable = columns.IsTable(row.Depth);

            var isHeading = row.Headings.Count > 0 && row.Depth + 1 < columns.Starts.Length;

            if (!isHeading)
            {
                Paints.Fill.Color = Paints.Value;

                var fillLeft = isTable ? columns.GetIndexLine(row.Depth) : columns.GetLine(row.Depth);

                canvas.DrawRect(new SKRect(fillLeft, top, rect.Right, bottom), Paints.Fill);
            }

            if (row.IsCurrent || row.IsOutput)
            {
                Paints.Fill.Color = row.IsCurrent ? Paints.Current : Paints.OutputRow;

                canvas.DrawRect(new SKRect(row.Depth == 0 ? rect.Left : columns.GetLine(row.Depth - 1), top, rect.Right, bottom),
                                Paints.Fill);
            }

            Paints.Fill.Color = Paints.Border;

            var lineLeft = row.Depth == 0 ? rect.Left : columns.GetLine(row.Depth - 1);

            canvas.DrawRect(new SKRect(lineLeft, top, rect.Right, top + thickness), Paints.Fill);

            for (var depth = 0; depth <= row.Depth; depth++)
            {
                DrawColumnLine(canvas, columns.GetLine(depth), top, bottom, thickness);
            }

            if (isTable)
            {
                DrawColumnLine(canvas, columns.GetIndexLine(row.Depth), top, bottom, thickness);
            }

            if (isHeading)
            {
                if (columns.IsTable(row.Depth + 1))
                {
                    DrawColumnLine(canvas, columns.GetIndexLine(row.Depth + 1), top, bottom, thickness);
                }

                DrawColumnLine(canvas, columns.GetLine(row.Depth + 1), top, bottom, thickness);
            }
        }
    }

    private void DrawColumnLine(SKCanvas canvas, float x, float top, float bottom, float thickness)
        => canvas.DrawRect(new SKRect(x, top, x + thickness, bottom), Paints.Fill);

    private void DrawRows(SKCanvas canvas,
                          CompilationTreeBox box,
                          SKRect rect,
                          RowColumns columns,
                          float right,
                          float unit,
                          float thickness)
    {
        Paints.NameFont.Size = DetailSize * unit;

        Paints.DetailFont.Size = DetailSize * unit;

        Paints.TextPaint.Color = Paints.Text;

        for (var index = 0; index < box.Rows.Count; index++)
        {
            var row = box.Rows[index];

            var baseline = MathF.Round(GetRowTop(rect, index, unit) + RowBaseline * unit);

            var nameLeft = columns.Starts[row.Depth];

            var valueLeft = columns.Values[row.Depth];

            if (row.Index.Length > 0)
            {
                canvas.DrawText(row.Index,
                                columns.IndexRights[row.Depth],
                                baseline,
                                SKTextAlign.Right,
                                Paints.DetailFont,
                                Paints.TextPaint);
            }

            if (row.Headings.Count > 0 && row.Depth + 1 < columns.Starts.Length)
            {
                DrawHeadings(canvas, row, columns, baseline, right);
            }

            canvas.DrawText(Trim(row.Name, Paints.NameFont, valueLeft - columns.Gap - nameLeft),
                            nameLeft,
                            baseline,
                            SKTextAlign.Left,
                            Paints.NameFont,
                            Paints.TextPaint);

            var textRight = row.IsLinked ? right - (float)CompilationTreeBox.ChevronSpace * unit : right;

            if (row.IsLinked)
            {
                DrawChevron(canvas, right, GetRowTop(rect, index, unit) + RowHeight * unit / 2, row.IsCollapsed, unit);
            }

            if (row.Detail.Length > 0 && valueLeft < textRight)
            {
                canvas.DrawText(Trim(row.Detail, Paints.DetailFont, textRight - valueLeft),
                                valueLeft,
                                baseline,
                                SKTextAlign.Left,
                                Paints.DetailFont,
                                Paints.TextPaint);
            }

            var isHovered = ReferenceEquals(row, HoveredRow);

            if (!isHovered && !row.IsNew)
            {
                continue;
            }

            var (top, bottom) = GetRowBounds(box, rect, index, unit);

            var cellLeft = row.Depth == 0 ? rect.Left : columns.GetLine(row.Depth - 1);

            var inset = thickness;

            Paints.Stroke.Color = isHovered ? Paints.Accent : Paints.New;

            Paints.Stroke.StrokeWidth = thickness;

            canvas.DrawRect(new SKRect(cellLeft + inset, top + inset, rect.Right - inset, bottom - inset), Paints.Stroke);
        }
    }

    private void DrawChevron(SKCanvas canvas, float right, float middle, bool isCollapsed, float unit)
    {
        var centre = right - (float)CompilationTreeBox.ChevronSpace * unit / 2;

        var half = 2 * unit;

        var direction = isCollapsed ? 1 : -1;

        Paints.ChevronStroke.Color = Paints.Heading;

        Paints.ChevronStroke.StrokeWidth = Math.Max(1, 1.2f * unit);

        var path = Paints.Path;

        path.Reset();

        path.MoveTo(centre - direction * half, middle - 2 * half);

        path.LineTo(centre + direction * half, middle);

        path.LineTo(centre - direction * half, middle + 2 * half);

        canvas.DrawPath(path, Paints.ChevronStroke);
    }

    private void DrawHeadings(SKCanvas canvas, CompilationTreeRow row, RowColumns columns, float baseline, float right)
    {
        var depth = row.Depth + 1;

        Paints.TextPaint.Color = Paints.Heading;

        canvas.DrawText(Trim(row.Headings[0], Paints.NameFont, columns.Values[depth] - columns.Gap - columns.Starts[depth]),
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

        Paints.TextPaint.Color = Paints.Text;
    }

    private static (float Top, float Bottom) GetRowBounds(CompilationTreeBox box, SKRect rect, int index, float unit)
        => (GetRowTop(rect, index, unit), index == box.Rows.Count - 1 ? rect.Bottom : GetRowTop(rect, index + 1, unit));

    private static float GetRowTop(SKRect rect, int index, float unit)
        => MathF.Round(rect.Top + (HeaderHeight + index * RowHeight) * unit);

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

    private readonly record struct RowColumns(float[] Starts, float[] Values, float Gap, float IndexRight, float[] IndexRights)
    {
        public float GetLine(int depth) => MathF.Round(Values[depth] - Gap / 2);

        public float GetIndexLine(int depth) => MathF.Round(IndexRights[depth] + Gap / 2);

        public bool IsTable(int depth) => depth > 0 && depth < Starts.Length && Starts[depth] > Values[depth - 1];
    }

    private readonly record struct SceneView(float Scale, float Zoom, float OffsetX, float OffsetY, float Width, float Height)
    {
        public float Thickness => Math.Max(1, MathF.Round(Scale));

        private SKRect Visible => new(OffsetX / Zoom, OffsetY / Zoom, (OffsetX + Width) / Zoom, (OffsetY + Height) / Zoom);

        public float ToX(double x) => (float)((x * Zoom - OffsetX) * Scale);

        public float ToY(double y) => (float)((y * Zoom - OffsetY) * Scale);

        public float SnapX(double x, float thickness) => Snap(ToX(x), thickness);

        public float SnapY(double y, float thickness) => Snap(ToY(y), thickness);

        public bool IsVisible(CompilationTreeBox box)
            => Visible.IntersectsWith(new SKRect((float)box.X,
                                                 (float)box.Y,
                                                 (float)(box.X + box.Width),
                                                 (float)(box.Y + box.Height)));

        public bool IsVisible(CompilationTreeLine line)
            => Visible.IntersectsWith(new SKRect((float)Math.Min(line.X1, line.X2),
                                                 (float)Math.Min(line.Y1, line.Y2),
                                                 (float)Math.Max(line.X1, line.X2) + 1,
                                                 (float)Math.Max(line.Y1, line.Y2) + 1));

        private static float Snap(float value, float thickness) => thickness % 2 == 1 ? MathF.Floor(value) + 0.5f : MathF.Round(value);
    }
}
