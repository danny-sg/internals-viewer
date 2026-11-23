using System;
using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeLayout
{
    public const double BoxWidth = 190;

    public const double MaximumBoxWidth = 360;

    public const double BoxHeight = 44;

    public const double HeaderHeight = CompilationTreeBox.HeaderHeight;

    public const double RowColumnGap = 10;

    private const double LaneGap = 6;

    private const double PortGap = 5;

    private const double LinkGap = 8;

    private const double MinimumRun = 12;

    private const int MaximumSpacingPasses = 2;

    private const int MaximumRouteTries = 24;

    private const double TextPadding = 12;

    private const double NameCharacterWidth = 7;

    private const double BadgeCharacterWidth = 5.6;

    private const double BadgeSpace = 14;

    private const double RowNameCharacterWidth = 6.2;

    private const double RowValueCharacterWidth = 6.7;

    public const double RowGap = 12;

    public const double ColumnGap = 20;

    public const double LevelGap = 40;

    public const double Margin = 16;

    private CompilationTreeLayout(IReadOnlyList<CompilationTreeLayoutItem> items)
    {
        Items = items;

        Children = new List<int>[items.Count];

        Widths = new double[items.Count];

        Heights = new double[items.Count];

        Above = new double[items.Count];

        Before = new double[items.Count];

        var indexOfNode = new Dictionary<long, int>();

        for (var index = 0; index < items.Count; index++)
        {
            indexOfNode[items[index].Box.Node] = index;

            Children[index] = [];
        }

        for (var index = 0; index < items.Count; index++)
        {
            if (indexOfNode.TryGetValue(items[index].Parent, out var parent) && parent != index)
            {
                Children[parent].Add(index);
            }
            else
            {
                Roots.Add(index);
            }
        }
    }

    private IReadOnlyList<CompilationTreeLayoutItem> Items { get; }

    private List<int>[] Children { get; }

    private List<int> Roots { get; } = [];

    private double[] Widths { get; }

    private double[] Heights { get; }

    private double[] Above { get; }

    private double[] Before { get; }

    private List<CompilationTreeLine> Lines { get; } = [];

    private List<CompilationTreeConnection> Connections { get; } = [];

    private List<CompilationTreeConnection> LinkConnections { get; } = [];

    public static CompilationTreeScene Build(IReadOnlyList<CompilationTreeLayoutItem> items,
                                             int focus = -1,
                                             IReadOnlyList<CompilationTreeLink>? links = null)
    {
        if (items.Count == 0)
        {
            return CompilationTreeScene.Empty;
        }

        foreach (var item in items)
        {
            item.Box.Width = GetWidth(item.Box);

            item.Box.Height = GetHeight(item.Box);
        }

        var layout = new CompilationTreeLayout(items);

        var (width, height) = layout.Arrange(links ?? []);

        for (var pass = 0; pass < MaximumSpacingPasses && layout.AddSpace(); pass++)
        {
            (width, height) = layout.Arrange(links ?? []);
        }

        var right = layout.Lines.Select(l => Math.Max(l.X1, l.X2)).DefaultIfEmpty(0).Max() + Margin;

        var bottom = layout.Lines.Select(l => Math.Max(l.Y1, l.Y2)).DefaultIfEmpty(0).Max() + Margin;

        return new CompilationTreeScene([.. items.Select(i => i.Box)],
                                        layout.Lines,
                                        layout.Connections,
                                        Math.Max(width, right),
                                        Math.Max(height, bottom),
                                        focus);
    }

    private (double Width, double Height) Arrange(IReadOnlyList<CompilationTreeLink> links)
    {
        Lines.Clear();

        Connections.Clear();

        LinkConnections.Clear();

        var left = Margin;

        var height = 0d;

        foreach (var root in Roots)
        {
            left += Before[root];

            Measure(root);

            Place(root, left, Margin + Above[root]);

            left += Widths[root] + ColumnGap;

            height = Math.Max(height, Above[root] + Heights[root]);
        }

        AddLinks(links);

        return (left - ColumnGap + Margin, height + Margin * 2);
    }

    private bool AddSpace()
    {
        var rows = new Dictionary<(int Upper, int Lower), int>();

        var columns = new Dictionary<(int Left, int Right), int>();

        foreach (var line in LinkConnections.SelectMany(c => c.Lines))
        {
            var isHorizontal = IsHorizontal(line);

            if (Math.Abs(line.X2 - line.X1) + Math.Abs(line.Y2 - line.Y1) < MinimumRun)
            {
                continue;
            }

            if (GetChannel(line, isHorizontal) is not { } channel)
            {
                continue;
            }

            var counts = isHorizontal ? rows : columns;

            counts[channel] = counts.GetValueOrDefault(channel) + 1;
        }

        var isChanged = false;

        foreach (var ((upper, lower), count) in rows)
        {
            var gap = Items[lower].Box.Y - (Items[upper].Box.Y + Items[upper].Box.Height);

            var missing = GetNeed(count) - gap;

            if (missing > 1)
            {
                Above[lower] += missing;

                isChanged = true;
            }
        }

        foreach (var ((leftItem, rightItem), count) in columns)
        {
            var gap = Items[rightItem].Box.X - (Items[leftItem].Box.X + Items[leftItem].Box.Width);

            var missing = GetNeed(count) - gap;

            if (missing > 1)
            {
                Before[rightItem] += missing;

                isChanged = true;
            }
        }

        return isChanged;
    }

    private static double GetNeed(int count) => (count + 1) * LinkGap + 2 * CompilationTreeRouter.Clearance;

    private (int First, int Second)? GetChannel(CompilationTreeLine line, bool isHorizontal)
    {
        var (low, high) = isHorizontal
            ? (Math.Min(line.X1, line.X2), Math.Max(line.X1, line.X2))
            : (Math.Min(line.Y1, line.Y2), Math.Max(line.Y1, line.Y2));

        var at = isHorizontal ? line.Y1 : line.X1;

        int? first = null;

        int? second = null;

        for (var index = 0; index < Items.Count; index++)
        {
            var box = Items[index].Box;

            var (start, end, across, acrossEnd) = isHorizontal
                ? (box.X, box.X + box.Width, box.Y, box.Y + box.Height)
                : (box.Y, box.Y + box.Height, box.X, box.X + box.Width);

            if (start >= high || end <= low)
            {
                continue;
            }

            if (acrossEnd <= at && (first is not { } found || acrossEnd > GetEnd(found, isHorizontal)))
            {
                first = index;
            }

            if (across >= at && (second is not { } next || across < GetStart(next, isHorizontal)))
            {
                second = index;
            }
        }

        return first is { } upper && second is { } lower ? (upper, lower) : null;
    }

    private double GetStart(int item, bool isHorizontal) => isHorizontal ? Items[item].Box.Y : Items[item].Box.X;

    private double GetEnd(int item, bool isHorizontal)
        => isHorizontal ? Items[item].Box.Y + Items[item].Box.Height : Items[item].Box.X + Items[item].Box.Width;

    private void Measure(int item)
    {
        foreach (var child in Children[item])
        {
            Measure(child);
        }

        var below = GetBelow(item);

        var side = GetSide(item);

        var main = GetTreeWidth(item, below);

        var mainHeight = GetTreeHeight(item, below);

        if (side.Count == 0)
        {
            Widths[item] = main;

            Heights[item] = mainHeight;

            return;
        }

        var tops = GetSideTops(side);

        Widths[item] = main + GetSideGap(side.Count) + GetColumnSpace(side) + side.Max(c => Widths[c]);

        Heights[item] = Math.Max(mainHeight, tops[^1] + Heights[side[^1]]);
    }

    private List<int> GetBelow(int item) => [.. Children[item].Where(c => Items[c].Row < 0)];

    private List<int> GetSide(int item) => [.. Children[item].Where(c => Items[c].Row >= 0).OrderBy(c => Items[c].Row)];

    private double GetTreeWidth(int item, List<int> below)
        => Math.Max(Items[item].Box.Width, below.Count > 0 ? GetRowWidth(below) : 0);

    private double GetTreeHeight(int item, List<int> below)
        => Items[item].Box.Height + (below.Count > 0 ? GetLevelGap(below) + below.Max(c => Heights[c]) : 0);

    private List<double> GetSideTops(List<int> side)
    {
        var tops = new List<double>();

        var bottom = double.MinValue;

        foreach (var child in side)
        {
            var top = Math.Max(GetRowMiddle(Items[child].Row) - HeaderHeight / 2, bottom + RowGap + Above[child]);

            tops.Add(top);

            bottom = top + Heights[child];
        }

        return tops;
    }

    private static double GetSideGap(int count) => ColumnGap + count * LaneGap;

    private double GetColumnSpace(List<int> side) => side.Max(c => Before[c]);

    private double GetLevelGap(List<int> below) => LevelGap + below.Max(c => Above[c]);

    private static double GetRowMiddle(int row) => row < 0 ? HeaderHeight / 2 : HeaderHeight + (row + 0.5) * CompilationTreeBox.RowHeight;

    private double GetRowWidth(List<int> below) => below.Sum(c => Before[c] + Widths[c]) + (below.Count - 1) * ColumnGap;

    private void Place(int item, double left, double top)
    {
        var box = Items[item].Box;

        var below = GetBelow(item);

        var tree = GetTreeWidth(item, below);

        box.X = left + (tree - box.Width) / 2;

        box.Y = top;

        if (below.Count > 0)
        {
            PlaceBelow(box, below, left + (tree - GetRowWidth(below)) / 2);
        }

        var side = GetSide(item);

        if (side.Count > 0)
        {
            PlaceSide(box, side, left + tree + GetSideGap(side.Count) + GetColumnSpace(side));
        }
    }

    private void PlaceBelow(CompilationTreeBox box, List<int> below, double rowLeft)
    {
        var trunk = box.X + box.Width / 2;

        var gap = GetLevelGap(below);

        var bus = box.Y + box.Height + gap / 2;

        var rowTop = box.Y + box.Height + gap;

        var stem = new CompilationTreeLine(trunk, box.Y + box.Height, trunk, bus, false);

        var ends = new List<double> { trunk };

        var x = rowLeft;

        foreach (var child in below)
        {
            x += Before[child];

            Place(child, x, rowTop);

            var target = Items[child].Box;

            var centre = target.X + target.Width / 2;

            ends.Add(centre);

            var drop = new CompilationTreeLine(centre, bus, centre, rowTop, IsNew(child));

            Lines.Add(drop);

            AddConnection(box.Node, -1, target.Node, stem, new CompilationTreeLine(trunk, bus, centre, bus, false), drop);

            x += Widths[child] + ColumnGap;
        }

        Lines.Add(stem);

        Lines.Add(new CompilationTreeLine(ends.Min(), bus, ends.Max(), bus, false));
    }

    private void PlaceSide(CompilationTreeBox box, List<int> side, double column)
    {
        var tops = GetSideTops(side);

        for (var index = 0; index < side.Count; index++)
        {
            var child = side[index];

            Place(child, column, box.Y + tops[index]);

            var lane = column - (index + 1) * LaneGap;

            var target = Items[child].Box;

            var row = Items[child].Row;

            var sharing = side.Where(c => Items[c].Row == row).ToList();

            var port = (sharing.IndexOf(child) - (sharing.Count - 1) / 2.0) * PortGap;

            var route = GetRoute(box.X + box.Width,
                                 box.Y + GetRowMiddle(row) + port,
                                 lane,
                                 target.X,
                                 target.Y + HeaderHeight / 2,
                                 IsNew(child));

            Lines.AddRange(route);

            Connections.Add(new CompilationTreeConnection(box.Node, row, target.Node, route));
        }
    }

    private void AddConnection(long source, int row, long target, params CompilationTreeLine[] lines)
        => Connections.Add(new CompilationTreeConnection(source, row, target, lines.Where(l => l.X1 != l.X2 || l.Y1 != l.Y2).ToList()));

    private void AddLinks(IReadOnlyList<CompilationTreeLink> links)
    {
        var boxes = Items.ToDictionary(i => i.Box.Node, i => i.Box);

        var router = new CompilationTreeRouter(Items.Select(i => i.Box).ToList(), LinkGap);

        router.Add(Lines);

        var exits = new Dictionary<(long Source, int Row), int>();

        var entries = new Dictionary<long, int>();

        foreach (var link in links)
        {
            if (!boxes.TryGetValue(link.Source, out var source) || !boxes.TryGetValue(link.Target, out var target))
            {
                continue;
            }

            var exit = exits.GetValueOrDefault((link.Source, link.Row));

            exits[(link.Source, link.Row)] = exit + 1;

            var entry = entries.GetValueOrDefault(link.Target) + 1;

            entries[link.Target] = entry;

            var toY = target.Y + HeaderHeight / 2 + GetOffset(entry, HeaderHeight);

            var route = GetLinkRoute(router, source, link.Row, exit, target, toY);

            Lines.AddRange(route);

            router.Add(route);

            var connection = new CompilationTreeConnection(link.Source, link.Row, link.Target, route);

            Connections.Add(connection);

            LinkConnections.Add(connection);
        }
    }

    private List<CompilationTreeLine> GetLinkRoute(CompilationTreeRouter router,
                                                   CompilationTreeBox source,
                                                   int row,
                                                   int exit,
                                                   CompilationTreeBox target,
                                                   double toY)
    {
        var height = row >= 0 ? CompilationTreeBox.RowHeight : HeaderHeight;

        var fromY = source.Y + GetRowMiddle(row) + GetOffset(exit, height);

        return router.Route(source, fromY, target, toY) ?? GetFallbackRoute(source, row, target);
    }

    private List<CompilationTreeLine> GetFallbackRoute(CompilationTreeBox source, int row, CompilationTreeBox target)
    {
        var middle = source.Y + GetRowMiddle(row);

        var isRight = target.X >= source.X + source.Width;

        var isLeft = !isRight && target.X + target.Width <= source.X;

        var fromX = isLeft ? source.X : source.X + source.Width;

        var toX = isRight ? target.X : target.X + target.Width;

        var step = isRight ? -LaneGap : LaneGap;

        var baseLane = isRight ? target.X - LaneGap : isLeft ? toX + LaneGap : Math.Max(fromX, toX) + LaneGap;

        for (var attempt = 0; attempt < MaximumRouteTries; attempt++)
        {
            var fromY = middle + GetPort(attempt / 6);

            var toY = target.Y + HeaderHeight / 2 + GetPort(attempt % 3 + 1);

            var lane = baseLane + step * (attempt % 6);

            var route = GetRoute(fromX, fromY, lane, toX, toY, false);

            if (route.All(r => !Overlaps(r)))
            {
                return route;
            }
        }

        return GetRoute(fromX, middle, baseLane, toX, target.Y + HeaderHeight / 2, false);
    }

    private static double GetPort(int index) => index == 0 ? 0 : (index % 2 == 1 ? -1 : 1) * ((index + 1) / 2) * PortGap;

    private static double GetOffset(int index, double height) => Math.Clamp(GetPort(index), 1 - height / 2, height / 2 - 1);

    private bool Overlaps(CompilationTreeLine line) => Lines.Any(l => IsCollinear(l, line));

    private static bool IsCollinear(CompilationTreeLine first, CompilationTreeLine second)
        => IsHorizontal(first) == IsHorizontal(second)
           && (IsHorizontal(first)
                   ? Math.Abs(first.Y1 - second.Y1) < 1 && Shares(first.X1, first.X2, second.X1, second.X2)
                   : Math.Abs(first.X1 - second.X1) < 1 && Shares(first.Y1, first.Y2, second.Y1, second.Y2));

    private static bool IsHorizontal(CompilationTreeLine line) => Math.Abs(line.Y1 - line.Y2) < 0.5;

    private static bool Shares(double a1, double a2, double b1, double b2)
        => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)) > 1;

    private static List<CompilationTreeLine> GetRoute(double fromX, double fromY, double lane, double toX, double toY, bool isNew)
    {
        var route = new List<CompilationTreeLine> { new(fromX, fromY, lane, fromY, isNew) };

        if (Math.Abs(toY - fromY) > 0.5)
        {
            route.Add(new CompilationTreeLine(lane, fromY, lane, toY, isNew));
        }

        route.Add(new CompilationTreeLine(lane, toY, toX, toY, isNew));

        return route;
    }

    private static double GetHeight(CompilationTreeBox box)
        => box.Rows.Count > 0
            ? HeaderHeight + box.Rows.Count * CompilationTreeBox.RowHeight
            : box.IsStage || box.Detail.Length > 0
                ? BoxHeight
                : HeaderHeight;

    private static double GetWidth(CompilationTreeBox box)
    {
        var title = box.Name.Length * NameCharacterWidth
                    + box.Badges.Sum(b => b.Name.Length * BadgeCharacterWidth + BadgeSpace)
                    + TextPadding * 2;

        if (box.Rows.Count == 0)
        {
            return Math.Clamp(title, BoxWidth, MaximumBoxWidth);
        }

        var names = new double[box.Rows.Max(r => r.Depth) + 1];

        foreach (var row in box.Rows)
        {
            names[row.Depth] = Math.Max(names[row.Depth], row.Name.Length * RowNameCharacterWidth);
        }

        var widest = box.Rows.Max(r => names.Take(r.Depth + 1).Sum(n => n + RowColumnGap) + r.Detail.Length * RowValueCharacterWidth);

        return Math.Clamp(Math.Max(widest + TextPadding, title), BoxWidth, MaximumBoxWidth);
    }

    private bool IsNew(int item) => Items[item].IsNewLink || Items[item].Box.IsNew;
}
