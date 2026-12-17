using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Layout;
using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Trace.QueryTree;

internal sealed class QueryTreeTextMeasurer : IDisposable
{
    public const float NameSize = 12;

    public const float DetailSize = 12;

    public const float TextPadding = 6;

    public const float RowColumnGap = 10;

    public const float BadgeShare = 0.55f;

    public const float BadgeSize = 9;

    public const float BadgePadding = 5;

    public const float BadgeGap = 4;

    public const float BreakpointSpace = 12;

    public const float HeaderBreakpointSpace = 15;

    public const float HeaderChevronGap = 2;

    private const float RowNameShare = 0.55f;

    private const float TableNameShare = 0.4f;

    private const float FitExtent = 100000;

    private const float FitSlack = 2;

    private const float ColumnSnap = 5;

    public SKFont NameFont { get; } = CreateFont(TextTypeface);

    public SKFont DetailFont { get; } = CreateFont(TextTypeface);

    public SKFont AddressFont { get; } = CreateFont(AddressTypeface);

    public SKFont BadgeFont { get; } = CreateFont(BadgeTypeface);

    public SKFont OperatorFont { get; } = CreateFont(OperatorTypeface);

    public SKFont SubHeaderFont { get; } = CreateFont(BadgeTypeface);

    private static SKTypeface TextTypeface { get; } = SKTypeface.FromFamilyName("Segoe UI Variable Text") ?? SKTypeface.Default;

    private static SKTypeface AddressTypeface { get; } = SKTypeface.FromFamilyName("Consolas") ?? SKTypeface.Default;

