using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;
using Windows.Foundation;
using static InternalsViewer.UI.App.Controls.Query.Trace.QueryTree.QueryTreeTextMeasurer;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

public sealed partial class QueryTreeControl
{
    internal const double ContainerChevronMargin = ChevronMargin - 1;

    private const float BreakpointRadius = 4;

    private const string SetBreakpointText = "Set Breakpoint";

    private const string ClearBreakpointText = "Clear Breakpoint";

    private const string ClearAllBreakpointsText = "Clear All Breakpoints";

    private const string StepNextText = "Step Next";

    private const string StepPreviousText = "Step Previous";

    private const string ShowDetailText = "Show Detail";

    private const string ShowSummaryText = "Show Summary";

    private QueryTreeCell? HoveredCell { get; set; }

    private long? HoveredNodeHeader { get; set; }

    private long? HoveredContainerHeader { get; set; }

    private Brush? ToolTipBackground { get; set; }

    private SolidColorBrush BreakpointToolTipBackground => field ??= new SolidColorBrush(Paints.Breakpoint.ToWindowsColor());

    private Dictionary<(long Node, int Row, int Cell), HighlightFade> ChangeFades { get; } = [];

    private Dictionary<(long Node, int Row), ColourFade> CallFades { get; } = [];

    private HashSet<(long Node, int Row, int Cell)> ValueCells { get; set; } = [];

    private static double GetContainerHeaderInset(QueryTreeContainer container)
        => container.IsInTab || container.Toggle is not null ? QueryTreeNode.ChevronSpace + ContainerChevronMargin : TextPadding;

    private static QueryTreeContainer? GetContainerHeader(QueryTreeScene scene, SKPoint point)
    {
        var index = scene.Containers.FindLastIndex(c => c.Operator is not null
                                                        && Contains(point, c.X, c.HeaderTop, c.HeaderRight - c.X, c.HeaderHeight));

        return index >= 0 ? scene.Containers[index] : null;
    }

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

    private void SetToolTipBackground(bool isSetBreakpoint)
    {
        ToolTipBackground ??= ToolTipBorder.Background;

        ToolTipBorder.Background = isSetBreakpoint ? BreakpointToolTipBackground : ToolTipBackground;
    }

    private void SetHoveredHeader(long? node, long? container)
    {
        if (node == HoveredNodeHeader && container == HoveredContainerHeader)
        {
            return;
        }

        HoveredNodeHeader = node;

        HoveredContainerHeader = container;

        TreeCanvas.Invalidate();
    }

    private void UpdateHoveredHeader(QueryTreeNode? node, QueryTreeRow? row, Point position)
    {
        var container = GetHitScene(position) is ({ } scene, var point) ? GetContainerHeader(scene, point)?.Node : null;

        SetHoveredHeader(node is not null && row is null && IsOnTitle(node, position) ? node.Id : null, container);
    }

    private bool IsOnTitle(QueryTreeNode node, Point position)
    {
        var y = ToContent(position, node).Y;

        return y >= node.Y + node.TitleTop && y < node.Y + node.RowsTop;
    }

    private QueryTreeWatch? HitHeaderBreakpoint(QueryTreeNode node, Point position)
    {
        if (node is not { IsStage: false, Watch: { } watch } || Viewport.Zoom < DetailZoom || !IsOnTitle(node, position))
        {
            return null;
        }

        return IsOnBreakpoint(ToContent(position, node).X, (float)GetHeaderRight(node), 1) ? watch : null;
    }

    private Action? HitSummaryToggle(QueryTreeNode node, Point position)
    {
        if (node is not { IsStage: false, ToggleSummary: { } toggle }
            || NameSize * Viewport.Zoom < MinimumTextSize
            || !IsOnTitle(node, position)
            || !IsOnChevron(node, position))
        {
            return null;
        }

        return toggle;
    }

    private static double GetHeaderRight(QueryTreeNode node)
        => node.X + node.Width - TextPadding - (node.ToggleSummary is null ? 0 : QueryTreeNode.ChevronSpace);

    private QueryTreeWatch? HitContainerBreakpoint(Point position)
    {
        if (NameSize * Viewport.Zoom < MinimumTextSize
            || GetHitScene(position) is not ({ } scene, var point)
            || GetContainerHeader(scene, point) is not { Watch: { } watch, IsHeaderVertical: false } container)
        {
            return null;
        }

        return IsOnBreakpoint(point.X, (float)(container.HeaderRight - GetContainerHeaderInset(container)), 1) ? watch : null;
    }

    private Action? HitContainerAction(Point position)
        => HitContainerBreakpoint(position)?.ToggleBreakpoint ?? HitContainerToggle(position);

    private QueryTreeWatch? HitBreakpoint(in PointerHit hit) => HitWatch(hit, 0);

    private QueryTreeWatch? HitStepWatch(in PointerHit hit) => HitWatch(hit, BreakpointSpace) is { StepNext: not null } watch ? watch : null;

