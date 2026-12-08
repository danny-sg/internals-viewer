using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeRouter(IReadOnlyList<QueryTreeNode> nodes,
                                      IReadOnlyDictionary<long, QueryTreeContainer> containers,
                                      QueryTreeFlow? flow = null,
                                      bool isSpacingEnforced = true)
{
    public const double Clearance = 6;

    private const int LaneCount = 6;

    private const double LaneGap = QueryTreeLayout.LinkGap;

    private const double RegionMargin = 120;

    private const int MaximumRegionTries = 2;

    private const double BendCost = 90;

    private const double OverlapCost = 100;

    private const double AvoidingCrossingCost = 400;

    private const double CrossingCost = 16;

    public const double PortGap = 5;

    private const double KeepOut = 2 * Clearance;

    private const double ContainerClearance = 8;

    private const double ContainedClearance = 8;

    private const double InnerMargin = 2;

    private const double JogLimit = 24;

    private const int SimpleLineCount = 3;

    private const double LeavingCost = 2 * BendCost;

    private const double JunctionGap = 2;

    private const double Lead = QueryTreeHop.Lead;

    private const double NearCrossingCost = 400;

    private const double NearbyCost = 30;

    private const double MixedNearbyCost = 20;

    private const double CollinearGap = 12;

    private const double CollinearCost = 400;

    private const double ArrowMargin = 5;

    private const double ArrowAreaDepth = QueryTreeConnection.ArrowLength + ArrowMargin;

    private const double ArrowAreaHalfWidth = PortGap + 1;

    private const double VerticalPortCost = BendCost;

    private const int MaximumExpansions = 30_000;

    private const int AvoidingExpansions = 60_000;

    private const int RerouteExpansions = 100_000;

    private const double RerouteMargin = 240;

    private const int SceneExpansions = 1_000_000;

    private const double EstimateWeight = 2;

    private const double AvoidingEstimateWeight = 1;

    private const int Horizontal = 0;

    private const int Vertical = 1;

    private const int DirectionCount = 2;

    private const int MoveCount = 4;

    public long Expansions { get; private set; }

    private IReadOnlyList<QueryTreeNode> Nodes { get; } = nodes;

    private Dictionary<long, QueryTreeNode> NodesById { get; } = nodes.ToDictionary(n => n.Id);

    private QueryTreeFlow Flow { get; } = flow ?? QueryTreeFlow.Empty;

    private Dictionary<long, Area> ContainerAreas { get; } =
        containers.ToDictionary(g => g.Key,
                                g => new Area(RoundDown(g.Value.X - ContainerClearance),
                                              RoundDown(g.Value.Y - ContainerClearance),
                                              RoundUp(g.Value.X + g.Value.Width + ContainerClearance),
                                              RoundUp(g.Value.Y + g.Value.Height + ContainerClearance)));

    private Dictionary<long, Area> InnerAreas { get; } =
        containers.ToDictionary(g => g.Key,
                                g => new Area(RoundUp(g.Value.X + InnerMargin),
                                              RoundUp(g.Value.Y + InnerMargin),
                                              RoundDown(g.Value.X + g.Value.Width - InnerMargin),
                                              RoundDown(g.Value.Y + g.Value.Height - InnerMargin)));

    private Dictionary<long, long> EnclosingContainers { get; } = GetEnclosingContainers(nodes, containers);

    private List<Area> LabelAreas { get; } = [];

    private List<Area> ArrowAreas { get; } = [];

    private List<RoutedLine> HorizontalLines { get; } = [];

    private List<RoutedLine> VerticalLines { get; } = [];

    private Dictionary<(long Node, Side Side), List<Slot>> Slots { get; } = [];

    private List<QueryTreeConnection> Added { get; } = [];

    private double Crossing { get; set; } = AvoidingCrossingCost;

    private int CrossingCount { get; set; }

    private Dictionary<long, List<double>>? Junctions { get; set; }

    private (long Source, int Row, long Target, int TargetRow) Current { get; set; }

    private bool IsSpacingEnforced { get; } = isSpacingEnforced;

    private bool IsEnforcing { get; set; }

    public void Add(QueryTreeConnection connection, bool isLink)
    {
        if (connection.Lines.Count == 0)
        {
            return;
        }

        for (var index = 0; index < connection.Lines.Count; index++)
        {
            var line = connection.Lines[index];

            var routed = new RoutedLine(line, connection, index, isLink);

            (IsHorizontal(line) ? HorizontalLines : VerticalLines).Add(routed);
        }

        HorizontalLines.Sort((a, b) => a.Line.Y1.CompareTo(b.Line.Y1));

        VerticalLines.Sort((a, b) => a.Line.X1.CompareTo(b.Line.X1));

        Added.Add(connection);

        Junctions = null;

        Reserve(connection);

        AddArrowAreas(connection);
    }

    public void Remove(QueryTreeConnection connection)
    {
        if (!Added.Remove(connection))
        {
            return;
        }

        HorizontalLines.RemoveAll(r => ReferenceEquals(r.Connection, connection));

        VerticalLines.RemoveAll(r => ReferenceEquals(r.Connection, connection));

        Junctions = null;

        Slots.Clear();

        ArrowAreas.Clear();

        foreach (var added in Added)
        {
            Reserve(added);

            AddArrowAreas(added);
        }
    }

    public void AddLabel(QueryTreeLabel label) => LabelAreas.Add(GetArea(label));

    public void RemoveLabel(QueryTreeLabel label) => LabelAreas.Remove(GetArea(label));

    public (int Crossings, double Cost) GetCost(QueryTreeConnection connection, IReadOnlyList<QueryTreeLine> lines)
    {
        Current = (connection.Source, connection.Row, connection.Target, connection.TargetRow);

        Crossing = AvoidingCrossingCost;

        CrossingCount = 0;

        var cost = Math.Max(0, lines.Count - 1) * BendCost;

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];

            cost += Math.Abs(line.X2 - line.X1) + Math.Abs(line.Y2 - line.Y1) + GetPenalty(line.X1, line.Y1, line.X2, line.Y2, index > 0);
        }

        return (CrossingCount, cost);
    }

    public bool IsClear(QueryTreeConnection connection, IEnumerable<QueryTreeLine> lines) => IsClear(connection, lines, true);

    public bool IsClearAcrossContainers(QueryTreeConnection connection, IEnumerable<QueryTreeLine> lines)
        => IsClear(connection, lines, false);

    public bool IsNearJunction(QueryTreeConnection connection, IReadOnlyList<QueryTreeLine> lines)
    {
        var junctions = Junctions ??= GetJunctions();

        var ends = lines.SelectMany(l => new[] { (X: l.X1, Y: l.Y1), (X: l.X2, Y: l.Y2) }).ToList();

        foreach (var line in lines)
        {
            var isHorizontal = IsHorizontal(line);

            var (low, high) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var at = isHorizontal ? line.Y1 : line.X1;

            foreach (var (other, compilationTreeConnection, _, _) in isHorizontal ? VerticalLines : HorizontalLines)
            {
                if (compilationTreeConnection.IsSameTarget(connection))
                {
                    continue;
                }

                var position = isHorizontal ? other.X1 : other.Y1;

                var (start, end) = isHorizontal ? GetSpan(other.Y1, other.Y2) : GetSpan(other.X1, other.X2);

                var isCrossing = position > low + Tolerance
                                 && position < high - Tolerance
                                 && at > start + Tolerance
                                 && at < end - Tolerance;

                if (isCrossing && (isHorizontal ? IsNear(position, at) : IsNear(at, position)))
                {
                    return true;
                }
            }
        }

        return false;

        bool IsNear(double x, double y)
            => (junctions.TryGetValue(GetKey(y), out var xs) && xs.Exists(e => Math.Abs(e - x) < Lead))
               || ends.Exists(e => Math.Abs(e.Y - y) < Tolerance && Math.Abs(e.X - x) < Lead);
    }

    public QueryTreeRoute? Route(QueryTreeNode source,
                                 int row,
                                 QueryTreeNode target,
                                 bool isDotted = false,
                                 bool isRightExitOnly = false,
                                 bool isRerouting = false,
                                 int targetRow = -1,
                                 long? from = null,
                                 long? to = null,
                                 bool isRightEntryOnly = false)
    {
        if (ReferenceEquals(source, target))
        {
            return null;
        }

        Current = (source.Id, row, target.Id, targetRow);

        var arrow = GetArrow(source.Id, target.Id, from, to, target.IsOutside);

        var isRightOnly = isDotted || isRightExitOnly;

        var exits = GetExits(source, row, isRightOnly, GetOuter(source, target), arrow == QueryTreeArrow.Source);

        var entries = GetEntries(target, targetRow, isRightEntryOnly, GetOuter(target, source), arrow == QueryTreeArrow.Target);

        var panels = GetObstacles(source, target);

        panels.AddRange(exits.Concat(entries).Where(c => c.IsArrow).Select(GetArrowArea));

        var merges = HorizontalLines.Concat(VerticalLines)
                                    .Where(l => IsOwn(l)
                                                && l.Connection.IsDotted == isDotted
                                                && (!isRightEntryOnly || IsEnteringRight(l.Connection, target)))
                                    .ToList();

        var branches = HorizontalLines.Concat(VerticalLines)
                                      .Where(l => IsBranch(l) && l.Connection.IsDotted == isDotted)
                                      .ToList();

        var inside = GetInner(source, target) is { } inner
            ? RouteIn(source, target, exits, entries, merges, branches, panels, isRerouting, inner)
            : null;

        Found? outside = null;

        if (inside is null)
        {
            outside = RouteIn(source, target, exits, entries, merges, branches, panels, isRerouting, null);
        }
        else if (isRightOnly
                 && inside.Lines.Count > SimpleLineCount
                 && GetContainer(source) is { } container
                 && ContainerAreas.TryGetValue(container, out var outer))
        {
            var outerExits = GetExits(source, row, isRightOnly, outer, arrow == QueryTreeArrow.Source);

            var outerEntries = GetEntries(target, targetRow, isRightEntryOnly, outer, arrow == QueryTreeArrow.Target);

            List<Area> obstacles =
            [
                .. GetObstacles(source, target),
                outer,
                .. outerExits.Concat(outerEntries).Where(c => c.IsArrow).Select(GetArrowArea)
            ];

            outside = RouteIn(source, target, outerExits, outerEntries, merges, branches, obstacles, isRerouting, null);
        }

        if ((inside is null || (outside is not null && IsSimpler(outside, inside)) ? outside : inside) is not { } found)
        {
            return null;
        }

        Commit(source, found.Start);

        Commit(target, found.End);

        return new QueryTreeRoute(found.Lines, [.. found.Start.Path, .. found.Lines, .. found.End.Path]);
    }

    private static bool IsEnteringRight(QueryTreeConnection connection, QueryTreeNode target)
        => connection.Lines[^1].X2 >= target.X + target.Width - Tolerance;

    private bool IsSimpler(Found outside, Found inside)
    {
        var connection = new QueryTreeConnection(Current.Source, Current.Row, Current.Target, [], TargetRow: Current.TargetRow);

        return GetCost(connection, outside.Lines).Cost + LeavingCost < GetCost(connection, inside.Lines).Cost;
    }

    private Found? RouteIn(QueryTreeNode source,
                           QueryTreeNode target,
                           List<Candidate> exits,
                           List<Candidate> entries,
                           List<RoutedLine> merges,
                           List<RoutedLine> branches,
                           List<Area> panels,
                           bool isRerouting,
                           Area? inner)
    {
        for (var attempt = 0; attempt <= (isRerouting ? 0 : MaximumRegionTries + 2); attempt++)
        {
            var isAvoiding = attempt == 0;

            var size = Math.Min(attempt, MaximumRegionTries);

            var margin = isRerouting ? RerouteMargin : RegionMargin * (isAvoiding ? 1 : 1 << (size - 1));

            Crossing = isAvoiding ? AvoidingCrossingCost : CrossingCost;

            IsEnforcing = IsSpacingEnforced && attempt <= MaximumRegionTries;

            var region = attempt > MaximumRegionTries + 1
                ? GetScene()
                : new Area(Math.Max(0, Math.Min(source.X, target.X) - margin),
                           Math.Max(0, Math.Min(source.Y, target.Y) - margin),
                           Math.Max(source.X + source.Width, target.X + target.Width) + margin,
                           Math.Max(source.Y + source.Height, target.Y + target.Height) + margin);

            if (inner is { } area)
            {
                region = region.Intersect(area);
            }

            var grid = new Grid(this, region, exits, entries, merges, branches, panels);

            var found = isAvoiding
                ? grid.Search(isRerouting ? RerouteExpansions : AvoidingExpansions, AvoidingEstimateWeight)
                : grid.Search(attempt > MaximumRegionTries + 1 ? SceneExpansions : MaximumExpansions, EstimateWeight);

            if (found is { } route)
            {
                return route with { Lines = Straighten(route.Lines, source, target, panels) };
            }
        }

        return null;
    }

    private static long GetKey(double value) => (long)Math.Round(value * 2);

    private Dictionary<long, List<double>> GetJunctions()
    {
        var junctions = new Dictionary<long, List<double>>();

        foreach (var line in HorizontalLines.Concat(VerticalLines).Select(r => r.Line))
        {
            foreach (var (x, y) in new[] { (line.X1, line.Y1), (line.X2, line.Y2) })
            {
                if (!junctions.TryGetValue(GetKey(y), out var xs))
                {
                    xs = [];

                    junctions[GetKey(y)] = xs;
                }

                xs.Add(x);
            }
        }

        return junctions;
    }

    private static Dictionary<long, long> GetEnclosingContainers(IReadOnlyList<QueryTreeNode> nodes,
                                                                 IReadOnlyDictionary<long, QueryTreeContainer> containers)
    {
        var enclosing = new Dictionary<long, long>();

        foreach (var node in nodes.Where(n => n.Container is null && n.Panel is null))
        {
            var found = containers.Where(c => c.Value.X <= node.X
                                              && c.Value.Y <= node.Y
                                              && c.Value.X + c.Value.Width >= node.X + node.Width
                                              && c.Value.Y + c.Value.Height >= node.Y + node.Height)
                                  .OrderBy(c => c.Value.Width * c.Value.Height)
                                  .Select(c => (long?)c.Key)
                                  .FirstOrDefault();

            if (found is { } container)
            {
                enclosing[node.Id] = container;
            }
        }

        return enclosing;
    }

    private long? GetContainer(QueryTreeNode node)
        => node.Container ?? node.Panel ?? (EnclosingContainers.TryGetValue(node.Id, out var container) ? container : null);

    private Area? GetInner(QueryTreeNode source, QueryTreeNode target)
        => GetContainer(source) is { } container && GetContainer(target) == container && InnerAreas.TryGetValue(container, out var area)
            ? area
            : null;

    private List<Area> GetObstacles(QueryTreeNode source, QueryTreeNode target)
        =>
        [
            .. ContainerAreas.Where(c => c.Key != GetContainer(source) || c.Key != GetContainer(target)).Select(c => c.Value),
            .. LabelAreas,
            .. ArrowAreas
        ];

    private QueryTreeArrow GetArrow(long source, long target, long? from, long? to, bool hasArrow)
        => hasArrow || Flow.IsData(source, target) ? Flow.GetArrow(source, target, from, to, hasArrow) : QueryTreeArrow.None;

    private void AddArrowAreas(QueryTreeConnection connection)
    {
        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        var arrow = GetArrow(connection.Source, connection.Target, connection.From, connection.To, connection.HasArrow);

        if (arrow == QueryTreeArrow.Target)
        {
            ArrowAreas.Add(GetArrowArea(last.X2, last.Y2, last.X1, last.Y1));
        }
        else if (arrow == QueryTreeArrow.Source)
        {
            ArrowAreas.Add(GetArrowArea(first.X1, first.Y1, first.X2, first.Y2));
        }
    }

    private static Area GetArrowArea(Candidate candidate)
        => GetArrowArea(candidate.EdgeX, candidate.EdgeY, candidate.OutsideX, candidate.OutsideY);

    private static Area GetArrowArea(double x, double y, double towardX, double towardY)
    {
        var (dx, dy) = (Math.Sign(towardX - x), Math.Sign(towardY - y));

        var (endX, endY) = (x + dx * ArrowAreaDepth, y + dy * ArrowAreaDepth);

        var (spreadX, spreadY) = (dx == 0 ? ArrowAreaHalfWidth : 0, dy == 0 ? ArrowAreaHalfWidth : 0);

        return new(RoundDown(Math.Min(x, endX) - spreadX),
                   RoundDown(Math.Min(y, endY) - spreadY),
                   RoundUp(Math.Max(x, endX) + spreadX),
                   RoundUp(Math.Max(y, endY) + spreadY));
    }

    private bool IsArrowClear(Area area)
    {
        if (ArrowAreas.Exists(a => a.Intersects(area)))
        {
            return false;
        }

        foreach (var isHorizontal in (ReadOnlySpan<bool>)[true, false])
        {
            var lines = CollectionsMarshal.AsSpan(isHorizontal ? HorizontalLines : VerticalLines);

            var (low, high) = isHorizontal ? (area.Top, area.Bottom) : (area.Left, area.Right);

            for (var index = FindFirst(lines, low, isHorizontal); index < lines.Length; index++)
            {
                var line = lines[index].Line;

                if ((isHorizontal ? line.Y1 : line.X1) >= high)
                {
                    break;
                }

                if (area.Intersects(GetBounds(line)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static Area GetBounds(QueryTreeLine line)
        => new(Math.Min(line.X1, line.X2), Math.Min(line.Y1, line.Y2), Math.Max(line.X1, line.X2), Math.Max(line.Y1, line.Y2));

    private static Area GetArea(QueryTreeLabel label)
        => new(RoundDown(label.X - Clearance),
               RoundDown(label.Y - Clearance),
               RoundUp(label.X + label.Width + Clearance),
               RoundUp(label.Y + label.Height + Clearance));

    private void Reserve(QueryTreeConnection connection)
    {
        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        Reserve(connection.Source, first.X1, first.Y1);

        Reserve(connection.Target, last.X2, last.Y2);
    }

    private static bool IsNearExit(RoutedLine routed, double x, double y)
    {
        var (first, last) = (routed.Connection.Lines[0], routed.Connection.Lines[^1]);

        return Math.Abs(y - first.Y1) <= 2 * QueryTreeNode.RowHeight
               &&Math.Abs(x - first.X1) + Math.Abs(y - first.Y1) < Math.Abs(x - last.X2) + Math.Abs(y - last.Y2);
    }

    private static double Round(double value) => Math.Round(value * 2) / 2;

    private static double RoundDown(double value) => Math.Floor(value * 2) / 2;

    private static double RoundUp(double value) => Math.Ceiling(value * 2) / 2;

    private static Area Inflate(QueryTreeNode node)
    {
        var clearance = (node.Container ?? node.Panel) is null ? Clearance : ContainedClearance;

        return new(RoundDown(node.X - clearance),
                   RoundDown(node.Y - clearance),
                   RoundUp(node.X + node.Width + clearance),
                   RoundUp(node.Y + node.Height + clearance));
    }

    private static double GetRowMiddle(QueryTreeNode node, int row) => node.Y + QueryTreeGeometry.GetRowMiddle(node, row);

    public static double GetPort(int index) => index == 0 ? 0 : (index % 2 == 1 ? -1 : 1) * ((index + 1) / 2) * PortGap;

    private static Side? GetSide(QueryTreeNode node, double x, double y)
    {
        var isAcross = y >= node.Y - Tolerance && y <= node.Y + node.Height + Tolerance;

        var isAlong = x >= node.X - Tolerance && x <= node.X + node.Width + Tolerance;

        return (isAcross, isAlong) switch
        {
            (true, _) when Math.Abs(x - node.X) < Tolerance => Side.Left,
            (true, _) when Math.Abs(x - node.X - node.Width) < Tolerance => Side.Right,
            (_, true) when Math.Abs(y - node.Y) < Tolerance => Side.Top,
            (_, true) when Math.Abs(y - node.Y - node.Height) < Tolerance => Side.Bottom,
            _ => null
        };
    }

    private void Reserve(long id, double x, double y)
    {
        if (!NodesById.TryGetValue(id, out var node) || GetSide(node, x, y) is not { } side)
        {
            return;
        }

        AddSlot(id, side, side is Side.Left or Side.Right ? y : x);
    }

    private void AddSlot(long id, Side side, double position)
    {
        if (!Slots.TryGetValue((id, side), out var slots))
        {
            slots = [];

            Slots[(id, side)] = slots;
        }

        if (!slots.Exists(s => Math.Abs(s.Position - position) < Tolerance))
        {
            slots.Add(new Slot(position));
        }
    }

    private void Commit(QueryTreeNode node, Port port)
    {
        if (port.Side is { } side)
        {
            AddSlot(node.Id, side, side is Side.Left or Side.Right ? port.EdgeY : port.EdgeX);
        }
    }

    private IEnumerable<double> GetFreePorts(QueryTreeNode node, Side side, double middle, double limit)
    {
        var slots = Slots.GetValueOrDefault((node.Id, side)) ?? [];

        for (var index = 0; Math.Abs(GetPort(index)) <= limit; index++)
        {
            var position = middle + GetPort(index);

            if (!slots.Exists(s => Math.Abs(s.Position - position) < PortGap - Tolerance))
            {
                yield return position;
            }
        }
    }

    private Candidate? GetFirstCandidate(QueryTreeNode node,
                                         Side side,
                                         double middle,
                                         double limit,
                                         Area? outer,
                                         double depth,
                                         bool isZoned = false)
    {
        foreach (var position in GetFreePorts(node, side, middle, limit))
        {
            if (GetClearCandidate(node, side, position, outer, depth, isZoned) is { } candidate)
            {
                return candidate;
            }
        }

        return null;
    }

    private IEnumerable<double> GetFreeEitherSide(QueryTreeNode node, Side side, double middle, double limit)
    {
        var slots = Slots.GetValueOrDefault((node.Id, side)) ?? [];

        int[] directions = [-1, 1];

        foreach (var direction in directions)
        {
            for (var offset = 0d; offset <= limit; offset += PortGap)
            {
                var position = middle + direction * offset;

                if (!slots.Exists(s => Math.Abs(s.Position - position) < PortGap - Tolerance))
                {
                    if (direction < 0 || offset > 0)
                    {
                        yield return position;
                    }

                    break;
                }
            }
        }
    }

    private List<Candidate> GetExits(QueryTreeNode source, int row, bool isRightOnly, Area? outer, bool isArrow)
    {
        ReadOnlySpan<Side> sides = isRightOnly ? [Side.Right] : [Side.Right, Side.Left];

        if (isArrow && GetArrowCandidates(source, row, sides, row < 0 && !isRightOnly, outer, true) is { Count: > 0 } arrows)
        {
            return arrows;
        }

        var exits = new List<Candidate>();

        var limit = GetPortLimit(row);

        foreach (var side in sides)
        {
            if (GetFirstCandidate(source, side, GetRowMiddle(source, row), limit, outer, 0) is { } candidate)
            {
                exits.Add(candidate);
            }
        }

        if (row < 0 && !isRightOnly)
        {
            AddVerticalCandidates(source, exits, outer, 0);
        }

        if (exits.Count > 0)
        {
            return exits;
        }

        if (isRightOnly && GetFirstCandidate(source, Side.Left, GetRowMiddle(source, row), limit, outer, 0) is { } left)
        {
            exits.Add(left);
        }

        foreach (var side in (ReadOnlySpan<Side>)[Side.Right, Side.Left])
        {
            if (GetCandidate(source, side, GetRowMiddle(source, row), outer) is { } candidate)
            {
                exits.Add(candidate);
            }
        }

        return exits;
    }

    private List<Candidate> GetEntries(QueryTreeNode target, int row, bool isRightOnly, Area? outer, bool isArrow)
    {
        ReadOnlySpan<Side> sides = isRightOnly ? [Side.Right] : [Side.Left, Side.Right];

        if (isArrow && GetArrowCandidates(target, row, sides, row < 0 && !isRightOnly, outer, true) is { Count: > 0 } arrows)
        {
            return arrows;
        }

        var entries = new List<Candidate>();

        AddEntries(target, row, sides, outer, entries);

        if (row < 0 && !isRightOnly)
        {
            AddVerticalCandidates(target, entries, outer, 0);
        }

        if (entries.Count == 0 && isRightOnly)
        {
            AddEntries(target, row, [Side.Left], outer, entries);
        }

        return entries;
    }

    private void AddEntries(QueryTreeNode target, int row, ReadOnlySpan<Side> sides, Area? outer, List<Candidate> entries)
    {
        foreach (var side in sides)
        {
            foreach (var y in GetFreeEitherSide(target, side, GetRowMiddle(target, row), GetPortLimit(row)))
            {
                if (GetClearCandidate(target, side, y, outer, 0) is { } candidate)
                {
                    entries.Add(candidate);
                }
            }
        }
    }

    private List<Candidate> GetArrowCandidates(QueryTreeNode node,
                                               int row,
                                               ReadOnlySpan<Side> sides,
                                               bool isVertical,
                                               Area? outer,
                                               bool isZoned)
    {
        var candidates = new List<Candidate>();

        foreach (var side in sides)
        {
            if (GetFirstCandidate(node, side, GetRowMiddle(node, row), GetPortLimit(row), outer, ArrowAreaDepth, isZoned) is { } candidate)
            {
                candidates.Add(candidate);
            }
        }

        if (isVertical)
        {
            AddVerticalCandidates(node, candidates, outer, ArrowAreaDepth, isZoned);
        }

        return candidates.Count > 0 || !isZoned ? candidates : GetArrowCandidates(node, row, sides, isVertical, outer, false);
    }

    private static double GetPortLimit(int row) => (row >= 0 ? QueryTreeNode.RowHeight : QueryTreeNode.HeaderHeight) / 2 - 1;

    private void AddVerticalCandidates(QueryTreeNode node, List<Candidate> candidates, Area? outer, double depth, bool isZoned = false)
    {
        foreach (var side in (ReadOnlySpan<Side>)[Side.Top, Side.Bottom])
        {
            if (GetFirstCandidate(node, side, node.X + node.Width / 2, node.Width / 2 - 1, outer, depth, isZoned) is { } candidate)
            {
                candidates.Add(candidate);
            }
        }
    }

    private Area? GetOuter(QueryTreeNode node, QueryTreeNode other)
        => GetContainer(node) is { } container && GetContainer(other) != container && ContainerAreas.TryGetValue(container, out var area)
            ? area
            : null;

    private Candidate? GetClearCandidate(QueryTreeNode node,
                                         Side side,
                                         double position,
                                         Area? outer,
                                         double depth,
                                         bool isZoned = false)
        => GetCandidate(node, side, position, outer, depth) is { } candidate
           && !ArrowAreas.Exists(a => a.Intersects(GetStub(candidate)))
           && (!isZoned || IsArrowClear(GetArrowArea(candidate)))
            ? candidate
            : null;

    private Candidate? GetCandidate(QueryTreeNode node, Side side, double position, Area? outer, double depth = 0)
    {
        var area = outer ?? Inflate(node);

        var at = Round(position);

        var isArrow = depth > 0;

        var candidate = side switch
        {
            Side.Left => new Candidate(side, node.X, at, Math.Min(area.Left, RoundDown(node.X - depth)), at, isArrow),
            Side.Right => new Candidate(side,
                                        node.X + node.Width,
                                        at,
                                        Math.Max(area.Right, RoundUp(node.X + node.Width + depth)),
                                        at,
                                        isArrow),
            Side.Top => new Candidate(side, at, node.Y, at, Math.Min(area.Top, RoundDown(node.Y - depth)), isArrow),
            _ => new Candidate(side, at, node.Y + node.Height, at, Math.Max(area.Bottom, RoundUp(node.Y + node.Height + depth)), isArrow)
        };

        return outer is null || !Nodes.Any(b => !ReferenceEquals(b, node) && IsCrossing(b, candidate)) ? candidate : null;
    }

    private static Area GetStub(Candidate candidate)
        => new(Math.Min(candidate.EdgeX, candidate.OutsideX),
               Math.Min(candidate.EdgeY, candidate.OutsideY),
               Math.Max(candidate.EdgeX, candidate.OutsideX),
               Math.Max(candidate.EdgeY, candidate.OutsideY));

    private static bool IsCrossing(QueryTreeNode node, Candidate candidate)
    {
        var (left, right) = (Math.Min(candidate.EdgeX, candidate.OutsideX), Math.Max(candidate.EdgeX, candidate.OutsideX));

        var (top, bottom) = (Math.Min(candidate.EdgeY, candidate.OutsideY), Math.Max(candidate.EdgeY, candidate.OutsideY));

        return left < node.X + node.Width && node.X < right && top < node.Y + node.Height && node.Y < bottom;
    }

    private Area GetScene()
        => new(0,
               0,
               Nodes.Max(n => n.X + n.Width) + RegionMargin,
               Nodes.Max(n => n.Y + n.Height) + RegionMargin);

    private bool IsCovered(double x, double y, bool isHorizontal, bool isSplit)
    {
        var lines = isHorizontal ? HorizontalLines : VerticalLines;

        var (at, along) = isHorizontal ? (y, x) : (x, y);

        for (var index = FindFirst(CollectionsMarshal.AsSpan(lines), at - Tolerance, isHorizontal); index < lines.Count; index++)
        {
            var routed = lines[index];

            var line = routed.Line;

            if ((isHorizontal ? line.Y1 : line.X1) > at + Tolerance)
            {
                break;
            }

            var (start, end) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            if (along < start - Tolerance || along > end + Tolerance)
            {
                continue;
            }

            if (!IsOwn(routed) && !(isSplit && IsBranch(routed)))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsNearCrossing(in RoutedLine branch, double x, double y)
    {
        var isHorizontal = IsHorizontal(branch.Line);

        var (at, along) = isHorizontal ? (y, x) : (x, y);

        var across = CollectionsMarshal.AsSpan(isHorizontal ? VerticalLines : HorizontalLines);

        for (var index = FindFirst(across, along - Lead, !isHorizontal); index < across.Length; index++)
        {
            ref readonly var routed = ref across[index];

            var line = routed.Line;

            var position = isHorizontal ? line.X1 : line.Y1;

            if (position >= along + Lead)
            {
                break;
            }

            var (start, end) = isHorizontal ? GetSpan(line.Y1, line.Y2) : GetSpan(line.X1, line.X2);

            if (at > start + Tolerance && at < end - Tolerance && !routed.Connection.IsSameTarget(branch.Connection))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOwn(in RoutedLine line)
        => (line.IsLink || line.Connection.Source == Current.Source)
           && line.Connection.Target == Current.Target
           && line.Connection.TargetRow == Current.TargetRow;

    private bool IsSibling(in RoutedLine line) => line.Connection.Source == Current.Source && line.Connection.Row == Current.Row;

    private bool IsBranch(in RoutedLine line) => IsSibling(line) && !IsOwn(line);

    private List<QueryTreeLine> Straighten(List<QueryTreeLine> lines,
                                           QueryTreeNode source,
                                           QueryTreeNode target,
                                           List<Area> areas)
    {
        if (lines.Count < 3)
        {
            return lines;
        }

        List<(double X, double Y)> points = [(lines[0].X1, lines[0].Y1), .. lines.Select(l => (l.X2, l.Y2))];

        var count = points.Count;

        var isChanged = true;

        while (isChanged)
        {
            isChanged = false;

            for (var index = 1; index + 2 < points.Count && !isChanged; index++)
            {
                var (from, to) = (points[index], points[index + 1]);

                if (Math.Abs(from.X - to.X) + Math.Abs(from.Y - to.Y) >= JogLimit)
                {
                    continue;
                }

                var isVertical = Math.Abs(from.X - to.X) < Tolerance;

                if (index >= 2)
                {
                    var before = points[index - 1];

                    var moved = isVertical ? (before.X, to.Y) : (to.X, before.Y);

                    if (IsClear(points[index - 2], moved, source, target, areas) && IsClear(moved, points[index + 2], source, target, areas))
                    {
                        points[index - 1] = moved;

                        points.RemoveRange(index, 2);

                        isChanged = true;

                        continue;
                    }
                }

                if (index + 3 < points.Count)
                {
                    var after = points[index + 2];

                    var moved = isVertical ? (after.X, from.Y) : (from.X, after.Y);

                    if (IsClear(points[index - 1], moved, source, target, areas) && IsClear(moved, points[index + 3], source, target, areas))
                    {
                        points[index + 2] = moved;

                        points.RemoveRange(index, 2);

                        isChanged = true;
                    }
                }
            }

            RemoveStraightPoints(points);
        }

        return points.Count == count
            ? lines
            : [.. points.Zip(points.Skip(1)).Select(p => new QueryTreeLine(p.First.X, p.First.Y, p.Second.X, p.Second.Y, false))];
    }

    private static void RemoveStraightPoints(List<(double X, double Y)> points)
    {
        for (var index = points.Count - 2; index >= 1; index--)
        {
            var (before, here, after) = (points[index - 1], points[index], points[index + 1]);

            var isStraight = (Math.Abs(before.Y - here.Y) < Tolerance && Math.Abs(here.Y - after.Y) < Tolerance)
                             || (Math.Abs(before.X - here.X) < Tolerance && Math.Abs(here.X - after.X) < Tolerance);

            if (isStraight)
            {
                points.RemoveAt(index);
            }
        }
    }

    private bool IsClear(QueryTreeConnection connection, IEnumerable<QueryTreeLine> lines, bool isContained)
    {
        if (!NodesById.TryGetValue(connection.Source, out var source) || !NodesById.TryGetValue(connection.Target, out var target))
        {
            return false;
        }

        Current = (connection.Source, connection.Row, connection.Target, connection.TargetRow);

        var areas = isContained ? GetObstacles(source, target) : [.. LabelAreas, .. ArrowAreas];

        var inner = GetInner(source, target);

        return lines.All(l => IsClear((l.X1, l.Y1), (l.X2, l.Y2), source, target, areas)
                              && (inner is not { } area || area.Covers(l.X1, l.Y1, l.X2, l.Y2)));
    }

    private bool IsClear((double X, double Y) from,
                         (double X, double Y) to,
                         QueryTreeNode source,
                         QueryTreeNode target,
                         List<Area> areas)
    {
        var span = new Area(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y), Math.Max(from.X, to.X), Math.Max(from.Y, to.Y));

        bool IsInside(QueryTreeNode node)
            => (ReferenceEquals(node, source) || ReferenceEquals(node, target)
                   ? new Area(node.X, node.Y, node.X + node.Width, node.Y + node.Height)
                   : Inflate(node)).Intersects(span);

        if (Nodes.Any(IsInside) || areas.Exists(a => a.Intersects(span)))
        {
            return false;
        }

        var isHorizontal = Math.Abs(from.Y - to.Y) < Tolerance;

        var at = isHorizontal ? from.Y : from.X;

        var (low, high) = isHorizontal ? GetSpan(from.X, to.X) : GetSpan(from.Y, to.Y);

        foreach (var routed in isHorizontal ? HorizontalLines : VerticalLines)
        {
            var line = routed.Line;

            var (start, end) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var distance = Math.Abs((isHorizontal ? line.Y1 : line.X1) - at);

            var shared = Math.Min(end, high) - Math.Max(start, low);

            var isOverlapping = distance < LaneGap - Tolerance && shared > -CollinearGap;

            if (!IsOwn(routed) && isOverlapping)
            {
                return false;
            }
        }

        foreach (var routed in isHorizontal ? VerticalLines : HorizontalLines)
        {
            var line = routed.Line;

            var position = isHorizontal ? line.X1 : line.Y1;

            var (start, end) = isHorizontal ? GetSpan(line.Y1, line.Y2) : GetSpan(line.X1, line.X2);

            var isCrossing = position > low + Tolerance
                             && position < high - Tolerance
                             && at >= start - JunctionGap
                             && at <= end + JunctionGap;

            if (!IsOwn(routed) && isCrossing && (Math.Abs(at - start) <= JunctionGap || Math.Abs(at - end) <= JunctionGap))
            {
                return false;
            }
        }

        return true;
    }

    private double GetPenalty(double x1, double y1, double x2, double y2, bool isTurning, bool isEnforced = false)
    {
        var isHorizontal = Math.Abs(y1 - y2) < Tolerance;

        var (low, high) = isHorizontal ? GetSpan(x1, x2) : GetSpan(y1, y2);

        var at = isHorizontal ? y1 : x1;

        var from = isHorizontal ? x1 : y1;

        var parallel = CollectionsMarshal.AsSpan(isHorizontal ? HorizontalLines : VerticalLines);

        var penalty = 0d;

        var isData = Flow.IsData(Current.Source, Current.Target);

        var range = Flow.HasData ? 2 * LaneGap : LaneGap;

        for (var index = FindFirst(parallel, at - range, isHorizontal); index < parallel.Length; index++)
        {
            ref readonly var routed = ref parallel[index];

            var line = routed.Line;

            var position = isHorizontal ? line.Y1 : line.X1;

            if (position >= at + range)
            {
                break;
            }

            if (position <= at - range)
            {
                continue;
            }

            var distance = Math.Abs(position - at);

            var isOwn = IsOwn(routed);

            if (isOwn && (distance <= 1 || distance >= LaneGap))
            {
                continue;
            }

            var isMixed = !isOwn && routed.IsLink && isData != Flow.IsData(routed.Connection.Source, routed.Connection.Target);

            var cost = isOwn ? NearbyCost : distance <= 1 ? OverlapCost : distance < LaneGap ? NearbyCost : isMixed ? MixedNearbyCost : 0;

            var (start, end) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var shared = Math.Min(end, high) - Math.Max(start, low);

            if (distance <= 1 && shared <= Tolerance && IsBranch(routed))
            {
                continue;
            }

            if (isEnforced && shared > Tolerance && distance < LaneGap - Tolerance && !isOwn && !IsSibling(routed))
            {
                return double.PositiveInfinity;
            }

            var isEndClose = distance <= 1 || (routed.IsLink && !isOwn && distance < LaneGap);

            if (shared > 0)
            {
                penalty += shared * cost;
            }
            else if (isEndClose && shared > -CollinearGap)
            {
                penalty += CollinearCost;
            }
        }

        var across = CollectionsMarshal.AsSpan(isHorizontal ? VerticalLines : HorizontalLines);

        for (var index = FindFirst(across, low + Tolerance, !isHorizontal); index < across.Length; index++)
        {
            ref readonly var routed = ref across[index];

            var line = routed.Line;

            var position = isHorizontal ? line.X1 : line.Y1;

            if (position > high + Tolerance)
            {
                break;
            }

            if (IsOwn(routed) || (Math.Abs(position - from) <= Tolerance && IsBranch(routed)))
            {
                continue;
            }

            var (start, end) = isHorizontal ? GetSpan(line.Y1, line.Y2) : GetSpan(line.X1, line.X2);

            if (at < start - Lead || at > end + Lead)
            {
                continue;
            }

            var isClear = at > start + Lead
                          && at < end - Lead
                          && !(isTurning && Math.Abs(position - from) < Lead)
                          && !HasJunctionNear(parallel, at, position, isHorizontal);

            penalty += isClear ? Crossing : Crossing + NearCrossingCost;

            CrossingCount++;
        }

        return penalty;
    }

    private static bool HasJunctionNear(ReadOnlySpan<RoutedLine> lines, double at, double position, bool isByY)
    {
        for (var index = FindFirst(lines, at - Lead, isByY); index < lines.Length; index++)
        {
            var line = lines[index].Line;

            if ((isByY ? line.Y1 : line.X1) >= at + Lead)
            {
                break;
            }

            var (first, second) = isByY ? (line.X1, line.X2) : (line.Y1, line.Y2);

            if (Math.Abs(first - position) <= Tolerance || Math.Abs(second - position) <= Tolerance)
            {
                return true;
            }
        }

        return false;
    }

    private static (double Low, double High) GetSpan(double first, double second) => (Math.Min(first, second), Math.Max(first, second));

    private static int FindFirst(ReadOnlySpan<RoutedLine> lines, double value, bool isByY)
    {
        var low = 0;

        var high = lines.Length;

        while (low < high)
        {
            var middle = (low + high) / 2;

            var line = lines[middle].Line;

            var position = isByY ? line.Y1 : line.X1;

            if (position < value)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private enum Side
    {
        Left,
        Right,
        Top,
        Bottom
    }

    private readonly record struct Area(double Left, double Top, double Right, double Bottom)
    {
        public bool Intersects(Area other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

        public bool Contains(double x, double y) => x > Left && x < Right && y > Top && y < Bottom;

        public bool Covers(double x1, double y1, double x2, double y2)
            => Math.Min(x1, x2) >= Left && Math.Max(x1, x2) <= Right && Math.Min(y1, y2) >= Top && Math.Max(y1, y2) <= Bottom;

        public Area Intersect(Area other)
            => new(Math.Max(Left, other.Left), Math.Max(Top, other.Top), Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
    }

    private readonly record struct RoutedLine(QueryTreeLine Line, QueryTreeConnection Connection, int Index, bool IsLink);

    private readonly record struct Slot(double Position);

    private readonly record struct Candidate(Side Side, double EdgeX, double EdgeY, double OutsideX, double OutsideY, bool IsArrow = false);

    private sealed record Port(int Column,
                               int Row,
                               int Direction,
                               double EdgeX,
                               double EdgeY,
                               Side? Side,
                               IReadOnlyList<QueryTreeLine> Path);

    private sealed record Found(List<QueryTreeLine> Lines, Port Start, Port End);

    private sealed class Grid
    {
        public Grid(QueryTreeRouter router,
                    Area region,
                    List<Candidate> exits,
                    List<Candidate> entries,
                    List<RoutedLine> merges,
                    List<RoutedLine> branches,
                    List<Area> panels)
        {
            Router = router;

            Obstacles = [.. router.Nodes.Select(Inflate).Concat(panels).Where(region.Intersects)];

            var xs = new List<double> { region.Left, region.Right };

            var ys = new List<double> { region.Top, region.Bottom };

            foreach (var candidate in exits.Concat(entries))
            {
                xs.Add(candidate.OutsideX);

                ys.Add(candidate.OutsideY);
            }

            foreach (var line in merges.Concat(branches).Select(l => l.Line))
            {
                xs.Add(line.X1);

                xs.Add(line.X2);

                ys.Add(line.Y1);

                ys.Add(line.Y2);
            }

            foreach (var obstacle in Obstacles)
            {
                for (var lane = 0; lane < LaneCount; lane++)
                {
                    var offset = lane * LaneGap;

                    xs.Add(obstacle.Left - offset);

                    xs.Add(obstacle.Right + offset);

                    ys.Add(obstacle.Top - offset);

                    ys.Add(obstacle.Bottom + offset);
                }
            }

            Xs = GetCoordinates(xs, region.Left, region.Right);

            Ys = GetCoordinates(ys, region.Top, region.Bottom);

            HorizontalBlocked = new bool[Xs.Length * Ys.Length];

            VerticalBlocked = new bool[Xs.Length * Ys.Length];

            foreach (var obstacle in Obstacles)
            {
                Block(obstacle);
            }

            Starts = [.. exits.Select(GetPort).OfType<Port>(), .. branches.SelectMany(GetSplitPorts)];

            Ends = [.. entries.Select(GetPort).OfType<Port>(), .. merges.SelectMany(GetMergePorts)];

            for (var index = 0; index < Ends.Count; index++)
            {
                EndCells.TryAdd(GetCell(Ends[index].Column, Ends[index].Row), index);
            }

            if (Ends.Count > 0)
            {
                EndBounds = new Area(Ends.Min(e => Xs[e.Column]),
                                     Ends.Min(e => Ys[e.Row]),
                                     Ends.Max(e => Xs[e.Column]),
                                     Ends.Max(e => Ys[e.Row]));
            }
        }

        private QueryTreeRouter Router { get; }

        private List<Area> Obstacles { get; }

        private double[] Xs { get; }

        private double[] Ys { get; }

        private bool[] HorizontalBlocked { get; }

        private bool[] VerticalBlocked { get; }

        private List<Port> Starts { get; }

        private List<Port> Ends { get; }

        private Dictionary<int, int> EndCells { get; } = [];

        private Area EndBounds { get; }

        private double Weight { get; set; }

        public Found? Search(int maximumExpansions, double weight)
        {
            Weight = weight;

            if (Starts.Count == 0 || Ends.Count == 0)
            {
                return null;
            }

            var states = new Dictionary<int, SearchState>();

            var queue = new PriorityQueue<int, double>();

            for (var index = 0; index < Starts.Count; index++)
            {
                var start = Starts[index];

                var state = GetState(start.Column, start.Row, start.Direction);

                var (x, y) = (Xs[start.Column], Ys[start.Row]);

                var cost = Math.Abs(x - start.EdgeX)
                           + Math.Abs(y - start.EdgeY)
                           + (start.Side is null ? 0 : Router.GetPenalty(start.EdgeX, start.EdgeY, x, y, false))
                           + GetPortCost(start);

                ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(states, state, out var exists);

                if (!exists || cost < known.Cost)
                {
                    known = new SearchState(cost, -1, index);

                    queue.Enqueue(state, cost + GetEstimate(start.Column, start.Row));
                }
            }

            var expansions = 0;

            while (queue.TryDequeue(out var state, out _) && expansions++ < maximumExpansions)
            {
                Router.Expansions++;

                var (column, row, direction) = GetParts(state);

                var cost = states[state].Cost;

                if (EndCells.TryGetValue(GetCell(column, row), out var found))
                {
                    return Build(state, states, Ends[found]);
                }

                for (var move = 0; move < MoveCount; move++)
                {
                    if (GetMove(column, row, move) is not var (nextColumn, nextRow, moveDirection))
                    {
                        continue;
                    }

                    var length = Math.Abs(Xs[nextColumn] - Xs[column]) + Math.Abs(Ys[nextRow] - Ys[row]);

                    var penalty = Router.GetPenalty(Xs[column],
                                                    Ys[row],
                                                    Xs[nextColumn],
                                                    Ys[nextRow],
                                                    moveDirection != direction,
                                                    Router.IsEnforcing);

                    if (double.IsPositiveInfinity(penalty))
                    {
                        continue;
                    }

                    var next = GetState(nextColumn, nextRow, moveDirection);

                    var isEnd = EndCells.TryGetValue(GetCell(nextColumn, nextRow), out var end);

                    var isTurnedEnd = isEnd && Ends[end].Side is not null && Ends[end].Direction != moveDirection;

                    var nextCost = cost
                                   + length
                                   + (moveDirection != direction ? BendCost : 0)
                                   + penalty
                                   + (isTurnedEnd ? BendCost : 0)
                                   + (isEnd ? GetPortCost(Ends[end]) + GetLeadCost(Ends[end], nextColumn, nextRow) : 0);

                    ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(states, next, out var exists);

                    if (exists && known.Cost <= nextCost)
                    {
                        continue;
                    }

                    known = new SearchState(nextCost, state, -1);

                    queue.Enqueue(next, nextCost + GetEstimate(nextColumn, nextRow));
                }
            }

            return null;
        }

        private static double GetPortCost(Port port) => port.Side is Side.Top or Side.Bottom ? VerticalPortCost : 0;

        private double GetLeadCost(Port port, int column, int row)
            => port.Side is null
                ? 0
                : Math.Abs(Xs[column] - port.EdgeX)
                  + Math.Abs(Ys[row] - port.EdgeY)
                  + Router.GetPenalty(Xs[column], Ys[row], port.EdgeX, port.EdgeY, false);

        private static double[] GetCoordinates(List<double> values, double low, double high)
        {
            var sorted = values.Select(Round).Where(v => v >= low && v <= high).Order().ToList();

            var coordinates = new List<double>(sorted.Count);

            foreach (var value in sorted)
            {
                if (coordinates.Count == 0 || value - coordinates[^1] > Tolerance / 2)
                {
                    coordinates.Add(value);
                }
            }

            return [.. coordinates];
        }

        private void Block(Area obstacle)
        {
            var firstRow = FindAbove(Ys, obstacle.Top);

            var lastRow = FindBelow(Ys, obstacle.Bottom);

            var firstColumn = FindAbove(Xs, obstacle.Left);

            var lastColumn = FindBelow(Xs, obstacle.Right);

            for (var row = firstRow; row <= lastRow; row++)
            {
                for (var column = Math.Max(0, firstColumn - 1); column <= lastColumn && column + 1 < Xs.Length; column++)
                {
                    HorizontalBlocked[GetCell(column, row)] = true;
                }
            }

            for (var column = firstColumn; column <= lastColumn; column++)
            {
                for (var row = Math.Max(0, firstRow - 1); row <= lastRow && row + 1 < Ys.Length; row++)
                {
                    VerticalBlocked[GetCell(column, row)] = true;
                }
            }
        }

        private static int FindAbove(double[] values, double value)
        {
            var index = Array.BinarySearch(values, value);

            return index >= 0 ? index + 1 : ~index;
        }

        private static int FindBelow(double[] values, double value)
        {
            var index = Array.BinarySearch(values, value);

            return index >= 0 ? index - 1 : ~index - 1;
        }

        private Port? GetPort(Candidate candidate)
        {
            var column = FindNearest(Xs, candidate.OutsideX);

            var row = FindNearest(Ys, candidate.OutsideY);

            if (column < 0 || row < 0 || Obstacles.Exists(o => o.Contains(Xs[column], Ys[row])))
            {
                return null;
            }

            var direction = candidate.Side is Side.Left or Side.Right ? Horizontal : Vertical;

            return new Port(column, row, direction, candidate.EdgeX, candidate.EdgeY, candidate.Side, []);
        }

        private IEnumerable<Port> GetMergePorts(RoutedLine routed)
        {
            foreach (var (column, row, isHorizontal) in GetPoints(routed))
            {
                var (x, y) = (Xs[column], Ys[row]);

                if (IsNearNode(routed, x, y)
                    || Router.IsCovered(x, y, isHorizontal, false)
                    || (routed.Connection.Source != Router.Current.Source && IsNearExit(routed, x, y)))
                {
                    continue;
                }

                var path = routed.Connection.Lines.Skip(routed.Index + 1).Prepend(routed.Line with { X1 = x, Y1 = y });

                yield return new Port(column, row, isHorizontal ? Vertical : Horizontal, x, y, null, GetPath(path));
            }
        }

        private IEnumerable<Port> GetSplitPorts(RoutedLine routed)
        {
            var end = routed.Connection.Lines[^1];

            foreach (var (column, row, isHorizontal) in GetPoints(routed))
            {
                var (x, y) = (Xs[column], Ys[row]);

                if (Math.Abs(x - end.X2) + Math.Abs(y - end.Y2) <= KeepOut
                    || Router.IsCovered(x, y, isHorizontal, true)
                    || Router.IsNearCrossing(routed, x, y))
                {
                    continue;
                }

                var path = routed.Connection.Lines.Take(routed.Index).Append(routed.Line with { X2 = x, Y2 = y });

                yield return new Port(column, row, isHorizontal ? Vertical : Horizontal, x, y, null, GetPath(path));
            }

            if (GetCornerPort(routed) is { } corner)
            {
                yield return corner;
            }
        }

        private Port? GetCornerPort(RoutedLine routed)
        {
            var line = routed.Line;

            if (routed.Index != routed.Connection.Lines.Count - 2)
            {
                return null;
            }

            var (column, row) = (FindNearest(Xs, line.X2), FindNearest(Ys, line.Y2));

            if (column < 0 || row < 0 || Obstacles.Exists(o => o.Contains(Xs[column], Ys[row])))
            {
                return null;
            }

            var path = routed.Connection.Lines.Take(routed.Index + 1);

            return new Port(column, row, IsHorizontal(line) ? Horizontal : Vertical, Xs[column], Ys[row], null, GetPath(path));
        }

        private IEnumerable<(int Column, int Row, bool IsHorizontal)> GetPoints(RoutedLine routed)
        {
            var line = routed.Line;

            var isHorizontal = IsHorizontal(line);

            var values = isHorizontal ? Xs : Ys;

            var (low, high) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var fixedIndex = isHorizontal ? FindNearest(Ys, line.Y1) : FindNearest(Xs, line.X1);

            if (fixedIndex < 0)
            {
                yield break;
            }

            for (var index = FindAbove(values, low - Tolerance); index < values.Length && values[index] <= high + Tolerance; index++)
            {
                var (column, row) = isHorizontal ? (index, fixedIndex) : (fixedIndex, index);

                if (!Obstacles.Exists(o => o.Contains(Xs[column], Ys[row])))
                {
                    yield return (column, row, isHorizontal);
                }
            }
        }

        private static List<QueryTreeLine> GetPath(IEnumerable<QueryTreeLine> lines) => [.. lines.Where(l => GetLength(l) > Tolerance)];

        private static bool IsNearNode(RoutedLine routed, double x, double y)
            => routed.Index == 0 && Math.Abs(x - routed.Line.X1) + Math.Abs(y - routed.Line.Y1) <= KeepOut;

        private static int FindNearest(double[] values, double value)
        {
            var index = Array.BinarySearch(values, Round(value));

            if (index >= 0)
            {
                return index;
            }

            index = ~index;

            var nearest = index > 0 && (index == values.Length || value - values[index - 1] < values[index] - value) ? index - 1 : index;

            return nearest < values.Length && Math.Abs(values[nearest] - value) <= Tolerance ? nearest : -1;
        }

        private (int Column, int Row, int Direction)? GetMove(int column, int row, int move)
            => move switch
            {
                0 when column + 1 < Xs.Length && !HorizontalBlocked[GetCell(column, row)] => (column + 1, row, Horizontal),
                1 when column > 0 && !HorizontalBlocked[GetCell(column - 1, row)] => (column - 1, row, Horizontal),
                2 when row + 1 < Ys.Length && !VerticalBlocked[GetCell(column, row)] => (column, row + 1, Vertical),
                3 when row > 0 && !VerticalBlocked[GetCell(column, row - 1)] => (column, row - 1, Vertical),
                _ => null
            };

        private double GetEstimate(int column, int row)
        {
            var (x, y) = (Xs[column], Ys[row]);

            var across = Math.Max(0, Math.Max(EndBounds.Left - x, x - EndBounds.Right));

            var along = Math.Max(0, Math.Max(EndBounds.Top - y, y - EndBounds.Bottom));

            return Weight * (across + along);
        }

        private int GetCell(int column, int row) => column * Ys.Length + row;

        private int GetState(int column, int row, int direction) => GetCell(column, row) * DirectionCount + direction;

        private (int Column, int Row, int Direction) GetParts(int state)
        {
            var point = state / DirectionCount;

            return (point / Ys.Length, point % Ys.Length, state % DirectionCount);
        }

        private Found Build(int state, Dictionary<int, SearchState> states, Port end)
        {
            var points = new List<(double X, double Y)> { (end.EdgeX, end.EdgeY) };

            var current = state;

            while (true)
            {
                var (column, row, _) = GetParts(current);

                points.Add((Xs[column], Ys[row]));

                if (states[current].Previous < 0)
                {
                    break;
                }

                current = states[current].Previous;
            }

            var start = Starts[states[current].Origin];

            points.Add((start.EdgeX, start.EdgeY));

            points.Reverse();

            var corners = new List<(double X, double Y)> { points[0] };

            for (var index = 1; index < points.Count - 1; index++)
            {
                var (before, here, after) = (corners[^1], points[index], points[index + 1]);

                var isStraight = (Math.Abs(before.Y - here.Y) < Tolerance && Math.Abs(here.Y - after.Y) < Tolerance)
                                 || (Math.Abs(before.X - here.X) < Tolerance && Math.Abs(here.X - after.X) < Tolerance);

                if (!isStraight)
                {
                    corners.Add(here);
                }
            }

            corners.Add(points[^1]);

            List<QueryTreeLine> lines =
            [
                .. corners.Zip(corners.Skip(1))
                          .Where(p => Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y) > Tolerance)
                          .Select(p => new QueryTreeLine(p.First.X, p.First.Y, p.Second.X, p.Second.Y, false))
            ];

            return new Found(lines, start, end);
        }

        private readonly record struct SearchState(double Cost, int Previous, int Origin);
    }
}