    private static SKTypeface OperatorTypeface { get; } =
        SKTypeface.FromFamilyName("Segoe UI Variable Text", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
        ?? SKTypeface.Default;

    private static SKTypeface BadgeTypeface { get; } =
        SKTypeface.FromFamilyName("Segoe UI Variable Text", SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
        ?? SKTypeface.Default;

    public double GetFitWidth(QueryTreeNode node, QueryTreeRow? row)
        => row is not null ? Math.Ceiling(GetRowsRight(node, row) + TextPadding + FitSlack) : GetFitWidth(node);

    public double GetFitWidth(QueryTreeNode node)
    {
        var width = GetTitleSpace(node);

        if (node.Operator is { } name)
        {
            width = Math.Max(width, GetOperatorSpace(name));
        }

        if (node.Rows.Count > 0)
        {
            width = Math.Max(width, GetRowsRight(node, null) + TextPadding);
        }
        else if (node.Detail.Length > 0 && node.Operator is null)
        {
            DetailFont.Size = DetailSize;

            width = Math.Max(width, TextPadding + DetailFont.MeasureText(node.Detail.AsSpan().TrimEnd()) + TextPadding);
        }

        return Math.Ceiling(width + FitSlack);
    }

    public double GetFoldedWidth(QueryTreeNode node)
        => Math.Ceiling(GetOperatorSpace(node.Operator ?? string.Empty)
                        + (node.ContainerBadge is { } badge ? BadgeGap + GetBadgeWidth(badge.Name) : 0)
                        + (node.ContainerWatch is null ? 0 : HeaderBreakpointSpace)
                        + QueryTreeNode.ChevronSpace
                        + QueryTreeControl.ContainerChevronMargin
                        - 2 * GraphLayout.PanelPadding
                        + FitSlack);

    public double GetCellsWidth(QueryTreeNode node)
    {
        var columns = GetRowColumns(node, new SKRect(0, 0, FitExtent, 0), 1);

        var width = 0f;

        for (var depth = 0; depth < columns.Cells.Length; depth++)
        {
            if (columns.GetCellCount(depth) > 0)
            {
                width += columns.Values[depth] - columns.Cells[depth][0];
            }
        }

        return width;
    }

    public double GetValueNameWidth(QueryTreeNode node)
    {
        NameFont.Size = DetailSize;

        return node.Rows.Count == 0 ? 0 : node.Rows.Max(r => GetValueNameSpace(r, 1));
    }

    public RowColumns GetRowColumns(QueryTreeNode node, SKRect rect, float unit)
    {
        NameFont.Size = DetailSize * unit;

        var left = rect.Left + TextPadding * unit;

        var right = rect.Right - TextPadding * unit;

        var gap = RowColumnGap * unit;

        var depths = 0;

        DetailFont.Size = DetailSize * unit;

        AddressFont.Size = DetailSize * unit;

        var offsetWidth = 0f;

        foreach (var row in node.Rows)
        {
            depths = Math.Max(depths, row.Depth + 1);

            if (row.Offset is not null)
            {
                offsetWidth = Math.Max(offsetWidth, AddressFont.MeasureText(row.OffsetText));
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
                indexWidths[row.Depth] = Math.Max(indexWidths[row.Depth], DetailFont.MeasureText(row.Index));
            }
        }

        var indexRight = left + indexWidths[0];

        if (indexWidths[0] > 0)
        {
            left = indexRight + gap;
        }

        var starts = new float[depths];

        var values = new float[depths];

        var lefts = new float[depths];

        var indexRights = new float[depths];

        var cells = new float[depths][];

        lefts[0] = left;

        for (var depth = 0; depth < depths; depth++)
        {
            var start = lefts[depth];

            indexRights[depth] = depth == 0 ? indexRight : start + indexWidths[depth];

            starts[depth] = depth > 0 && indexWidths[depth] > 0 ? indexRights[depth] + gap : start;

            var isParent = HasParent(node, depth);

            var widest = 0f;

            var labelWidest = 0f;

            for (var index = 0; index < node.Rows.Count; index++)
            {
                var row = node.Rows[index];

                if (row.Depth == depth && row.CurrentCall is { Return: not null } call)
                {
                    widest = Math.Max(widest, GetCallWidth(call));
                }
                else if (row.Depth == depth && !row.IsNameOnly)
                {
                    var width = row.IsVertical
                        ? (float)QueryTreeNode.VerticalNameWidth * unit
                        : NameFont.MeasureText(row.Name)
                          + GetGrowth(row.Name.Length, row.MaximumNameLength, QueryTreeNode.RowNameCharacterWidth, unit);

                    widest = Math.Max(widest, width);
                }
                else if (row.Depth == depth - 1 && row.Headings.Count > 0)
                {
                    widest = Math.Max(widest, NameFont.MeasureText(row.Headings[0]));
                }
                else if (QueryTreeRowLabel.HasLabel(row, depth))
                {
                    var chevron = QueryTreeRowLabel.GetToggleList(row, depth) is null ? 0 : (float)QueryTreeNode.ChevronSpace * unit;

                    labelWidest = GetLabelLines(node, index, depth)
                        .Aggregate(labelWidest, (w, l) => Math.Max(w, NameFont.MeasureText(l) + chevron));
                }
            }

            if (isParent)
            {
                widest = Math.Max(widest, labelWidest);
            }

            var share = node.Rows.Any(row => row.Depth == depth - 1 && row.Headings.Count > 0) ? TableNameShare : RowNameShare;

            var available = Math.Max(0, right - starts[depth]);

            var room = Math.Max(available * share, available - GetValueSpace(node, depth, unit) - gap);

            values[depth] = Snap(rect.Left, starts[depth] + Math.Min(widest, room) + gap, unit);

            var nameRight = values[depth];

            cells[depth] = new float[GetCellCount(node, depth)];

            for (var cell = 0; cell < cells[depth].Length; cell++)
            {
                cells[depth][cell] = values[depth];

                values[depth] += GetCellWidth(node, depth, cell, unit);
            }

            if (depth + 1 < depths)
            {
                lefts[depth + 1] = IsElementDepth(node, depth + 1) ? starts[depth]
                    : IsBoxDepth(node, depth + 1) ? values[depth]
                    : isParent ? nameRight
                    : Snap(rect.Left, starts[depth] + Math.Min(labelWidest, room) + gap, unit);
            }
        }

        return new RowColumns(starts, values, lefts, gap, indexRight, indexRights, cells, offsetRight);
    }

    public float GetValueNameSpace(QueryTreeRow row, float unit)
        => row.ValueName is { } name ? NameFont.MeasureText(name) + RowColumnGap * unit : 0;

    public IReadOnlyList<string> GetLabelLines(QueryTreeNode node, int index, int column)
        => QueryTreeRowLabel.Wrap(QueryTreeRowLabel.GetText(node.Rows[index], column),
                                  QueryTreeRowLabel.GetSpan(node.Rows, index, column),
                                  l => NameFont.MeasureText(l));

    public static int GetIdLength(string text, bool isAddress, bool isId)
        => isAddress ? AddressText.GetAddressLength(text) : isId ? AddressText.GetIdLength(text) : 0;

    public static bool IsSpanning(QueryTreeRow row) => row.IsNameOnly && row.Index.Length == 0;

    public static QueryTreeWatch? GetValueWatch(QueryTreeRow row)
        => row is { Headings.Count: 0, IsHeader: false } && (row.Cells.Count == 0 || row.IsData) ? row.Watch : null;

    public static float GetValueWatchSpace(QueryTreeRow row) => GetWatchSpace(GetValueWatch(row));

    public static bool IsChangeVisible(QueryTreeRow row) => !row.IsData || GetValueWatch(row) is { IsRecord: true };

    public static float GetWatchSpace(QueryTreeWatch? watch)
        => watch is not { IsBreakable: true } ? 0 : watch.StepNext is null ? BreakpointSpace : 2 * BreakpointSpace;

    public static float GetHeaderChevronGap(QueryTreeNode node)
        => node is { ToggleSummary: not null, Watch: null, Badges.Count: > 0 } ? HeaderChevronGap : 0;

    public void Dispose()
    {
        NameFont.Dispose();

        DetailFont.Dispose();

        AddressFont.Dispose();

        BadgeFont.Dispose();

        OperatorFont.Dispose();

        SubHeaderFont.Dispose();
    }

    private static float Snap(float origin, float position, float unit)
    {
        var step = ColumnSnap * unit;

        return origin + MathF.Ceiling((position - origin) / step) * step;
    }

    private float GetTitleSpace(QueryTreeNode node)
    {
        NameFont.Size = NameSize;

        var badges = GetBadgesWidth(node);

        var title = (node.HasExpression ? (float)(QueryTreeNode.ExpressionIconSize + QueryTreeNode.IconGap) : 0)
                    + NameFont.MeasureText(node.Name)
                    + GetGrowth(node.Name.Length, node.MaximumNameLength, QueryTreeNode.RowNameCharacterWidth, 1)
                    + (badges > 0 ? BadgeGap + badges : 0)
                    + (node.Watch is null ? 0 : HeaderBreakpointSpace)
                    + (node.ToggleSummary is null ? 0 : (float)QueryTreeNode.ChevronSpace)
                    + GetHeaderChevronGap(node);

        return TextPadding + Math.Max(title, badges / BadgeShare) + TextPadding;
    }

    private float GetOperatorSpace(string name)
    {
        OperatorFont.Size = NameSize;

        return TextPadding + (float)(QueryTreeNode.IconSize + QueryTreeNode.IconGap) + OperatorFont.MeasureText(name) + TextPadding;
    }

    private float GetBadgesWidth(QueryTreeNode node)
    {
        var total = 0f;

        foreach (var badge in node.Badges)
        {
            total += (total > 0 ? BadgeGap : 0) + GetBadgeWidth(badge.Name);
        }

        return total;
    }

    private float GetBadgeWidth(string name)
    {
        BadgeFont.Size = BadgeSize;

        return BadgeFont.MeasureText(name) + BadgePadding * 2;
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

            var nameLeft = IsSpanning(row) && row.Depth > 0 ? columns.Lefts[row.Depth] : columns.Starts[row.Depth];

            var valueLeft = row.IsValue ? nameLeft : columns.Values[row.Depth];

            var marks = (row.IsLinked ? (float)QueryTreeNode.ChevronSpace : 0)
                        + (row.IsExpression && row.IsLinked ? (float)QueryTreeNode.ExpressionIconSize + 2 : 0)
                        + GetValueWatchSpace(row);

            var reserve = row.IsData ? QueryTreeNode.DataValueWidth : QueryTreeNode.RowValueWidth;

            var end = row.CurrentCall is { } call ? GetCallEnd(call, nameLeft, valueLeft)
                : row.IsNameOnly ? nameLeft + NameFont.MeasureText(row.Name)
                : row.Detail.Length > 0 || row.MaximumDetailLength > 0 || row.MinimumValueWidth > 0
                    ? valueLeft
                      + GetValueNameSpace(row, 1)
                      + Math.Max(MeasureValue(row.Detail, row.IsAddress, row.IsId)
                                 + GetGrowth(GetValueLength(row.Detail), row.MaximumDetailLength, QueryTreeNode.RowValueCharacterWidth, 1),
                                 (float)QueryTreeNode.GetMinimumValueWidth(row, reserve))
                    : valueLeft;

            right = Math.Max(right, end + marks);

            if (row.Headings.Count > 1 && row.Depth + 1 < columns.Starts.Length)
            {
                right = Math.Max(right, columns.Values[row.Depth + 1] + NameFont.MeasureText(row.Headings[1]));
            }
        }

        return right;
    }

    private float GetCallEnd(QueryTreeCurrentCall call, float nameLeft, float valueLeft)
        => call.Return is { } returned
            ? valueLeft + Math.Max(DetailFont.MeasureText(returned), (float)QueryTreeNode.RowValueWidth)
            : nameLeft + GetCallWidth(call);

    private float GetCallWidth(QueryTreeCurrentCall call)
    {
        var widest = 0f;

        foreach (var chain in call.Chains)
        {
            widest = Math.Max(widest, DetailFont.MeasureText(chain));
        }

        return widest;
    }

    private static bool HasParent(QueryTreeNode node, int depth)
    {
        for (var index = 0; index < node.Rows.Count; index++)
        {
            if (node.Rows[index].Depth == depth && QueryTreeRowLabel.GetTableSpan(node.Rows, index) > 1)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBoxDepth(QueryTreeNode node, int depth)
    {
        QueryTreeRow? owner = null;

        var isFound = false;

        foreach (var row in node.Rows)
        {
            if (row.Depth < depth)
            {
                owner = row;
            }
            else if (row.Depth == depth)
            {
                if (owner is not { IsBoxTitle: true } || owner.Depth != depth - 1)
                {
                    return false;
                }

                isFound = true;
            }
        }

        return isFound;
    }

    private static bool IsElementDepth(QueryTreeNode node, int depth)
    {
        QueryTreeRow? owner = null;

        var isFound = false;

        foreach (var row in node.Rows)
        {
            if (row.Depth < depth)
            {
                owner = row;
            }
            else
            {
                if (owner is not { IsElementTitle: true } || owner.Depth != depth - 1)
                {
                    return false;
                }

                isFound = true;
            }
        }

        return isFound;
    }

    private float GetValueSpace(QueryTreeNode node, int depth, float unit)
    {
        var widest = 0f;

        foreach (var row in node.Rows)
        {
            if (row.Depth == depth
                && !row.IsNameOnly
                && (row.Detail.Length > 0 || row.MaximumDetailLength > 0 || row.MinimumValueWidth > 0))
            {
                var chevron = row.IsLinked ? (float)QueryTreeNode.ChevronSpace * unit : 0;

                var text = Math.Max(MeasureValue(row.Detail, row.IsAddress, row.IsId)
                                    + GetGrowth(GetValueLength(row.Detail),
                                                row.MaximumDetailLength,
                                                QueryTreeNode.RowValueCharacterWidth,
                                                unit),
                                    (float)row.MinimumValueWidth * unit)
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
                widest = Math.Max(widest, NameFont.MeasureText(row.Headings[1]));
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
                                  Math.Max(MeasureValue(item.Text, item.IsAddress, item.IsId)
                                           + GetGrowth(GetValueLength(item.Text),
                                                       item.MaximumLength,
                                                       QueryTreeNode.RowValueCharacterWidth,
                                                       unit),
                                           (float)item.MinimumWidth * unit)
                                  + GetWatchSpace(item.Watch) * unit);
            }
            else if (row.Depth == depth - 1 && cell < row.TableCellCount)
            {
                widest = Math.Max(widest, NameFont.MeasureText(row.Headings[QueryTreeRow.FirstCellHeading + cell]));
            }
        }

        return Math.Max((float)QueryTreeNode.CellWidth * unit, widest + RowColumnGap * unit);
    }

    private static float GetGrowth(int length, int maximum, double characterWidth, float unit)
        => Math.Max(0, maximum - length) * (float)characterWidth * unit;

    private float MeasureValue(string text, bool isAddress, bool isId)
    {
        var value = text.AsSpan().TrimEnd();

        var length = Math.Min(GetIdLength(text, isAddress, isId), value.Length);

        return AddressFont.MeasureText(value[..length]) + DetailFont.MeasureText(value[length..]);
    }

    private static int GetValueLength(string text) => text.AsSpan().TrimEnd().Length;

    private static SKFont CreateFont(SKTypeface typeface) => new(typeface)
    {
        Edging = SKFontEdging.Antialias,
        Hinting = SKFontHinting.None,
        Subpixel = true,
        BaselineSnap = true
    };

    public readonly record struct RowColumns(float[] Starts,
                                             float[] Values,
                                             float[] Lefts,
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

        public float GetLeftLine(int depth) => MathF.Round(Lefts[depth] - Gap / 2);

        public float GetLabelRight(int column) => (column + 1 < Lefts.Length ? Lefts[column + 1] : Values[column]) - Gap;

        public bool IsTable(int depth) => depth > 0 && depth < Starts.Length && Starts[depth] > Lefts[depth];
    }
}