    private QueryTreeWatch? HitWatch(in PointerHit hit, float inset)
    {
        if (hit.Row is not { } row || (row.IsData && Scene?.IsValueVisible == false) || hit.Zoom < DetailZoom)
        {
            return null;
        }

        var (x, unit, columns) = (hit.X, hit.Unit, hit.Columns);

        if (GetValueWatch(row) is { IsBreakable: true } watch
            && IsOnBreakpoint(x, GetBreakpointRight(row, hit.Rect, unit) - inset * unit, unit))
        {
            return watch;
        }

        for (var cell = 0; cell < Math.Min(row.Cells.Count, columns.GetCellCount(row.Depth)); cell++)
        {
            if (row.Cells[cell].Watch is { IsBreakable: true } cellWatch
                && IsOnBreakpoint(x, columns.GetCellRight(row.Depth, cell) - inset * unit, unit))
            {
                return cellWatch;
            }
        }

        return null;
    }

    private void DrawBreakpoint(SKCanvas canvas,
                                QueryTreeWatch watch,
                                bool isHovered,
                                float right,
                                float middle,
                                float unit,
                                SKColor? idle = null)
    {
        if ((watch.IsBreakpoint ? Paints.Breakpoint : isHovered ? Paints.BreakpointGhost : idle) is not { } colour)
        {
            return;
        }

        Paints.Shape.Color = colour;

        canvas.DrawCircle(right - BreakpointSpace * unit / 2, middle, BreakpointRadius * unit, Paints.Shape);
    }

    private float DrawWatch(SKCanvas canvas, QueryTreeWatch watch, bool isHovered, float right, float middle, float unit)
    {
        if (!watch.IsBreakable)
        {
            return right;
        }

        DrawBreakpoint(canvas, watch, isHovered, right, middle, unit);

        right -= BreakpointSpace * unit;

        if (watch.StepNext is null)
        {
            return right;
        }

        if (isHovered)
        {
            var height = 2 * BreakpointRadius * unit;

            DrawStep(canvas, right - (BreakpointSpace * unit + height * StepWidthShare) / 2, middle, height, IsStepBack, Paints.Step);
        }

        return right - BreakpointSpace * unit;
    }

    private void UpdateChanges(QueryTreeScene? scene)
    {
        var now = Environment.TickCount64;

        var shown = new HashSet<(long Node, int Row, int Cell)>();

        var calls = new HashSet<(long Node, int Row)>();

        foreach (var node in scene?.Nodes ?? [])
        {
            for (var index = 0; index < node.Rows.Count; index++)
            {
                var row = node.Rows[index];

                if (row.CurrentCall is { } call)
                {
                    UpdateCallFade(calls, (node.Id, index), GetCurrentCallFill(call), now);

                    if (call.Return is not null && GetValueWatch(row) is { } returnWatch)
                    {
                        UpdateChange(shown, (node.Id, index, -1), returnWatch, now);
                    }

                    continue;
                }

                if (!IsChangeVisible(row))
                {
                    continue;
                }

                if (GetValueWatch(row) is { } watch)
                {
                    UpdateChange(shown, (node.Id, index, -1), watch, now);
                }

                for (var cell = 0; cell < row.Cells.Count; cell++)
                {
                    if (row.Cells[cell].Watch is { } cellWatch)
                    {
                        UpdateChange(shown, (node.Id, index, cell), cellWatch, now);
                    }
                }
            }
        }

        foreach (var key in ChangeFades.Keys.Where(k => !shown.Contains(k)).ToList())
        {
            ChangeFades.Remove(key);
        }

        foreach (var key in CallFades.Keys.Where(k => !calls.Contains(k)).ToList())
        {
            CallFades.Remove(key);
        }
    }

    private void UpdateCallFade(HashSet<(long Node, int Row)> shown, (long Node, int Row) key, SKColor colour, long now)
    {
        shown.Add(key);

        if (CallFades.TryGetValue(key, out var fade))
        {
            fade.Set(colour, now);
        }
        else
        {
            CallFades[key] = new ColourFade(colour);
        }
    }

    private void UpdateChange(HashSet<(long Node, int Row, int Cell)> shown,
                              (long Node, int Row, int Cell) key,
                              QueryTreeWatch watch,
                              long now)
    {
        shown.Add(key);

        if (watch.IsChanged && ValueCells.Contains(key))
        {
            if (!ChangeFades.TryGetValue(key, out var fade))
            {
                fade = new HighlightFade();

                ChangeFades[key] = fade;
            }

            if (watch.IsFlashed)
            {
                fade.Flash(now);
            }
            else
            {
                fade.Light(now);
            }
        }
        else if (ChangeFades.TryGetValue(key, out var lit))
        {
            lit.Fade(now);
        }
    }

    private static HashSet<(long Node, int Row, int Cell)> GetValueCells(QueryTreeScene? scene)
    {
        var cells = new HashSet<(long Node, int Row, int Cell)>();

        foreach (var node in scene?.Nodes ?? [])
        {
            for (var index = 0; index < node.Rows.Count; index++)
            {
                var row = node.Rows[index];

                if (row.Detail.Length > 0 || row.CurrentCall is { Return.Length: > 0 })
                {
                    cells.Add((node.Id, index, -1));
                }

                for (var cell = 0; cell < row.Cells.Count; cell++)
                {
                    if (row.Cells[cell].Text.Length > 0)
                    {
                        cells.Add((node.Id, index, cell));

                        cells.Add((node.Id, index, -1));
                    }
                }
            }
        }

        return cells;
    }

    private bool IsFading(long now)
        => FlowFades.Values.Any(f => f.Fade.IsFading(now))
           || ChangeFades.Values.Any(f => f.IsFading(now))
           || CallFades.Values.Any(f => f.IsFading(now));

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
