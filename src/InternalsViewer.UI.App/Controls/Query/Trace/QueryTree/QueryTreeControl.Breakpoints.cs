using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using SkiaSharp;
using Windows.Foundation;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

public sealed partial class QueryTreeControl
{
    private const float BreakpointSpace = 12;

    private const float BreakpointRadius = 4;

    private const string SetBreakpointText = "Set Breakpoint";

    private const string ClearBreakpointText = "Clear Breakpoint";

    private QueryTreeCell? HoveredCell { get; set; }

    private Dictionary<(long Node, int Row, int Cell), HighlightFade> ChangeFades { get; } = [];

    private static QueryTreeWatch? GetValueWatch(QueryTreeRow row)
        => row is { Headings.Count: 0, IsHeader: false } && (row.Cells.Count == 0 || row.IsData) ? row.Watch : null;

    private static float GetValueWatchSpace(QueryTreeRow row) => GetValueWatch(row) is null ? 0 : BreakpointSpace;

    private static float GetBreakpointRight(QueryTreeRow row, SKRect rect, float unit)
    {
        var right = rect.Right - TextPadding * unit;

        if (row.IsLinked)
        {
            right -= (float)QueryTreeNode.ChevronSpace * unit;
        }

        if (row.IsExpression && row.IsLinked)
        {
            right -= (float)QueryTreeNode.ExpressionIconSize * unit + 2 * unit;
        }

        return right;
    }

    private static bool IsOnBreakpoint(float x, float right, float unit) => x >= right - BreakpointSpace * unit && x < right;

    private void SetHoveredCell(QueryTreeCell? cell)
    {
        if (ReferenceEquals(cell, HoveredCell))
        {
            return;
        }

        HoveredCell = cell;

        TreeCanvas.Invalidate();
    }

    private QueryTreeWatch? HitBreakpoint(QueryTreeNode node, QueryTreeRow? row, Point position)
    {
        if (row is null || (row.IsData && Scene?.ValuesHidden.Contains(node.Id) == true))
        {
            return null;
        }

        var view = GetView(node);

        if (view.Zoom < DetailZoom)
        {
            return null;
        }

        var unit = view.Zoom * view.Scale;

        var rect = GetNodeRect(node, view);

        var x = (float)(position.X * view.Scale);

        if (GetValueWatch(row) is { } watch && IsOnBreakpoint(x, GetBreakpointRight(row, rect, unit), unit))
        {
            return watch;
        }

        if (!row.Cells.Exists(c => c.Watch is not null))
        {
            return null;
        }

        var columns = GetRowColumns(node, rect, unit);

        for (var cell = 0; cell < Math.Min(row.Cells.Count, columns.GetCellCount(row.Depth)); cell++)
        {
            if (row.Cells[cell].Watch is { } cellWatch && IsOnBreakpoint(x, columns.GetCellRight(row.Depth, cell), unit))
            {
                return cellWatch;
            }
        }

        return null;
    }

    private void DrawBreakpoint(SKCanvas canvas, QueryTreeWatch watch, bool isHovered, float right, float middle, float unit)
    {
        if (!watch.IsBreakpoint && !isHovered)
        {
            return;
        }

        Paints.Shape.Color = watch.IsBreakpoint ? Paints.Breakpoint : Paints.BreakpointGhost;

        canvas.DrawCircle(right - BreakpointSpace * unit / 2, middle, BreakpointRadius * unit, Paints.Shape);
    }

    private void UpdateChanges(QueryTreeScene? scene)
    {
        var now = Environment.TickCount64;

        var shown = new HashSet<(long Node, int Row, int Cell)>();

        foreach (var node in scene?.Nodes ?? [])
        {
            for (var index = 0; index < node.Rows.Count; index++)
            {
                var row = node.Rows[index];

                if (row.IsData)
                {
                    continue;
                }

                if (GetValueWatch(row) is { } watch)
                {
                    UpdateChange(shown, (node.Id, index, -1), watch.IsChanged, now);
                }

                for (var cell = 0; cell < row.Cells.Count; cell++)
                {
                    if (row.Cells[cell].Watch is { } cellWatch)
                    {
                        UpdateChange(shown, (node.Id, index, cell), cellWatch.IsChanged, now);
                    }
                }
            }
        }

        foreach (var key in ChangeFades.Keys.Where(k => !shown.Contains(k)).ToList())
        {
            ChangeFades.Remove(key);
        }
    }

    private void UpdateChange(HashSet<(long Node, int Row, int Cell)> shown, (long Node, int Row, int Cell) key, bool isChanged, long now)
    {
        shown.Add(key);

        if (isChanged)
        {
            if (!ChangeFades.TryGetValue(key, out var fade))
            {
                fade = new HighlightFade();

                ChangeFades[key] = fade;
            }

            fade.Light(now);
        }
        else if (ChangeFades.TryGetValue(key, out var lit))
        {
            lit.Fade(now);
        }
    }

    private bool IsFading(long now) => FlowFades.Values.Any(f => f.Fade.IsFading(now)) || ChangeFades.Values.Any(f => f.IsFading(now));

    private void DrawChanges(SKCanvas canvas,
                             QueryTreeNode node,
                             QueryTreeRow row,
                             int index,
                             SKRect rect,
                             RowColumns columns,
                             float top,
                             float bottom,
                             float unit)
    {
        if (ChangeFades.Count == 0)
        {
            return;
        }

        var now = Environment.TickCount64;

        if (GetValueWatch(row) is not null)
        {
            var left = row.IsNameOnly || row.IsValue ? GetCellLeft(rect, columns, row.Depth) : GetValueLine(row, columns, unit);

            DrawChange(canvas, (node.Id, index, -1), new SKRect(left, top, rect.Right, bottom), now);
        }

        var cells = Math.Min(row.Cells.Count, columns.GetCellCount(row.Depth));

        for (var cell = 0; cell < cells; cell++)
        {
            var right = cell + 1 < cells ? columns.GetCellLine(row.Depth, cell + 1) : columns.GetLine(row.Depth);

            DrawChange(canvas, (node.Id, index, cell), new SKRect(columns.GetCellLine(row.Depth, cell), top, right, bottom), now);
        }
    }

    private void DrawChange(SKCanvas canvas, (long Node, int Row, int Cell) key, SKRect bounds, long now)
    {
        if (!ChangeFades.TryGetValue(key, out var fade) || fade.GetOpacity(now) is not (> 0 and var opacity))
        {
            return;
        }

        Paints.Fill.Color = Paints.Change.WithAlpha((byte)Math.Round(opacity * Paints.Change.Alpha));

        canvas.DrawRect(bounds, Paints.Fill);
    }
}
