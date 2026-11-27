using System;
using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation.Enums;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeLayout
{
    public const double BoxWidth = 190;

    public const double MaximumBoxWidth = 360;

    public const double MaximumTableWidth = 520;

    public const double BoxHeight = 44;

    public const double RowValueWidth = 150;

    public const double HeaderHeight = CompilationTreeBox.HeaderHeight;

    public const double RowColumnGap = 10;

    private const double LaneGap = 6;

    private const double HatGap = 6;

    private const double OwnedIndent = 24;

    private const double OwnedLaneGap = 12;

    private const double PanelPadding = 6;

    private const double ContainerMargin = 8;

    private const double LabelCharacterWidth = 5.6;

    private const double LabelPadding = 2;

    private const double LabelHeight = 16;

    private const double LabelGap = 4;

    private const double LabelOffset = 2;

    private const double HopLaneGap = 3 * CompilationTreeHop.Radius;

    private const double PortGap = 5;

    private const double LinkGap = 12;

    private const double MinimumRun = 12;

    private const int MaximumSpacingPasses = 1;

    private const double RerouteWorkShare = 3;

    private const int MaximumShiftPasses = 3;

    private const int MaximumShiftSteps = 40;

    private const double ShiftStep = 6;

    private const double MinimumArm = LinkGap;

    private const double ContainerSideGap = 4 * LinkGap;

    private const double OutsideClearance = 2 * LinkGap;

    private const double ArrowLeadIn = 5;

    private const int MaximumLeadSteps = 4;

    private const int MaximumOrderedGroups = 7;

    private const double TreeCrossingWeight = 400;

    private const double LaneCrossingWeight = 400;

    private const double LinkCrossingWeight = 600;

    private const int MaximumRouteTries = 24;

    private const double Tolerance = 0.5;

    private const double TextPadding = 12;

    private const double NameCharacterWidth = 7;

    private const double BadgeCharacterWidth = 5.6;

    private const double BadgeSpace = 14;

    private const double RowNameCharacterWidth = 6.7;

    private const double RowValueCharacterWidth = 7.3;

    public const double RowGap = 12;

    public const double OutsideDrop = RowGap / 2;

    public const double ColumnGap = 20;

    public const double LevelGap = 40;

    public const double Margin = 16;

    private CompilationTreeLayout(IReadOnlyList<CompilationTreeLayoutItem> items,
                                  TraceCompileDirection direction,
                                  CompilationTreeLineage lineage,
                                  IEnumerable<long> outputs)
    {
        Items = items;

        var outputNodes = outputs.ToHashSet();

        OutputItems = [.. Enumerable.Range(0, items.Count).Where(i => outputNodes.Contains(items[i].Box.Node))];

        Flow = new CompilationTreeFlow([.. items.Select(i => i.Box)], lineage);

        IsLeftRight = direction == TraceCompileDirection.LeftRight;

        Children = new List<int>[items.Count];

        Widths = new double[items.Count];

        Heights = new double[items.Count];

        Above = new double[items.Count];

        Before = new double[items.Count];

        MainWidths = new double[items.Count];

        OwnedWidths = new double[items.Count];

        OwnedHeights = new double[items.Count];

        OwnedTops = new double[items.Count];

        BoxOffsets = new double[items.Count];

        Insets = new double[items.Count];

        SideShifts = new double[items.Count];

        BottomContainers = new long?[items.Count];

        LaneGaps = new double[items.Count];

        Array.Fill(LaneGaps, LaneGap);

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

    private bool IsLeftRight { get; }

    private List<int>[] Children { get; }

    private List<int> Roots { get; } = [];

    private double[] Widths { get; }

    private double[] Heights { get; }

    private double[] Above { get; }

    private double[] Before { get; }

    private double[] MainWidths { get; }

    private double[] OwnedWidths { get; }

    private double[] OwnedHeights { get; }

    private double[] OwnedTops { get; }

    private Dictionary<string, double> AlignLefts { get; } = [];

    private Dictionary<int, List<int>> OwnedOrders { get; } = [];

    private double[] BoxOffsets { get; }

    private double[] Insets { get; }

    private double[] SideShifts { get; }

    private long?[] BottomContainers { get; }

    private double[] LaneGaps { get; }

    private Dictionary<long, CompilationTreeContainer> Containers { get; } = [];

    private Dictionary<long, CompilationTreePanel> Panels { get; } = [];

    private List<(int Item, CompilationTreeLine Line)> SideLanes { get; } = [];

    private List<CompilationTreeLine> Lines { get; } = [];

    private List<CompilationTreeConnection> Connections { get; } = [];

    private List<CompilationTreeLine> LinkLines { get; } = [];

    private List<CompilationTreeLabel> Labels { get; } = [];

    private HashSet<long> OutsideNodes => field ??= [.. Items.Where(i => i.Box.IsOutside).Select(i => i.Box.Node)];

    private HashSet<long> OwnedNodes => field ??= IsLeftRight ? [.. Items.Where(i => i.IsOwned).Select(i => i.Box.Node)] : [];

    private CompilationTreeRouter? Router { get; set; }

    private HashSet<int> RightPlaced { get; } = [];

    private HashSet<int> OutputItems { get; }

    private CompilationTreeFlow Flow { get; }

    private double EndLead => Flow.HasData ? CompilationTreeConnection.ArrowLength + ArrowLeadIn : RowGap / 2;

    private List<LinkRoute> Routes { get; } = [];

    private HashSet<CompilationTreeConnection> LinkConnections { get; } = [];

    public static CompilationTreeScene Build(IReadOnlyList<CompilationTreeLayoutItem> items,
                                             int focus = -1,
                                             IReadOnlyList<CompilationTreeLink>? links = null,
                                             TraceCompileDirection direction = TraceCompileDirection.TopDown,
                                             CompilationTreeLineage? lineage = null)
    {
        if (items.Count == 0)
        {
            return CompilationTreeScene.Empty;
        }

        foreach (var item in items)
        {
            SetVertical(item.Box);

            item.Box.Width = GetWidth(item.Box);

            item.Box.Height = GetHeight(item.Box);
        }

        MatchHatWidths(items);

        var outputs = direction == TraceCompileDirection.LeftRight ? FindOutputs(items, links ?? []) : new Dictionary<long, long>();

        if (outputs.Count > 0)
        {
            links = [.. items.Where(i => outputs.ContainsKey(i.Box.Node)).Select(i => new CompilationTreeLink(i.Parent, i.Row, i.Box.Node)),
                     .. links ?? []];

            items = [.. items.Select(i => outputs.TryGetValue(i.Box.Node, out var root) ? i with { Parent = root } : i)];

            foreach (var item in items.Where(i => outputs.ContainsKey(i.Box.Node)))
            {
                item.Box.Container = outputs[item.Box.Node];
            }
        }

        var layout = new CompilationTreeLayout(items, direction, lineage ?? CompilationTreeLineage.Empty, outputs.Keys);

        layout.SetRightPlaced(links ?? []);

        var (width, height) = layout.Arrange(links ?? []);

        var isMoved = false;

        for (var pass = 0; pass < MaximumSpacingPasses && layout.AddSpace(); pass++)
        {
            isMoved = pass + 1 == MaximumSpacingPasses;

            (width, height) = isMoved ? layout.ArrangeBoxes() : layout.Arrange(links ?? []);
        }

        if (layout.AlignColumns())
        {
            isMoved = true;

            (width, height) = layout.ArrangeBoxes();
        }

        if (layout.OrderOwnedGroups(links ?? []))
        {
            isMoved = true;
        }

        if (isMoved)
        {
            (width, height) = layout.Arrange(links ?? []);
        }

        layout.Reroute();

        layout.Shift();

        layout.ExtendLeads();

        layout.SetContainers();

        var right = layout.Lines.Select(l => Math.Max(l.X1, l.X2))
                          .Concat(items.Select(i => i.Box.X + i.Box.Width))
                          .DefaultIfEmpty(0)
                          .Max() + Margin;

        var bottom = layout.Lines.Select(l => Math.Max(l.Y1, l.Y2)).DefaultIfEmpty(0).Max() + Margin;

        return new CompilationTreeScene([.. items.Select(i => i.Box)],
                                        layout.Lines,
                                        layout.Connections,
                                        layout.GetHops(),
                                        Math.Max(width, right),
                                        Math.Max(height, bottom),
                                        focus)
        {
            Panels = [.. layout.Panels.Values],
            Containers = [.. layout.Containers.Values],
            Labels = [.. layout.Labels],
            Lineage = lineage ?? CompilationTreeLineage.Empty
        };
    }

    public static CompilationTreeScene Place(CompilationTreeScene laidOut,
                                             IEnumerable<CompilationTreeBox> boxes,
                                             CompilationTreeLineage? lineage = null)
    {
        var current = new Dictionary<long, CompilationTreeBox>();

        foreach (var box in boxes)
        {
            current.TryAdd(box.Node, box);
        }

        var placed = new List<CompilationTreeBox>();

        var hidden = new HashSet<long>();

        foreach (var laidOutBox in laidOut.Boxes)
        {
            if (current.TryGetValue(laidOutBox.Node, out var box) && IsSameShape(laidOutBox, box))
            {
                placed.Add(MoveTo(box, laidOutBox));
            }
            else
            {
                placed.Add(laidOutBox);

                hidden.Add(laidOutBox.Node);
            }
        }

        return new CompilationTreeScene(placed,
                                        laidOut.Lines,
                                        laidOut.Connections,
                                        laidOut.Hops,
                                        laidOut.Width,
                                        laidOut.Height,
                                        laidOut.Focus)
        {
            Panels = laidOut.Panels,
            Containers = laidOut.Containers,
            Labels = laidOut.Labels,
            ValuesHidden = hidden,
            Lineage = lineage ?? laidOut.Lineage
        };
    }

    private static bool IsSameShape(CompilationTreeBox laidOut, CompilationTreeBox box)
        => box.Rows.Count == laidOut.Rows.Count && box.IsCollapsed == laidOut.IsCollapsed && box.IsStage == laidOut.IsStage;

    private static CompilationTreeBox MoveTo(CompilationTreeBox box, CompilationTreeBox laidOut)
    {
        box.X = laidOut.X;

        box.Y = laidOut.Y;

        box.Width = laidOut.Width;

        box.Height = laidOut.Height;

        for (var index = 0; index < box.Rows.Count; index++)
        {
            box.Rows[index].IsVertical = laidOut.Rows[index].IsVertical;
        }

        return box;
    }

    private (double Width, double Height) Arrange(IReadOnlyList<CompilationTreeLink> links)
    {
        var size = ArrangeBoxes();

        AddLinks(links);

        return size;
    }

    private (double Width, double Height) ArrangeBoxes()
    {
        Lines.Clear();

        Labels.Clear();

        Connections.Clear();

        LinkLines.Clear();

        LinkConnections.Clear();

        SideLanes.Clear();

        var size = IsLeftRight ? ArrangeDown() : ArrangeAcross();

        SetContainers();

        return size;
    }

    private (double Width, double Height) ArrangeAcross()
    {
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

        return (left - ColumnGap + Margin, height + Margin * 2);
    }

    private (double Width, double Height) ArrangeDown()
    {
        var top = Margin;

        var width = 0d;

        foreach (var root in Roots)
        {
            top += Above[root];

            Measure(root);

            Place(root, Margin + Before[root], top);

            top += Heights[root] + ColumnGap;

            width = Math.Max(width, Before[root] + Widths[root]);
        }

        return (width + Margin * 2, top - ColumnGap + Margin);
    }

    private bool AddSpace()
    {
        var rows = new Dictionary<(int Upper, int Lower), int>();

        var columns = new Dictionary<(int Left, int Right), int>();

        foreach (var line in LinkLines)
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

        foreach (var (item, lane) in SideLanes)
        {
            if (LaneGaps[item] < HopLaneGap && Lines.Exists(l => IsCrossing(l, lane)))
            {
                LaneGaps[item] = HopLaneGap;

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

        var hat = GetHat(item);

        var below = GetBelow(item);

        var side = GetSide(item);

        var (main, mainHeight) = hat is { } wrapped ? MeasureHat(item, wrapped) : MeasureMain(item, below);

        if (hat is null && GetNear(item) is { Count: > 0 } near)
        {
            var tops = GetSideTops(item, near);

            main = Math.Max(main, GetNearColumn(item, below, near) + near.Max(c => Widths[c]));

            mainHeight = Math.Max(mainHeight, tops[^1] + Heights[near[^1]]);
        }

        MainWidths[item] = main;

        var width = main;

        var height = mainHeight;

        if (side.Count > 0)
        {
            var tops = GetSideTops(item, side);

            width = main + GetSideGap(item, side) + GetColumnSpace(side) + side.Max(c => Widths[c]);

            height = Math.Max(mainHeight, tops[^1] + Heights[side[^1]]);
        }

        OwnedTops[item] = height;

        SideShifts[item] = 0;

        Insets[item] = GetContainerInset(item) + GetOutputSpace(item);

        if (IsLeftRight && hat is null && side.Count > 0 && below.Count > 0
            && GetOutside(item, GetOwnedGroups(item, below)) is { Count: > 0 } outside)
        {
            FitOutside(item, side, outside, mainHeight, height);
        }

        Widths[item] = Math.Max(width + SideShifts[item], OwnedWidths[item]) + Insets[item];

        Heights[item] = Math.Max(Math.Max(height, OwnedTops[item] + OwnedHeights[item]), GetOutputHeight(item));

        BottomContainers[item] = OwnedTops[item] + OwnedHeights[item] < height
            ? BottomContainers[side[^1]]
            : GetBottomContainer(item, hat, below, side, height > mainHeight);
    }

    private void FitOutside(int item, List<int> side, List<int> outside, double mainHeight, double height)
    {
        var lineCount = Lines.Count;

        var connectionCount = Connections.Count;

        var laneCount = SideLanes.Count;

        Place(item, 0, 0);

        var sideAreas = GetAreas(side);

        var outsideAreas = GetAreas(outside);

        Lines.RemoveRange(lineCount, Lines.Count - lineCount);

        Connections.RemoveRange(connectionCount, Connections.Count - connectionCount);

        SideLanes.RemoveRange(laneCount, SideLanes.Count - laneCount);

        var mainRight = Insets[item] + MainWidths[item];

        var sideRight = sideAreas.Max(a => a.Right);

        var sideBottom = sideAreas.Max(a => a.Bottom);

        var outsideRight = outsideAreas.Max(a => a.Right);

        var outsideBottom = outsideAreas.Max(a => a.Bottom);

        var highest = mainHeight - height;

        var best = (Cost: double.MaxValue, Shift: 0d, Move: 0d);

        var moves = outsideAreas.SelectMany(o => sideAreas.Select(s => s.Bottom + OutsideClearance - o.Top))
                                .Append(highest)
                                .Where(m => m >= highest && m < -Tolerance)
                                .Append(0)
                                .Distinct();

        foreach (var move in moves)
        {
            var shift = move < -Tolerance ? GetSideShift(sideAreas, outsideAreas, move) : 0;

            var cost = Math.Max(mainRight, Math.Max(sideRight + shift, outsideRight))
                       * Math.Max(mainHeight, Math.Max(sideBottom, outsideBottom + move));

            if (cost < best.Cost - Tolerance
                || (Math.Abs(cost - best.Cost) <= Tolerance && (shift, move).CompareTo((best.Shift, best.Move)) < 0))
            {
                best = (cost, shift, move);
            }
        }

        OwnedTops[item] = height + best.Move;

        SideShifts[item] = best.Shift;
    }

    private List<(double Left, double Top, double Right, double Bottom)> GetAreas(List<int> roots)
    {
        var subtree = new HashSet<int>();

        foreach (var root in roots)
        {
            AddSubtree(root, subtree);
        }

        var boxes = subtree.Select(i => Items[i].Box).ToList();

        return [.. boxes.Select(b => (b.X, b.Y, b.X + b.Width, b.Y + b.Height)),
                .. boxes.Where(b => GetGroup(b) is not null).GroupBy(b => GetGroup(b)!.Value).Select(g => GetBounds([.. g]))];
    }

    private static double GetSideShift(List<(double Left, double Top, double Right, double Bottom)> sideAreas,
                                       List<(double Left, double Top, double Right, double Bottom)> outsideAreas,
                                       double move)
    {
        var blocked = new List<(double Low, double High)>();

        foreach (var outside in outsideAreas)
        {
            foreach (var side in sideAreas)
            {
                if (outside.Top + move < side.Bottom + OutsideClearance - Tolerance
                    && side.Top < outside.Bottom + move + OutsideClearance - Tolerance)
                {
                    blocked.Add((outside.Left - OutsideClearance - side.Right, outside.Right + OutsideClearance - side.Left));
                }
            }
        }

        var shift = 0d;

        for (var isMoved = true; isMoved;)
        {
            isMoved = false;

            foreach (var (low, high) in blocked)
            {
                if (shift > low + Tolerance && shift < high - Tolerance)
                {
                    shift = high;

                    isMoved = true;
                }
            }
        }

        return shift;
    }

    private long? GetBottomContainer(int item, int? hat, List<int> below, List<int> side, bool isSideLower)
    {
        if (IsLeftRight && below.Count > 0 && GetOutside(item, GetOwnedGroups(item, below)) is [.., var last])
        {
            return BottomContainers[last];
        }

        if (isSideLower)
        {
            return BottomContainers[side[^1]];
        }

        return hat is { } wrapped ? BottomContainers[wrapped] : GetGroup(Items[item].Box);
    }

    private double GetContainerInset(int item)
    {
        var box = Items[item].Box;

        if (!IsLeftRight || GetGroup(box) != box.Node)
        {
            return 0;
        }

        var inner = GetHat(item) ?? item;

        var below = GetBelow(inner);

        var lanes = below.Count > 0 ? GetOwnedGroups(inner, below).Count(g => IsInside(inner, g) && !IsRight(g)) : 0;

        var left = BoxOffsets[inner] - lanes * OwnedLaneGap - PanelPadding;

        return Math.Max(0, ContainerMargin - LaneGap - left);
    }

    private static long? GetGroup(CompilationTreeBox box) => box.Container ?? box.Panel;

    private static double GetBranchGap(long? upper, long? lower)
    {
        if (upper is not null && upper == lower)
        {
            return 0;
        }

        var edges = (upper is null ? 0 : 1) + (lower is null ? 0 : 1);

        return edges * (PanelPadding + ContainerMargin - RowGap / 2);
    }

    private static double GetStackGap(long? upper, long? lower)
    {
        if (upper is not null && upper == lower)
        {
            return 0;
        }

        var edges = (upper is null ? 0 : 1) + (lower is null ? 0 : 1);

        return edges == 0 ? 0 : Math.Max(0, edges * PanelPadding + ContainerMargin - RowGap);
    }

    private List<int> GetOutside(int item, List<List<int>> groups) => [.. groups.Where(g => !IsInside(item, g)).SelectMany(g => g)];

    private int? GetHat(int item) => Children[item].FirstOrDefault(c => Items[c].IsWrapped, -1) is >= 0 and var hat ? hat : null;

    private List<int> GetBelow(int item)
        => [.. Children[item].Where(c => !Items[c].IsWrapped
                                         && !RightPlaced.Contains(c)
                                         && !OutputItems.Contains(c)
                                         && (Items[c].IsOwned || !IsLeftRight && Items[c].Row < 0))];

    private List<int> GetSide(int item)
    {
        var below = GetBelow(item);

        return [.. Children[item].Where(c => !Items[c].IsWrapped
                                             && !RightPlaced.Contains(c)
                                             && !OutputItems.Contains(c)
                                             && !below.Contains(c))
                                 .OrderBy(c => Items[c].Row)];
    }

    private List<int> GetOutputs(int item) => [.. Children[item].Where(OutputItems.Contains)];

    private double GetOutputTop(int item) => Items[item].Box.Operator is not null ? CompilationTreeBox.OperatorHeight : 0;

    private double GetOutputSpace(int item)
        => GetOutputs(item) is { Count: > 0 } outputs ? outputs.Max(c => Before[c] + Widths[c]) + ColumnGap : 0;

    private double GetOutputHeight(int item)
        => GetOutputs(item) is { Count: > 0 } outputs
            ? GetOutputTop(item) + outputs.Sum(c => Above[c] + Heights[c]) + (outputs.Count - 1) * RowGap
            : 0;

    private void PlaceOutputs(int item, double left, double top)
    {
        var y = top + GetOutputTop(item);

        foreach (var output in GetOutputs(item))
        {
            y += Above[output];

            Place(output, left + Before[output], y);

            y += Heights[output] + RowGap;
        }
    }

    private List<int> GetNear(int item) => [.. Children[item].Where(RightPlaced.Contains).OrderBy(c => Items[c].Row)];

    private double GetNearColumn(int item, List<int> below, List<int> near)
    {
        var rightSpace = 0d;

        if (below.Count > 0 && GetOwnedGroups(item, below) is var groups && groups.FindLastIndex(IsRight) is >= 0 and var last)
        {
            rightSpace = GetOwnedLaneOffset(item, groups, last);
        }

        return BoxOffsets[item] + Items[item].Box.Width + rightSpace + GetSideGap(item, near) + GetColumnSpace(near);
    }

    private (double Width, double Height) MeasureMain(int item, List<int> below)
    {
        var box = Items[item].Box;

        OwnedWidths[item] = 0;

        OwnedHeights[item] = 0;

        if (below.Count == 0)
        {
            BoxOffsets[item] = 0;

            return (box.Width, box.Height);
        }

        if (IsLeftRight)
        {
            var groups = GetOwnedGroups(item, below);

            var leftLast = groups.FindLastIndex(g => !IsRight(g));

            var rightLast = groups.FindLastIndex(IsRight);

            BoxOffsets[item] = leftLast >= 0 ? GetOwnedLaneOffset(item, groups, leftLast) : 0;

            var rightSpace = rightLast >= 0 ? GetOwnedLaneOffset(item, groups, rightLast) : 0;

            OwnedWidths[item] = BoxOffsets[item]
                                + Math.Max(below.Max(c => OwnedIndent + Before[c] + Widths[c]), box.Width + rightSpace);

            List<int> inside = [.. groups.Where(g => IsInside(item, g)).SelectMany(g => g)];

            var upper = GetGroup(box);

            foreach (var child in GetOutside(item, groups))
            {
                var gap = RowGap + GetDropLift(child, false) + GetBranchGap(upper, GetGroup(Items[child].Box));

                OwnedHeights[item] += gap + Above[child] + Heights[child];

                upper = BottomContainers[child];
            }

            var insideWidth = inside.Count > 0 ? BoxOffsets[item] + inside.Max(c => OwnedIndent + Before[c] + Widths[c]) : 0;

            return (Math.Max(BoxOffsets[item] + box.Width + rightSpace, insideWidth),
                    box.Height + inside.Sum(c => RowGap + GetDropLift(c, true) + Above[c] + Heights[c]));
        }

        var width = GetTreeWidth(item, below);

        BoxOffsets[item] = (width - box.Width) / 2;

        return (width, GetTreeHeight(item, below));
    }

    private (double Width, double Height) MeasureHat(int item, int hat)
    {
        var box = Items[item].Box;

        var centre = BoxOffsets[hat] + Items[hat].Box.Width / 2;

        var offset = Math.Max(0, box.Width / 2 - centre);

        BoxOffsets[item] = offset + centre - box.Width / 2;

        return (Math.Max(offset + Widths[hat], offset + centre + box.Width / 2), box.Height + HatGap + Heights[hat]);
    }

    private List<List<int>> GetRowGroups(List<int> side)
        => [.. side.GroupBy(c => (Items[c].Row, Items[c].Box.IsOutside)).Select(g => g.ToList())];

    private bool IsOutside(List<int> group) => Items[group[0]].Box.IsOutside;

    private List<List<int>> GetOwnedGroups(int item, List<int> below)
    {
        var groups = below.GroupBy(c => Items[c].Row).OrderByDescending(g => g.Key).Select(g => g.ToList()).ToList();

        List<List<int>> ordered = OwnedOrders.TryGetValue(item, out var order)
            ? [.. groups.OrderBy(g => order.IndexOf(Items[g[0]].Row))]
            : groups;

        return [.. ordered.OrderBy(g => IsInside(item, g) ? 0 : 1)];
    }

    private bool IsInside(int item, List<int> group)
        => GetGroup(Items[item].Box) is { } container && GetGroup(Items[group[0]].Box) == container;

    private bool IsRight(List<int> group) => Items[group[0]].IsRight;

    private double GetOwnedLaneOffset(int item, List<List<int>> groups, int group)
        => groups.Take(group + 1).Count(g => IsRight(g) == IsRight(groups[group])) * OwnedLaneGap
           + (GetGroup(Items[item].Box) is not null && !IsInside(item, groups[group]) ? PanelPadding : 0);

    private double GetTreeWidth(int item, List<int> below)
        => Math.Max(Items[item].Box.Width, below.Count > 0 ? GetRowWidth(below) : 0);

    private double GetTreeHeight(int item, List<int> below)
        => Items[item].Box.Height + (below.Count > 0 ? GetLevelGap(below) + below.Max(c => Heights[c]) : 0);

    private List<double> GetSideTops(int item, List<int> side)
    {
        var tops = new List<double>();

        var bottom = double.MinValue;

        int? previous = null;

        foreach (var child in side)
        {
            var gap = previous is { } upper ? GetStackGap(BottomContainers[upper], GetGroup(Items[child].Box)) : 0;

            var middle = Items[child].Box.IsOutside ? Items[item].Box.Height + OutsideDrop : GetRowMiddle(Items[item].Box, Items[child].Row);

            var top = Math.Max(middle - HeaderHeight / 2, bottom + RowGap + Above[child] + gap);

            tops.Add(top);

            bottom = top + Heights[child];

            previous = child;
        }

        return tops;
    }

    private double GetSideGap(int item, List<int> side)
    {
        var lanes = GetRowGroups(side).Count(g => !IsOutside(g));

        var laneSpace = lanes > 0 ? GetFirstLane(item) + (lanes - 1) * LaneGaps[item] : 0;

        var isOtherGroup = side.Exists(c => GetGroup(Items[c].Box) is { } group && group != GetGroup(Items[item].Box));

        var containerGap = isOtherGroup ? ContainerSideGap : 0;

        return ColumnGap + laneSpace + containerGap;
    }

    private double GetColumnSpace(List<int> side) => side.Max(c => Before[c]);

    private double GetFirstLane(int item) => Math.Max(LaneGaps[item], EndLead);

    private bool IsEntering(int child, bool isInside) => !isInside && GetGroup(Items[child].Box) is not null;

    private double GetDropLift(int child, bool isInside) => IsEntering(child, isInside) ? 0 : EndLead - RowGap / 2;

    private double GetLevelGap(List<int> below) => LevelGap + below.Max(c => Above[c]);

    private static double GetRowMiddle(CompilationTreeBox box, int row)
        => row < 0 ? HeaderHeight / 2 : box.RowsTop + (row + 0.5) * CompilationTreeBox.RowHeight;

    private double GetRowWidth(List<int> below) => below.Sum(c => Before[c] + Widths[c]) + (below.Count - 1) * ColumnGap;

    private void Place(int item, double left, double top)
    {
        var box = Items[item].Box;

        PlaceOutputs(item, left, top);

        left += Insets[item];

        if (box.Align is { } name && AlignLefts.TryGetValue(name, out var column))
        {
            left = Math.Max(left, column - BoxOffsets[item]);
        }

        var tree = MainWidths[item];

        box.X = left + BoxOffsets[item];

        box.Y = top;

        if (GetHat(item) is { } hat)
        {
            PlaceHat(item, hat, left);
        }
        else if (GetBelow(item) is { Count: > 0 } below)
        {
            if (IsLeftRight)
            {
                PlaceOwned(item, below, top + OwnedTops[item]);
            }
            else
            {
                PlaceBelow(box, below, left + (tree - GetRowWidth(below)) / 2);
            }
        }

        if (GetHat(item) is null && GetNear(item) is { Count: > 0 } near)
        {
            PlaceSide(item, near, left + GetNearColumn(item, GetBelow(item), near));
        }

        var side = GetSide(item);

        if (side.Count > 0)
        {
            PlaceSide(item, side, left + tree + GetSideGap(item, side) + GetColumnSpace(side) + SideShifts[item]);
        }
    }

    private void PlaceHat(int item, int hat, double left)
    {
        var box = Items[item].Box;

        var centre = box.X + box.Width / 2;

        var childLeft = centre - BoxOffsets[hat] - Items[hat].Box.Width / 2;

        var childTop = box.Y + box.Height + HatGap;

        Place(hat, Math.Max(left, childLeft), childTop);

        var line = new CompilationTreeLine(centre, box.Y + box.Height, centre, childTop, IsNew(hat));

        Lines.Add(line);

        AddConnection(box, -1, Items[hat].Box.Node, line);
    }

    private void PlaceOwned(int item, List<int> below, double top)
    {
        var box = Items[item].Box;

        var groups = GetOwnedGroups(item, below);

        var insideY = box.Y + box.Height;

        var y = top;

        long? upper = GetGroup(box);

        for (var group = 0; group < groups.Count; group++)
        {
            var members = groups[group];

            var isInside = IsInside(item, members);

            var isRight = IsRight(members);

            var row = Items[members[0]].Row;

            var edge = isRight ? box.X + box.Width : box.X;

            var lane = isRight ? edge + GetOwnedLaneOffset(item, groups, group) : edge - GetOwnedLaneOffset(item, groups, group);

            var fromY = box.Y + GetRowMiddle(box, row);

            var isNew = members.All(IsNew);

            var stub = new CompilationTreeLine(edge, fromY, lane, fromY, isNew);

            double GetLeft(int child)
                => isRight
                    ? Math.Max(box.X + OwnedIndent, box.X + box.Width - OwnedIndent - Widths[child]) + Before[child]
                    : box.X + OwnedIndent + Before[child];

            Lines.Add(stub);

            var bottom = fromY;

            foreach (var child in members)
            {
                if (isInside)
                {
                    insideY += RowGap + GetDropLift(child, true) + Above[child];

                    Place(child, GetLeft(child), insideY);

                    insideY += Heights[child];
                }
                else
                {
                    y += RowGap + GetDropLift(child, false) + Above[child] + GetBranchGap(upper, GetGroup(Items[child].Box));

                    Place(child, GetLeft(child), y);

                    y += Heights[child];

                    upper = BottomContainers[child];
                }

                var target = Items[child].Box;

                var aboveY = target.Y - (IsEntering(child, isInside) ? PanelPadding + ContainerMargin : EndLead);

                var centre = target.X + target.Width / 2;

                var branch = new CompilationTreeLine(lane, aboveY, centre, aboveY, IsNew(child));

                var drop = new CompilationTreeLine(centre, aboveY, centre, target.Y, IsNew(child));

                Lines.Add(branch);

                Lines.Add(drop);

                AddConnection(box, row, target.Node, stub, new CompilationTreeLine(lane, fromY, lane, aboveY, IsNew(child)), branch, drop);

                bottom = aboveY;
            }

            Lines.Add(new CompilationTreeLine(lane, fromY, lane, bottom, isNew));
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

            AddConnection(box, -1, target.Node, stem, new CompilationTreeLine(trunk, bus, centre, bus, false), drop);

            x += Widths[child] + ColumnGap;
        }

        Lines.Add(stem);

        Lines.Add(new CompilationTreeLine(ends.Min(), bus, ends.Max(), bus, false));
    }

    private void PlaceSide(int item, List<int> side, double column)
    {
        var box = Items[item].Box;

        var tops = GetSideTops(item, side);

        for (var index = 0; index < side.Count; index++)
        {
            Place(side[index], column, box.Y + tops[index]);
        }

        var lanes = 0;

        foreach (var members in GetRowGroups(side))
        {
            var row = Items[members[0]].Row;

            if (IsOutside(members))
            {
                PlaceOutsideLines(box, row, members);

                continue;
            }

            lanes++;

            var lane = column - GetFirstLane(item) - (lanes - 1) * LaneGaps[item];

            var fromY = box.Y + GetRowMiddle(box, row);

            var isNew = members.All(IsNew);

            if (members is [var only] && Math.Abs(Items[only].Box.Y + HeaderHeight / 2 - fromY) <= Tolerance)
            {
                var straight = new CompilationTreeLine(box.X + box.Width, fromY, Items[only].Box.X, fromY, isNew);

                Lines.Add(straight);

                AddConnection(box, row, Items[only].Box.Node, straight);

                continue;
            }

            var stub = new CompilationTreeLine(box.X + box.Width, fromY, lane, fromY, isNew);

            var bottom = members.Max(m => Items[m].Box.Y + HeaderHeight / 2);

            Lines.Add(stub);

            if (bottom - fromY > Tolerance)
            {
                var trunk = new CompilationTreeLine(lane, fromY, lane, bottom, isNew);

                Lines.Add(trunk);

                SideLanes.Add((item, trunk));
            }

            foreach (var member in members)
            {
                var target = Items[member].Box;

                var toY = target.Y + HeaderHeight / 2;

                var branch = new CompilationTreeLine(lane, toY, target.X, toY, IsNew(member));

                Lines.Add(branch);

                AddConnection(box, row, target.Node, stub, new CompilationTreeLine(lane, fromY, lane, toY, isNew), branch);
            }
        }
    }

    private void PlaceOutsideLines(CompilationTreeBox box, int row, List<int> members)
    {
        var fromX = box.X + box.Width / 2;

        var fromY = box.Y + box.Height;

        foreach (var member in members)
        {
            var target = Items[member].Box;

            var toY = target.Y + HeaderHeight / 2;

            var drop = new CompilationTreeLine(fromX, fromY, fromX, toY, IsNew(member));

            var branch = new CompilationTreeLine(fromX, toY, target.X, toY, IsNew(member));

            Lines.Add(drop);

            Lines.Add(branch);

            AddConnection(box, row, target.Node, drop, branch);
        }
    }

    private void AddConnection(CompilationTreeBox source, int row, long target, params CompilationTreeLine[] lines)
        => Connections.Add(new CompilationTreeConnection(source.Node,
                                                         row,
                                                         target,
                                                         lines.Where(l => l.X1 != l.X2 || l.Y1 != l.Y2).ToList(),
                                                         IsOutput(source, row),
                                                         HasArrow: OutsideNodes.Contains(target)));

    private static bool IsOutput(CompilationTreeBox box, int row) => row >= 0 && row < box.Rows.Count && box.Rows[row].IsOutput;

    private void AddLinks(IReadOnlyList<CompilationTreeLink> links)
    {
        var boxes = Items.ToDictionary(i => i.Box.Node, i => i.Box);

        var router = new CompilationTreeRouter(Items.Select(i => i.Box).ToList(), LinkGap, GetGroupAreas(), Flow);

        foreach (var connection in Connections)
        {
            router.Add(connection, false);
        }

        var known = Connections.Select(c => (c.Source, c.Row, c.Target, c.TargetRow)).ToHashSet();

        Router = router;

        Routes.Clear();

        var ordered = links.OrderBy(l => !Flow.IsData(l.Source, l.Target))
                           .ThenBy(l => l.Label is null)
                           .ThenBy(l => GetSpan(boxes, l));

        foreach (var link in ordered)
        {
            if (!boxes.TryGetValue(link.Source, out var source)
                || !boxes.TryGetValue(link.Target, out var target)
                || !known.Add((link.Source, link.Row, link.Target, link.TargetRow)))
            {
                continue;
            }

            var routed = RouteLink(router, link, source, target)!;

            AddRoute(router, routed);

            Routes.Add(routed);
        }
    }

    private LinkRoute? RouteLink(CompilationTreeRouter router,
                                 CompilationTreeLink link,
                                 CompilationTreeBox source,
                                 CompilationTreeBox target,
                                 bool isRerouting = false)
    {
        var route = router.Route(source,
                                 link.Row,
                                 target,
                                 link.IsDotted,
                                 OwnedNodes.Contains(link.Source),
                                 isRerouting,
                                 link.TargetRow,
                                 link.From,
                                 link.To);

        if (route is null && isRerouting)
        {
            return null;
        }

        var lines = GetStyled(route?.Lines ?? GetFallbackRoute(source, link.Row, target, link.TargetRow), link.IsDotted);

        var label = link.Label is { } text ? PlaceLabel(text, lines) : null;

        var connection = new CompilationTreeConnection(link.Source,
                                                       link.Row,
                                                       link.Target,
                                                       route is null ? lines : GetStyled(route.Path, link.IsDotted),
                                                       IsOutput(source, link.Row),
                                                       link.IsDotted,
                                                       OutsideNodes.Contains(link.Target),
                                                       link.TargetRow,
                                                       link.From,
                                                       link.To);

        return new LinkRoute(link, lines, connection, label);
    }

    private void AddRoute(CompilationTreeRouter router, LinkRoute route)
    {
        if (route.Label is { } label)
        {
            Labels.Add(label);

            router.AddLabel(label);
        }

        Lines.AddRange(route.Lines);

        LinkLines.AddRange(route.Lines);

        Connections.Add(route.Connection);

        LinkConnections.Add(route.Connection);

        router.Add(route.Connection, true);
    }

    private void RemoveRoute(CompilationTreeRouter router, LinkRoute route)
    {
        if (route.Label is { } label)
        {
            Labels.Remove(label);

            router.RemoveLabel(label);
        }

        foreach (var line in route.Lines)
        {
            Lines.Remove(line);

            LinkLines.Remove(line);
        }

        Connections.Remove(route.Connection);

        LinkConnections.Remove(route.Connection);

        router.Remove(route.Connection);
    }

    private void Reroute()
    {
        if (Router is not { } router || Routes.Count == 0)
        {
            return;
        }

        var boxes = Items.ToDictionary(i => i.Box.Node, i => i.Box);

        var limit = router.Expansions * (1 + RerouteWorkShare);

        var groups = Routes.GroupBy(r => r.Link.Target)
                           .Select(g => (Routes: g.ToList(), Cost: GetCost(router, g)))
                           .Where(g => g.Cost.Crossings > 0)
                           .OrderByDescending(g => g.Cost.Crossings)
                           .ThenByDescending(g => g.Cost.Total)
                           .Select(g => g.Routes)
                           .ToList();

        foreach (var group in groups.TakeWhile(_ => router.Expansions <= limit))
        {
            Reroute(router, group, boxes);
        }
    }

    private void Reroute(CompilationTreeRouter router, List<LinkRoute> group, Dictionary<long, CompilationTreeBox> boxes)
    {
        var before = GetCost(router, group);

        foreach (var route in group)
        {
            RemoveRoute(router, route);
        }

        var rerouted = new List<LinkRoute>();

        foreach (var route in group)
        {
            if (RouteLink(router, route.Link, boxes[route.Link.Source], boxes[route.Link.Target], true) is not { } next)
            {
                break;
            }

            AddRoute(router, next);

            rerouted.Add(next);
        }

        var after = GetCost(router, rerouted);

        var isBetter = after.Crossings < before.Crossings
                       || (after.Crossings == before.Crossings && after.Total < before.Total - Tolerance);

        var isClear = rerouted.TrueForAll(r => !router.IsNearJunction(r.Connection, r.Lines));

        if (rerouted.Count == group.Count && isBetter && isClear)
        {
            foreach (var (route, next) in group.Zip(rerouted))
            {
                Routes[Routes.IndexOf(route)] = next;
            }

            return;
        }

        foreach (var next in rerouted)
        {
            RemoveRoute(router, next);
        }

        foreach (var route in group)
        {
            AddRoute(router, route);
        }
    }

    private void Shift()
    {
        if (Router is not { } router)
        {
            return;
        }

        for (var pass = 0; pass < MaximumShiftPasses; pass++)
        {
            var isImproved = false;

            for (var index = 0; index < Routes.Count; index++)
            {
                var route = Routes[index];

                if (route.Label is not null)
                {
                    continue;
                }

                for (var segment = 1; segment + 1 < route.Lines.Count; segment++)
                {
                    if (IsJoined(route, segment))
                    {
                        continue;
                    }

                    router.Remove(route.Connection);

                    var shifted = GetShifted(router, route, segment);

                    router.Add(route.Connection, true);

                    if (shifted is null || IsJoined(shifted, segment))
                    {
                        continue;
                    }

                    RemoveRoute(router, route);

                    AddRoute(router, shifted);

                    Routes[index] = shifted;

                    route = shifted;

                    isImproved = true;
                }
            }

            if (!isImproved)
            {
                break;
            }
        }
    }

    private void ExtendLeads()
    {
        if (Router is not { } router || !Flow.HasData)
        {
            return;
        }

        for (var index = 0; index < Routes.Count; index++)
        {
            var route = Routes[index];

            if (GetExtended(router, route) is not { } extended)
            {
                continue;
            }

            RemoveRoute(router, route);

            AddRoute(router, extended);

            Routes[index] = extended;
        }
    }

    private LinkRoute? GetExtended(CompilationTreeRouter router, LinkRoute route)
    {
        var (link, lines) = (route.Link, route.Lines);

        var isSource = Flow.GetArrow(link.Source, link.Target, link.From, link.To, true) == CompilationTreeArrow.Source;

        if (route.Label is not null || lines.Count < 3 || (!isSource && route.Connection.Lines.Count != lines.Count))
        {
            return null;
        }

        var (lead, segment) = isSource ? (lines[0], 1) : (lines[^1], lines.Count - 2);

        if (Math.Abs(lead.X2 - lead.X1) + Math.Abs(lead.Y2 - lead.Y1) >= EndLead - Tolerance || IsJoined(route, segment))
        {
            return null;
        }

        var (before, line, after) = (lines[segment - 1], lines[segment], lines[segment + 1]);

        var isVertical = !IsHorizontal(line);

        var at = isVertical ? line.X1 : line.Y1;

        var (first, last) = (isVertical ? before.X1 : before.Y1, isVertical ? after.X2 : after.Y2);

        var (edge, end) = isSource ? (first, last) : (last, first);

        if (IsHorizontal(before) != isVertical || IsHorizontal(after) != isVertical)
        {
            return null;
        }

        router.Remove(route.Connection);

        var crossings = router.GetCost(route.Connection, lines).Crossings;

        LinkRoute? extended = null;

        for (var step = 0; step < MaximumLeadSteps && extended is null; step++)
        {
            var position = edge + Math.Sign(at - edge) * (EndLead + step * ShiftStep);

            if (!IsArm(end, at, position))
            {
                break;
            }

            var moved = GetMoved(lines, segment, isVertical, position);

            var isClear = router.IsClear(route.Connection, GetChanged(before, after, moved[segment], isVertical, at, position))
                          && router.GetCost(route.Connection, moved).Crossings <= crossings
                          && !router.IsNearJunction(route.Connection, moved.GetRange(segment - 1, 3));

            var path = moved.Concat(route.Connection.Lines.Skip(lines.Count)).ToList();

            var candidate = route with { Lines = moved, Connection = route.Connection with { Lines = path } };

            extended = isClear && !IsJoined(candidate, segment) ? candidate : null;
        }

        router.Add(route.Connection, true);

        return extended;
    }

    private static LinkRoute? GetShifted(CompilationTreeRouter router, LinkRoute route, int segment)
    {
        var lines = route.Lines;

        var (before, line, after) = (lines[segment - 1], lines[segment], lines[segment + 1]);

        var isVertical = !IsHorizontal(line);

        if (IsHorizontal(before) != isVertical || IsHorizontal(after) != isVertical)
        {
            return null;
        }

        var at = isVertical ? line.X1 : line.Y1;

        var from = isVertical ? before.X1 : before.Y1;

        var to = isVertical ? after.X2 : after.Y2;

        var best = router.GetCost(route.Connection, lines);

        LinkRoute? shifted = null;

        for (var step = -MaximumShiftSteps; step <= MaximumShiftSteps; step++)
        {
            var position = at + step * ShiftStep;

            if (step == 0 || !IsArm(from, at, position) || !IsArm(to, at, position))
            {
                continue;
            }

            var moved = GetMoved(lines, segment, isVertical, position);

            if (!router.IsClear(route.Connection, GetChanged(before, after, moved[segment], isVertical, at, position)))
            {
                continue;
            }

            var cost = router.GetCost(route.Connection, moved);

            var isBetter = cost.Crossings < best.Crossings || (cost.Crossings == best.Crossings && cost.Cost < best.Cost - Tolerance);

            if (isBetter && !router.IsNearJunction(route.Connection, moved.GetRange(segment - 1, 3)))
            {
                best = cost;

                var path = moved.Concat(route.Connection.Lines.Skip(lines.Count)).ToList();

                shifted = route with { Lines = moved, Connection = route.Connection with { Lines = path } };
            }
        }

        return shifted;
    }

    private bool IsJoined(LinkRoute route, int segment)
    {
        var lines = route.Lines.Skip(segment - 1).Take(3).ToList();

        return Routes.Exists(r => r.Link.Target == route.Link.Target
                                  && r.Link != route.Link
                                  && r.Connection.Lines.Any(l => lines.Exists(m => IsTouching(l, m))));
    }

    private static bool IsTouching(CompilationTreeLine first, CompilationTreeLine second)
    {
        var (firstLeft, firstRight) = (Math.Min(first.X1, first.X2), Math.Max(first.X1, first.X2));

        var (firstTop, firstBottom) = (Math.Min(first.Y1, first.Y2), Math.Max(first.Y1, first.Y2));

        var (secondLeft, secondRight) = (Math.Min(second.X1, second.X2), Math.Max(second.X1, second.X2));

        var (secondTop, secondBottom) = (Math.Min(second.Y1, second.Y2), Math.Max(second.Y1, second.Y2));

        return firstLeft <= secondRight + Tolerance
               && secondLeft <= firstRight + Tolerance
               && firstTop <= secondBottom + Tolerance
               && secondTop <= firstBottom + Tolerance;
    }

    private static bool IsArm(double end, double at, double position)
        => Math.Sign(position - end) == Math.Sign(at - end) && Math.Abs(position - end) >= MinimumArm;

    private static List<CompilationTreeLine> GetMoved(IReadOnlyList<CompilationTreeLine> lines,
                                                      int segment,
                                                      bool isVertical,
                                                      double position)
    {
        var moved = lines.ToList();

        moved[segment - 1] = isVertical ? moved[segment - 1] with { X2 = position } : moved[segment - 1] with { Y2 = position };

        moved[segment] = isVertical
            ? moved[segment] with { X1 = position, X2 = position }
            : moved[segment] with { Y1 = position, Y2 = position };

        moved[segment + 1] = isVertical ? moved[segment + 1] with { X1 = position } : moved[segment + 1] with { Y1 = position };

        return moved;
    }

    private static IEnumerable<CompilationTreeLine> GetChanged(CompilationTreeLine before,
                                                               CompilationTreeLine after,
                                                               CompilationTreeLine line,
                                                               bool isVertical,
                                                               double at,
                                                               double position)
    {
        yield return line;

        foreach (var (arm, end) in new[] { (before, isVertical ? before.X1 : before.Y1), (after, isVertical ? after.X2 : after.Y2) })
        {
            if (Math.Abs(position - end) <= Math.Abs(at - end))
            {
                continue;
            }

            var across = isVertical ? arm.Y1 : arm.X1;

            yield return isVertical
                ? new CompilationTreeLine(at, across, position, across, false)
                : new CompilationTreeLine(across, at, across, position, false);
        }
    }

    private static (int Crossings, double Total) GetCost(CompilationTreeRouter router, IEnumerable<LinkRoute> routes)
    {
        var (crossings, total) = (0, 0d);

        foreach (var route in routes)
        {
            var cost = router.GetCost(route.Connection, route.Lines);

            crossings += cost.Crossings;

            total += cost.Cost;
        }

        return (crossings, total);
    }

    private CompilationTreeLabel? PlaceLabel(string text, IReadOnlyList<CompilationTreeLine> route)
    {
        var (width, height) = (text.Length * LabelCharacterWidth + 2 * LabelPadding, LabelHeight);

        CompilationTreeLabel? first = null;

        foreach (var line in route.OrderByDescending(l => Math.Abs(l.X2 - l.X1) + Math.Abs(l.Y2 - l.Y1)))
        {
            foreach (var (x, y, align) in GetLabelSpots(line, width, height))
            {
                var label = new CompilationTreeLabel(x, y, width, height, text, align);

                first ??= label;

                if (IsFree(label, route))
                {
                    return label;
                }
            }
        }

        return first;
    }

    private static IEnumerable<(double X, double Y, CompilationTreeLabelAlign Align)> GetLabelSpots(CompilationTreeLine line,
                                                                                                  double width,
                                                                                                  double height)
    {
        var (middleX, middleY) = ((line.X1 + line.X2) / 2, (line.Y1 + line.Y2) / 2);

        if (IsHorizontal(line) && Math.Abs(line.X2 - line.X1) >= width + 2 * LabelGap)
        {
            yield return (middleX - width / 2, line.Y1 - LabelOffset - height, CompilationTreeLabelAlign.Centre);

            yield return (middleX - width / 2, line.Y1 + LabelOffset, CompilationTreeLabelAlign.Centre);
        }
        else if (!IsHorizontal(line) && Math.Abs(line.Y2 - line.Y1) >= height + 2 * LabelGap)
        {
            yield return (line.X1 + LabelOffset, middleY - height / 2, CompilationTreeLabelAlign.Left);

            yield return (line.X1 - LabelOffset - width, middleY - height / 2, CompilationTreeLabelAlign.Right);
        }
    }

    private bool IsFree(CompilationTreeLabel label, IReadOnlyList<CompilationTreeLine> route)
    {
        var (left, top) = (label.X - LabelGap, label.Y - LabelGap);

        var (right, bottom) = (label.X + label.Width + LabelGap, label.Y + label.Height + LabelGap);

        bool IsOverlapping(double x, double y, double width, double height)
            => x < right && x + width > left && y < bottom && y + height > top;

        bool IsCrossing(CompilationTreeLine line)
            => IsOverlapping(Math.Min(line.X1, line.X2),
                             Math.Min(line.Y1, line.Y2),
                             Math.Abs(line.X2 - line.X1),
                             Math.Abs(line.Y2 - line.Y1));

        return !Items.Any(i => IsOverlapping(i.Box.X, i.Box.Y, i.Box.Width, i.Box.Height))
               && !Containers.Values.Any(c => IsOverlapping(c.X, c.Y, c.Width, c.Height))
               && !Labels.Any(l => IsOverlapping(l.X, l.Y, l.Width, l.Height))
               && !Lines.Except(route).Any(IsCrossing);
    }

    private static IReadOnlyList<CompilationTreeLine> GetStyled(IReadOnlyList<CompilationTreeLine> lines, bool isDotted)
        => isDotted ? [.. lines.Select(l => l with { IsDotted = true })] : lines;

    private double GetSpan(Dictionary<long, CompilationTreeBox> boxes, CompilationTreeLink link)
    {
        if (!boxes.TryGetValue(link.Source, out var source) || !boxes.TryGetValue(link.Target, out var target))
        {
            return 0;
        }

        return IsLeftRight ? Math.Abs(source.Y - target.Y) : Math.Abs(source.X + source.Width / 2 - target.X - target.Width / 2);
    }

    private CompilationTreeHop[] GetHops()
    {
        var horizontal = new List<(CompilationTreeLine Line, CompilationTreeConnection Connection)>();

        var vertical = new List<(CompilationTreeLine Line, CompilationTreeConnection Connection)>();

        foreach (var connection in Connections)
        {
            foreach (var line in connection.Lines)
            {
                if (IsHorizontal(line))
                {
                    horizontal.Add((line, connection));
                }
                else
                {
                    vertical.Add((line, connection));
                }
            }
        }

        var junctions = Connections.SelectMany(c => c.Lines)
                                   .SelectMany(l => new[] { GetPoint(l.X1, l.Y1), GetPoint(l.X2, l.Y2) })
                                   .ToHashSet();

        var crossings = new HashSet<(double X, double Y)>();

        foreach (var (line, connection) in horizontal)
        {
            var (left, right) = (Math.Min(line.X1, line.X2), Math.Max(line.X1, line.X2));

            foreach (var (across, other) in vertical)
            {
                var (top, bottom) = (Math.Min(across.Y1, across.Y2), Math.Max(across.Y1, across.Y2));

                var isCrossing = across.X1 > left + CompilationTreeHop.Radius
                                 && across.X1 < right - CompilationTreeHop.Radius
                                 && line.Y1 > top + Tolerance
                                 && line.Y1 < bottom - Tolerance;

                if (isCrossing && !IsShared(connection, other) && !junctions.Contains(GetPoint(across.X1, line.Y1)))
                {
                    crossings.Add((across.X1, line.Y1));
                }
            }
        }

        return [.. crossings.OrderBy(c => c.Y)
                            .ThenBy(c => c.X)
                            .Select(c => new CompilationTreeHop(c.X - CompilationTreeHop.Radius, c.X + CompilationTreeHop.Radius, c.Y))];
    }

    private static (long X, long Y) GetPoint(double x, double y) => ((long)Math.Round(x * 2), (long)Math.Round(y * 2));

    private bool IsShared(CompilationTreeConnection first, CompilationTreeConnection second)
        => first.Target == second.Target
           || (first.Source == second.Source
               && first.Row == second.Row
               && !LinkConnections.Contains(first)
               && !LinkConnections.Contains(second));

    private List<CompilationTreeLine> GetFallbackRoute(CompilationTreeBox source, int row, CompilationTreeBox target, int targetRow)
    {
        var middle = source.Y + GetRowMiddle(source, row);

        var targetMiddle = target.Y + GetRowMiddle(target, targetRow);

        var isRight = target.X >= source.X + source.Width;

        var isLeft = !isRight && target.X + target.Width <= source.X;

        var fromX = isLeft ? source.X : source.X + source.Width;

        var toX = isRight ? target.X : target.X + target.Width;

        var step = isRight ? -LaneGap : LaneGap;

        var baseLane = isRight ? target.X - LaneGap : isLeft ? toX + LaneGap : Math.Max(fromX, toX) + LaneGap;

        for (var attempt = 0; attempt < MaximumRouteTries; attempt++)
        {
            var fromY = middle + GetPort(attempt / 6);

            var toY = targetMiddle + GetPort(attempt % 3 + 1);

            var lane = baseLane + step * (attempt % 6);

            var route = GetRoute(fromX, fromY, lane, toX, toY, false);

            if (route.All(r => !Overlaps(r)))
            {
                return route;
            }
        }

        return GetRoute(fromX, middle, baseLane, toX, targetMiddle, false);
    }

    private static double GetPort(int index) => index == 0 ? 0 : (index % 2 == 1 ? -1 : 1) * ((index + 1) / 2) * PortGap;

    private bool Overlaps(CompilationTreeLine line) => Lines.Any(l => IsCollinear(l, line));

    private static bool IsCollinear(CompilationTreeLine first, CompilationTreeLine second)
        => IsHorizontal(first) == IsHorizontal(second)
           && (IsHorizontal(first)
                   ? Math.Abs(first.Y1 - second.Y1) < 1 && Shares(first.X1, first.X2, second.X1, second.X2)
                   : Math.Abs(first.X1 - second.X1) < 1 && Shares(first.Y1, first.Y2, second.Y1, second.Y2));

    private static bool IsHorizontal(CompilationTreeLine line) => Math.Abs(line.Y1 - line.Y2) < Tolerance;

    private static bool IsCrossing(CompilationTreeLine line, CompilationTreeLine lane)
        => IsHorizontal(line)
           && lane.X1 > Math.Min(line.X1, line.X2) + Tolerance
           && lane.X1 < Math.Max(line.X1, line.X2) - Tolerance
           && line.Y1 > Math.Min(lane.Y1, lane.Y2) + Tolerance
           && line.Y1 < Math.Max(lane.Y1, lane.Y2) - Tolerance;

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

    private bool AlignColumns()
    {
        if (!IsLeftRight)
        {
            return false;
        }

        var aligned = new HashSet<int>();

        for (var index = 0; index < Items.Count; index++)
        {
            if (Items[index].Box.Align is not null)
            {
                AddSubtree(index, aligned);
            }
        }

        var right = Enumerable.Range(0, Items.Count)
                              .Where(i => !aligned.Contains(i))
                              .Select(i => Items[i].Box.X + Items[i].Box.Width)
                              .DefaultIfEmpty(0)
                              .Max();

        foreach (var column in Items.Where(i => i.Box.Align is not null).GroupBy(i => i.Box.Align!))
        {
            AlignLefts[column.Key] = Math.Max(column.Max(i => i.Box.X), right + ColumnGap);
        }

        return Items.Any(i => i.Box.Align is { } name && i.Box.X < AlignLefts[name] - Tolerance);
    }

    private void SetRightPlaced(IReadOnlyList<CompilationTreeLink> links)
    {
        if (!IsLeftRight)
        {
            return;
        }

        var indexOfNode = new Dictionary<long, int>();

        for (var index = 0; index < Items.Count; index++)
        {
            indexOfNode[Items[index].Box.Node] = index;
        }

        for (var item = 0; item < Items.Count; item++)
        {
            if (GetHat(item) is not null || GetBelow(item) is not { Count: > 0 } below)
            {
                continue;
            }

            var side = new HashSet<int>();

            GetSide(item).ForEach(c => AddSubtree(c, side));

            var lastSideRow = GetSide(item).Select(c => Items[c].Row).DefaultIfEmpty(-1).Max();

            foreach (var group in GetOwnedGroups(item, below).Where(g => IsRight(g)
                                                                         && Items[g[0]].Row > lastSideRow
                                                                         && g.TrueForAll(c => Children[c].Count == 0)))
            {
                var area = new HashSet<int>();

                group.ForEach(c => AddSubtree(c, area));

                var isRightBound = links.Any(l => indexOfNode.TryGetValue(l.Source, out var source)
                                                  && area.Contains(source)
                                                  && indexOfNode.TryGetValue(l.Target, out var target)
                                                  && side.Contains(target));

                if (isRightBound)
                {
                    RightPlaced.UnionWith(group);
                }
            }
        }
    }

    private bool OrderOwnedGroups(IReadOnlyList<CompilationTreeLink> links)
    {
        if (!IsLeftRight)
        {
            return false;
        }

        var indexOfNode = new Dictionary<long, int>();

        for (var index = 0; index < Items.Count; index++)
        {
            indexOfNode[Items[index].Box.Node] = index;
        }

        var isChanged = false;

        for (var item = 0; item < Items.Count; item++)
        {
            if (GetHat(item) is not null || GetBelow(item) is not { Count: > 0 } below)
            {
                continue;
            }

            var groups = GetOwnedGroups(item, below);

            if (groups.Count < 2)
            {
                continue;
            }

            var areas = groups.Select(g =>
            {
                var area = new HashSet<int>();

                g.ForEach(c => AddSubtree(c, area));

                return area;
            }).ToList();

            var tops = areas.Select(a => GetLinkTop(links, indexOfNode, a, item)).ToList();

            var order = groups.Count <= MaximumOrderedGroups
                ? GetCheapestOrder(item, groups, tops)
                : [.. Enumerable.Range(0, groups.Count).OrderBy(g => tops[g] is null).ThenBy(g => tops[g] ?? 0)];

            if (order.SequenceEqual(Enumerable.Range(0, groups.Count)))
            {
                continue;
            }

            OwnedOrders[item] = [.. order.Select(g => Items[groups[g][0]].Row)];

            isChanged = true;
        }

        return isChanged;
    }

    private List<int> GetCheapestOrder(int item, List<List<int>> groups, List<double?> tops)
    {
        List<int> best = [.. Enumerable.Range(0, groups.Count)];

        var lowest = GetOrderCost(item, groups, tops, best);

        foreach (var order in GetPermutations(groups.Count))
        {
            if (!IsInsideFirst(item, groups, order))
            {
                continue;
            }

            var cost = GetOrderCost(item, groups, tops, order);

            if (cost < lowest - Tolerance)
            {
                (best, lowest) = ([.. order], cost);
            }
        }

        return best;
    }

    private double GetOrderCost(int item, List<List<int>> groups, List<double?> tops, IReadOnlyList<int> order)
    {
        var cost = 0d;

        var y = Items[item].Box.Y + Items[item].Box.Height;

        for (var upper = 0; upper < order.Count; upper++)
        {
            var (above, aboveRow) = (groups[order[upper]], Items[groups[order[upper]][0]].Row);

            var top = y + RowGap + GetDropLift(above[0], false) + Above[above[0]];

            cost += tops[order[upper]] is { } target ? Math.Abs(top - target) : 0;

            y += above.Sum(c => RowGap + GetDropLift(c, false) + Above[c] + Heights[c]);

            for (var lower = upper + 1; lower < order.Count; lower++)
            {
                var below = groups[order[lower]];

                if (IsRight(above) == IsRight(below) && aboveRow < Items[below[0]].Row)
                {
                    cost += TreeCrossingWeight;
                }

                if (tops[order[upper]] is not { } upperTop)
                {
                    continue;
                }

                cost += IsRight(below) ? LaneCrossingWeight : 0;

                cost += tops[order[lower]] is { } lowerTop && upperTop > lowerTop ? LinkCrossingWeight : 0;
            }
        }

        return cost;
    }

    private bool IsInsideFirst(int item, List<List<int>> groups, IReadOnlyList<int> order)
        => order.Select(g => IsInside(item, groups[g])).SkipWhile(i => i).All(i => !i);

    private static IEnumerable<int[]> GetPermutations(int count)
    {
        var order = Enumerable.Range(0, count).ToArray();

        var states = new int[count];

        yield return [.. order];

        for (var index = 1; index < count;)
        {
            if (states[index] < index)
            {
                var other = index % 2 == 0 ? 0 : states[index];

                (order[other], order[index]) = (order[index], order[other]);

                yield return [.. order];

                states[index]++;

                index = 1;
            }
            else
            {
                states[index] = 0;

                index++;
            }
        }
    }

    private double? GetLinkTop(IReadOnlyList<CompilationTreeLink> links,
                               Dictionary<long, int> indexOfNode,
                               HashSet<int> area,
                               int owner)
    {
        double? top = null;

        foreach (var link in links)
        {
            if (indexOfNode.TryGetValue(link.Source, out var source)
                && area.Contains(source)
                && indexOfNode.TryGetValue(link.Target, out var target)
                && target != owner
                && !area.Contains(target))
            {
                top = Math.Min(top ?? double.MaxValue, Items[target].Box.Y);
            }
        }

        return top;
    }

    private void AddSubtree(int item, HashSet<int> subtree)
    {
        if (subtree.Add(item))
        {
            foreach (var child in Children[item])
            {
                AddSubtree(child, subtree);
            }
        }
    }

    private void SetContainers()
    {
        Containers.Clear();

        Panels.Clear();

        foreach (var group in Items.Select(i => i.Box).Where(b => b.Container is not null).GroupBy(b => b.Container!.Value))
        {
            var (left, top, right, bottom) = GetBounds([.. group]);

            var header = group.FirstOrDefault(b => b.Operator is not null);

            var root = group.FirstOrDefault(b => b.Node == group.Key);

            Containers[group.Key] = new CompilationTreeContainer(left,
                                                                 top,
                                                                 right - left,
                                                                 bottom - top,
                                                                 header?.Operator,
                                                                 header?.OperatorIcon,
                                                                 root?.ExpandAll,
                                                                 root?.CollapseAll,
                                                                 root?.ToggleContainer,
                                                                 root?.IsContainerCollapsed == true);
        }

        foreach (var group in Items.Select(i => i.Box).Where(b => b.Panel is not null).GroupBy(b => b.Panel!.Value))
        {
            var (left, top, right, bottom) = GetBounds([.. group]);

            Panels[group.Key] = new CompilationTreePanel(left, top, right - left, bottom - top);
        }
    }

    private (double Left, double Top, double Right, double Bottom) GetBounds(List<CompilationTreeBox> group)
    {
        var nodes = group.Select(b => b.Node).ToHashSet();

        var lines = Connections.Where(c => nodes.Contains(c.Source) && nodes.Contains(c.Target)).SelectMany(c => c.Lines).ToList();

        var xs = group.SelectMany(b => new[] { b.X, b.X + b.Width }).Concat(lines.SelectMany(l => new[] { l.X1, l.X2 })).ToList();

        var ys = group.SelectMany(b => new[] { b.Y, b.Y + b.Height }).Concat(lines.SelectMany(l => new[] { l.Y1, l.Y2 })).ToList();

        return (xs.Min() - PanelPadding, ys.Min() - PanelPadding, xs.Max() + PanelPadding, ys.Max() + PanelPadding);
    }

    private Dictionary<long, CompilationTreePanel> GetGroupAreas()
        => Containers.Select(c => (c.Key, Area: new CompilationTreePanel(c.Value.X, c.Value.Y, c.Value.Width, c.Value.Height)))
                     .Concat(Panels.Select(p => (p.Key, Area: p.Value)))
                     .DistinctBy(g => g.Key)
                     .ToDictionary(g => g.Key, g => g.Area);

    private static Dictionary<long, long> FindOutputs(IReadOnlyList<CompilationTreeLayoutItem> items,
                                                     IReadOnlyList<CompilationTreeLink> links)
    {
        var boxes = items.DistinctBy(i => i.Box.Node).ToDictionary(i => i.Box.Node, i => i.Box);

        var parents = items.DistinctBy(i => i.Box.Node).ToDictionary(i => i.Box.Node, i => i.Parent);

        var parentNodes = items.Select(i => i.Parent).ToHashSet();

        bool IsUnder(long node, long ancestor)
        {
            for (var depth = 0; depth < items.Count && parents.TryGetValue(node, out var parent); depth++)
            {
                if (parent == ancestor)
                {
                    return true;
                }

                node = parent;
            }

            return false;
        }

        var outputs = new Dictionary<long, long>();

        foreach (var item in items.Where(i => i is { IsOwned: true, IsRight: true, Row: >= 0 } && !parentNodes.Contains(i.Box.Node)))
        {
            var containers = links.Where(l => l.Source == item.Box.Node && boxes.ContainsKey(l.Target))
                                  .Select(l => boxes[l.Target].Container)
                                  .Distinct()
                                  .ToList();

            if (containers is [{ } container]
                && container != item.Box.Container
                && boxes.ContainsKey(container)
                && IsUnder(container, item.Parent))
            {
                outputs[item.Box.Node] = container;
            }
        }

        return outputs;
    }

    private static void MatchHatWidths(IReadOnlyList<CompilationTreeLayoutItem> items)
    {
        var boxes = items.ToDictionary(i => i.Box.Node, i => i.Box);

        foreach (var item in items.Where(i => i.IsWrapped))
        {
            if (boxes.TryGetValue(item.Parent, out var wrapper))
            {
                var width = Math.Max(wrapper.Width, item.Box.Width);

                wrapper.Width = width;

                item.Box.Width = width;
            }
        }
    }

    private static void SetVertical(CompilationTreeBox box)
    {
        for (var index = 0; index < box.Rows.Count; index++)
        {
            var row = box.Rows[index];

            var span = 1;

            while (index + span < box.Rows.Count && box.Rows[index + span].Depth > row.Depth)
            {
                span++;
            }

            row.IsVertical = row.Headings.Count > 0
                             && span > 1
                             && row.Name.Length * RowNameCharacterWidth <= span * CompilationTreeBox.RowHeight;
        }
    }

    private static double GetHeight(CompilationTreeBox box)
        => box is { IsContainerCollapsed: true, Operator: not null }
            ? CompilationTreeBox.OperatorHeight
            : box.Rows.Count > 0
            ? box.RowsTop + box.Rows.Count * CompilationTreeBox.RowHeight
            : box.Operator is not null
                ? CompilationTreeBox.OperatorHeight + HeaderHeight
                : box.IsStage || box.Detail.Length > 0
                    ? BoxHeight
                    : HeaderHeight;

    private static double GetWidth(CompilationTreeBox box)
    {
        var title = box.Name.Length * NameCharacterWidth
                    + box.Badges.Sum(b => b.Name.Length * BadgeCharacterWidth + BadgeSpace)
                    + TextPadding * 2;

        if (box.Operator is { } name)
        {
            title = Math.Max(title,
                             CompilationTreeBox.IconSize + CompilationTreeBox.IconGap + name.Length * NameCharacterWidth + TextPadding * 2);
        }

        if (box.IsOutside)
        {
            return Math.Min(title, MaximumBoxWidth);
        }

        if (box.Rows.Count == 0)
        {
            return Math.Clamp(title, BoxWidth, MaximumBoxWidth);
        }

        var depths = box.Rows.Max(r => r.Depth) + 1;

        var names = new double[depths];

        var indexes = new double[depths];

        var tables = new bool[depths];

        var hasDetail = Enumerable.Repeat(true, depths).ToArray();

        for (var index = 0; index < box.Rows.Count; index++)
        {
            var row = box.Rows[index];

            if (!row.IsNameOnly)
            {
                names[row.Depth] = Math.Max(names[row.Depth],
                                            row.IsVertical ? CompilationTreeBox.VerticalNameWidth : row.Name.Length * RowNameCharacterWidth);
            }

            if (row.Index.Length > 0)
            {
                indexes[row.Depth] = Math.Max(indexes[row.Depth], row.Index.Length * RowValueCharacterWidth + RowColumnGap);
            }

            if (row.Label.Length > 0 && row.Depth > 0)
            {
                var lines = CompilationTreeRowLabel.Wrap(row.Label, CompilationTreeRowLabel.GetSpan(box.Rows, index), l => l.Length);

                names[row.Depth - 1] = Math.Max(names[row.Depth - 1],
                                                lines.Max(l => l.Length) * RowNameCharacterWidth
                                                + (row.ToggleList is null ? 0 : CompilationTreeBox.ChevronSpace));
            }

            if (row.Headings.Count > 0 && row.Depth + 1 < depths)
            {
                names[row.Depth + 1] = Math.Max(names[row.Depth + 1], row.Headings[0].Length * RowNameCharacterWidth);

                tables[row.Depth + 1] = true;

                hasDetail[row.Depth + 1] &= row.HasTableDetail;
            }
        }

        double GetStart(int depth) => Enumerable.Range(0, depth + 1).Sum(d => indexes[d] + names[d] + RowColumnGap);

        double GetEnd(CompilationTreeRow row)
            => row.IsNameOnly
                ? GetStart(row.Depth) - names[row.Depth] - RowColumnGap + row.Name.Length * RowNameCharacterWidth
                : GetStart(row.Depth) + (row.IsData ? CompilationTreeBox.DataValueWidth : hasDetail[row.Depth] ? RowValueWidth : 0);

        double GetHeadingEnd(CompilationTreeRow row)
            => row.Headings.Count > 1 && row.Depth + 1 < depths
                ? GetStart(row.Depth + 1) + row.Headings[1].Length * RowNameCharacterWidth
                : 0;

        var cells = GetCellWidths(box).Sum();

        var widest = box.Rows.Max(r => Math.Max(GetEnd(r), GetHeadingEnd(r))
                                       + (r.IsLinked ? CompilationTreeBox.ChevronSpace : 0))
                     + cells;

        var maximum = (tables.Contains(true) || box.Rows.Any(r => r.IsData) ? MaximumTableWidth : MaximumBoxWidth) + cells;

        return Math.Clamp(Math.Max(widest + TextPadding, title), BoxWidth, maximum);
    }

    private static IEnumerable<double> GetCellWidths(CompilationTreeBox box)
        => Enumerable.Range(0, box.Rows.Max(r => r.TableCellCount))
                     .Select(c => Math.Max(CompilationTreeBox.CellWidth,
                                           box.Rows.Max(r => Math.Max(c < r.Cells.Count ? r.Cells[c].Text.Length : 0,
                                                                      c < r.TableCellCount
                                                                          ? r.Headings[CompilationTreeRow.FirstCellHeading + c].Length
                                                                          : 0))
                                           * RowValueCharacterWidth
                                           + RowColumnGap));

    private bool IsNew(int item) => Items[item].IsNewLink || Items[item].Box.IsNew;

    private sealed record LinkRoute(CompilationTreeLink Link,
                                    IReadOnlyList<CompilationTreeLine> Lines,
                                    CompilationTreeConnection Connection,
                                    CompilationTreeLabel? Label);
}
