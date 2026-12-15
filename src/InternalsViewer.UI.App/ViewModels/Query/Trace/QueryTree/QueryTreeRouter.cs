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
                                      bool isSpacingEnforced = true,
                                      List<(long Left, long Right)>? splits = null,
                                      double? sideClearance = null)
{
    public const double Clearance = 6;

    public const double ArrowLead = ArrowAreaDepth + QueryTreeHop.Radius;

    public const double StalkLength = LaneCount * LaneGap;

    private const int LaneCount = 6;

    private const double LaneGap = QueryTreeLayout.LinkGap;

    private const double RegionMargin = 120;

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

    private static readonly Attempt[] Attempts =
    [
        new(RegionMargin, AvoidingCrossingCost, AvoidingExpansions, AvoidingEstimateWeight, true),
        new(RegionMargin, CrossingCost, MaximumExpansions, EstimateWeight, true),
        new(2 * RegionMargin, CrossingCost, MaximumExpansions, EstimateWeight, true),
        new(2 * RegionMargin, CrossingCost, MaximumExpansions, EstimateWeight, false),
        new(null, CrossingCost, SceneExpansions, EstimateWeight, false)
    ];

    private static readonly Attempt[] RerouteAttempts =
    [
        new(RerouteMargin, AvoidingCrossingCost, RerouteExpansions, AvoidingEstimateWeight, true)
    ];

    public long Expansions { get; private set; }

    private IReadOnlyList<QueryTreeNode> Nodes { get; } = nodes;

    private Dictionary<long, QueryTreeNode> NodesById { get; } = nodes.ToDictionary(n => n.Id);

    private QueryTreeFlow Flow { get; } = flow ?? QueryTreeFlow.Empty;

    private Dictionary<long, QueryTreeArea> ContainerAreas { get; } =
        containers.ToDictionary(g => g.Key, g => GetInflated(GetBounds(g.Value), ContainerClearance));

    private Dictionary<long, QueryTreeArea> InnerAreas { get; } =
        containers.ToDictionary(g => g.Key,
                                g => new QueryTreeArea(RoundUp(g.Value.X + InnerMargin),
                                                       RoundUp(g.Value.Y + InnerMargin),
                                                       RoundDown(g.Value.X + g.Value.Width - InnerMargin),
                                                       RoundDown(g.Value.Y + g.Value.Height - InnerMargin)));

    private Dictionary<long, long> EnclosingContainers { get; } = GetEnclosingContainers(nodes, containers);

    private Dictionary<long, long> Partners { get; } = GetPartners(splits ?? []);

    private Dictionary<long, QueryTreeArea> HeaderAreas { get; } =
        containers.Where(c => c.Value.Operator is not null).ToDictionary(c => c.Key, c => GetInflated(GetHeaderArea(c.Value), Clearance));

    private List<QueryTreeArea> LabelAreas { get; } = [];

    private List<QueryTreeArea> ArrowAreas { get; } = [];

    private List<RoutedLine> HorizontalLines { get; } = [];

    private List<RoutedLine> VerticalLines { get; } = [];

    private Dictionary<(long Node, Side Side), List<double>> Slots { get; } = [];

    private List<QueryTreeConnection> Added { get; } = [];

    private HashSet<QueryTreeConnection> RoutedLinks { get; } = [];

    private Dictionary<long, List<double>>? Junctions { get; set; }

    private List<(double X, double Y)>? Terminals { get; set; }

    private bool IsSpacingEnforced { get; } = isSpacingEnforced;

    private double? SideClearance { get; } = sideClearance;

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

        if (isLink)
        {
            RoutedLinks.Add(connection);
        }

        Junctions = null;

        Terminals = null;

        Reserve(connection);

        AddArrowAreas(connection);
    }

    public void Remove(QueryTreeConnection connection)
    {
        if (!Added.Remove(connection))
        {
            return;
        }

        RoutedLinks.Remove(connection);

        HorizontalLines.RemoveAll(r => ReferenceEquals(r.Connection, connection));

        VerticalLines.RemoveAll(r => ReferenceEquals(r.Connection, connection));

        Junctions = null;

        Terminals = null;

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
        => GetCost(new LinkKey(connection), lines);

    public bool IsClear(QueryTreeConnection connection, IEnumerable<QueryTreeLine> lines) => IsClear(connection, lines, true);

    public bool IsClearAcrossContainers(QueryTreeConnection connection, IEnumerable<QueryTreeLine> lines)
        => IsClear(connection, lines, false);

    public bool IsNearJunction(QueryTreeConnection connection, IReadOnlyList<QueryTreeLine> lines)
    {
        var junctions = Junctions ??= GetJunctions();

        var terminals = Terminals ??= GetTerminals();

        (double X, double Y)[] own = connection.Lines.Count > 0
            ? [(connection.Lines[0].X1, connection.Lines[0].Y1), (connection.Lines[^1].X2, connection.Lines[^1].Y2)]
            : [];

        var ends = lines.SelectMany(l => new[] { (X: l.X1, Y: l.Y1), (X: l.X2, Y: l.Y2) }).ToList();

        var lead = Math.Max(ArrowLead, SideClearance ?? 0);

        foreach (var line in lines)
        {
            var isHorizontal = IsHorizontal(line);

            var (low, high) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var at = isHorizontal ? line.Y1 : line.X1;

            foreach (var (other, owner, _, _) in isHorizontal ? VerticalLines : HorizontalLines)
            {
                if (owner.IsSameTarget(connection))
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
               || ends.Exists(e => Math.Abs(e.Y - y) < Tolerance && Math.Abs(e.X - x) < Lead)
               || IsNearTerminal(CollectionsMarshal.AsSpan(terminals), x, y, lead)
               || IsNearTerminal(own, x, y, lead);
    }

    public QueryTreeRoute? Route(QueryTreeLink link,
                                 QueryTreeNode source,
                                 QueryTreeNode target,
                                 bool isRightExitOnly = false,
                                 bool isRightEntryOnly = false,
                                 bool isRerouting = false)
        => FindRoute(link, source, target, isRightExitOnly, isRightEntryOnly, isRerouting, link.IsDotted, Flow.HasData)
           ?? (link.IsDotted ? FindRoute(link, source, target, isRightExitOnly, isRightEntryOnly, isRerouting, false, Flow.HasData) : null)
           ?? (Flow.HasData ? FindRoute(link, source, target, isRightExitOnly, isRightEntryOnly, isRerouting, false, false) : null);

    private QueryTreeRoute? FindRoute(QueryTreeLink link,
                                      QueryTreeNode source,
                                      QueryTreeNode target,
                                      bool isRightExitOnly,
                                      bool isRightEntryOnly,
                                      bool isRerouting,
                                      bool isFillRouting,
                                      bool isArrow)
    {
        if (ReferenceEquals(source, target))
        {
            return null;
        }

        var key = new LinkKey(link);

        var (row, targetRow) = (link.Row, link.TargetRow);

        var isRightOnly = link.IsDotted || isRightExitOnly;

        var isHeaderEntry = isFillRouting && !target.IsPinned;

        var exits = GetExits(source, row, isRightOnly, GetOuter(source, target), isArrow, isFillRouting);

        var entries = GetEntries(target, targetRow, isRightEntryOnly, GetOuter(target, source), isArrow, isHeaderEntry);

        var panels = GetObstacles(source, target);

        panels.AddRange(exits.Concat(entries).Where(c => c.IsArrow).Select(GetArrowArea));

        var merges = HorizontalLines.Concat(VerticalLines)
                                    .Where(l => IsOwn(l, key)
                                                && l.Connection.IsDotted == link.IsDotted
                                                && (!isRightEntryOnly || (!l.IsLink && key.TargetRow < 0) || IsEnteringRight(l.Connection, target)))
                                    .ToList();

        var branches = HorizontalLines.Concat(VerticalLines)
                                      .Where(l => IsBranch(l, key) && l.Connection.IsDotted == link.IsDotted)
                                      .ToList();

        var attempts = isRerouting ? RerouteAttempts : Attempts;

        var inside = GetInner(source, target) is { } inner
            ? RouteIn(key, source, target, exits, entries, merges, branches, panels, attempts, inner)
            : null;

        Found? outside = null;

        if (inside is null)
        {
            outside = RouteIn(key, source, target, exits, entries, merges, branches, panels, attempts, null);
        }
        else if (isRightOnly
                 && inside.Lines.Count > SimpleLineCount
                 && GetContainer(source) is { } container
                 && ContainerAreas.TryGetValue(container, out var outer))
        {
            var outerExits = GetExits(source, row, isRightOnly, outer, isArrow, isFillRouting);

            var outerEntries = GetEntries(target, targetRow, isRightEntryOnly, outer, isArrow, isHeaderEntry);

            List<QueryTreeArea> obstacles =
            [
                .. GetObstacles(source, target),
                outer,
                .. outerExits.Concat(outerEntries).Where(c => c.IsArrow).Select(GetArrowArea)
            ];

            outside = RouteIn(key, source, target, outerExits, outerEntries, merges, branches, obstacles, attempts, null);
        }

        if ((inside is null || (outside is not null && IsSimpler(key, outside, inside)) ? outside : inside) is not { } found)
        {
            return null;
        }

        return new QueryTreeRoute(found.Lines, [.. found.Start.Path, .. found.Lines, .. found.End.Path], found.Start.Path.Count);
    }

    private static bool IsEnteringRight(QueryTreeConnection connection, QueryTreeNode target)
        => connection.Lines[^1].X2 >= target.X + target.Width - Tolerance;

    private (int Crossings, double Cost) GetCost(in LinkKey link, IReadOnlyList<QueryTreeLine> lines)
    {
        var crossings = 0;

        var cost = Math.Max(0, lines.Count - 1) * BendCost;

        var terminals = GetTerminals(link, lines);

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];

            cost += Math.Abs(line.X2 - line.X1)
                    + Math.Abs(line.Y2 - line.Y1)
                    + GetPenalty(link, AvoidingCrossingCost, line.X1, line.Y1, line.X2, line.Y2, index > 0, terminals, out var crossed);

            crossings += crossed;
        }

        return (crossings, cost);
    }

    private bool IsSimpler(in LinkKey link, Found outside, Found inside)
        => GetCost(link, outside.Lines).Cost + LeavingCost < GetCost(link, inside.Lines).Cost;

    private Found? RouteIn(LinkKey link,
                           QueryTreeNode source,
                           QueryTreeNode target,
                           List<Candidate> exits,
                           List<Candidate> entries,
                           List<RoutedLine> merges,
                           List<RoutedLine> branches,
                           List<QueryTreeArea> panels,
                           Attempt[] attempts,
                           QueryTreeArea? inner)
    {
        foreach (var attempt in attempts)
        {
            var region = attempt.Margin is { } margin
                ? new QueryTreeArea(Math.Max(0, Math.Min(source.X, target.X) - margin),
                                    Math.Max(0, Math.Min(source.Y, target.Y) - margin),
                                    Math.Max(source.X + source.Width, target.X + target.Width) + margin,
                                    Math.Max(source.Y + source.Height, target.Y + target.Height) + margin)
                : GetScene();

            if (inner is { } area)
            {
                region = region.Intersect(area);
            }

            var grid = new Grid(this, link, attempt, region, exits, entries, merges, branches, panels);

            if (grid.Search() is { } route)
            {
                var straight = Straighten(link, route.Lines, source, target, panels);

                if (!ReferenceEquals(straight, route.Lines))
                {
                    var before = GetCost(link, route.GetPath(route.Lines));

                    var after = GetCost(link, route.GetPath(straight));

                    if (after.Crossings <= before.Crossings)
                    {
                        return route with { Lines = straight };
                    }
                }

                return route;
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

    private List<(double X, double Y)> GetTerminals()
        => [.. Added.SelectMany(c => new[] { (c.Lines[0].X1, c.Lines[0].Y1), (c.Lines[^1].X2, c.Lines[^1].Y2) })];

    private (double X, double Y)[] GetTerminals(in LinkKey link, IReadOnlyList<QueryTreeLine> lines)
    {
        if (lines.Count == 0)
        {
            return [];
        }

        var (first, last) = (lines[0], lines[^1]);

        var isFromNode = NodesById.TryGetValue(link.Source, out var source) && GetSide(source, first.X1, first.Y1) is not null;

        var isToNode = NodesById.TryGetValue(link.Target, out var target) && GetSide(target, last.X2, last.Y2) is not null;

        return (isFromNode, isToNode) switch
        {
            (true, true) => [(first.X1, first.Y1), (last.X2, last.Y2)],
            (true, false) => [(first.X1, first.Y1)],
            (false, true) => [(last.X2, last.Y2)],
            _ => []
        };
    }

    private static bool IsNearTerminal(ReadOnlySpan<(double X, double Y)> terminals, double x, double y, double lead)
    {
        foreach (var (terminalX, terminalY) in terminals)
        {
            var isOnHorizontalLead = Math.Abs(terminalY - y) < Tolerance && Math.Abs(terminalX - x) < lead;

            var isBelowTerminal = y > terminalY && y - terminalY < ArrowLead;

            var isOnVerticalLead = Math.Abs(terminalX - x) < Tolerance && isBelowTerminal;

            if (isOnHorizontalLead || isOnVerticalLead)
            {
                return true;
            }
        }

        return false;
    }

    private static (double Low, double High) GetEndLeads(in RoutedLine routed)
    {
        var line = routed.Line;

        var (isFirstTerminal, isLastTerminal) = (routed.Index == 0, routed.Index == routed.Connection.Lines.Count - 1);

        var isRising = IsHorizontal(line) ? line.X1 <= line.X2 : line.Y1 <= line.Y2;

        var (isLowTerminal, isHighTerminal) = isRising ? (isFirstTerminal, isLastTerminal) : (isLastTerminal, isFirstTerminal);

        return (isLowTerminal ? ArrowLead : Lead, isHighTerminal && IsHorizontal(line) ? ArrowLead : Lead);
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

    private static Dictionary<long, long> GetPartners(List<(long Left, long Right)> splits)
    {
        var partners = new Dictionary<long, long>();

        foreach (var (left, right) in splits)
        {
            partners[left] = right;

            partners[right] = left;
        }

        return partners;
    }

    private long? GetContainer(QueryTreeNode node)
        => node.Container ?? node.Panel ?? (EnclosingContainers.TryGetValue(node.Id, out var container) ? container : null);

    internal long? GetContainer(long id) => NodesById.TryGetValue(id, out var node) ? GetContainer(node) : null;

    internal (double X, double Y)? GetFanPort(long id, int row, long other, int direction, bool isArrow)
    {
        var node = NodesById[id];

        var candidate = GetFirstCandidate(node, direction > 0 ? Side.Right : Side.Left, GetRowMiddle(node, row), GetPortLimit(row),
                                          GetOuter(node, NodesById[other]), isArrow ? ArrowAreaDepth : 0, isArrow);

        return candidate is { } port ? (port.EdgeX, port.EdgeY) : null;
    }

    internal double GetFanEdge(long id, long other, double port, int direction)
    {
        var node = NodesById[id];

        var area = GetOuter(node, NodesById[other]) ?? Inflate(node);

        return direction > 0 ? Math.Max(port + ArrowLead, area.Right) : Math.Min(port - ArrowLead, area.Left);
    }

    internal List<double> GetFanTracks(double near, double far, int direction, double width, double top, double bottom)
    {
        var tracks = new HashSet<double> { far };

        foreach (var routed in VerticalLines)
        {
            var line = routed.Line;

            if (Math.Min(line.Y1, line.Y2) > bottom || Math.Max(line.Y1, line.Y2) < top)
            {
                continue;
            }

            var track = direction * line.X1 - LaneGap;

            if (track < far && track - width >= (near + far) / 2)
            {
                tracks.Add(track);
            }
        }

        return [.. tracks.OrderDescending()];
    }

    internal bool IsFanClear(QueryTreeConnection connection)
    {
        var lines = connection.Lines;

        var source = NodesById[connection.Source];

        var target = NodesById[connection.Target];

        var obstacles = GetObstacles(source, target);

        var inner = GetInner(source, target);

        var key = new LinkKey(connection);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];

            var exit = i == 0 ? GetOuter(source, target) : null;

            var entry = i == lines.Count - 1 ? GetOuter(target, source) : null;

            var areas = exit.HasValue || entry.HasValue ? obstacles.Where(a => a != exit && a != entry).ToList() : obstacles;

            if (!IsClear(key, (line.X1, line.Y1), (line.X2, line.Y2), source, target, areas)
                || (inner is { } area && !area.Covers(line.X1, line.Y1, line.X2, line.Y2)))
            {
                return false;
            }
        }

        return true;
    }

    internal static QueryTreeArea GetHeaderArea(QueryTreeContainer container)
        => QueryTreeArea.FromSize(container.X, container.HeaderTop, container.HeaderRight - container.X, container.HeaderHeight);

    internal bool CrossesHeader(QueryTreeLine line)
        => !IsHorizontal(line) && HeaderAreas.Values.Any(a => a.Intersects(GetBounds(line)));

    private bool IsPartner(long container, long? other)
        => other is { } id && Partners.TryGetValue(id, out var partner) && partner == container;

    private bool IsSameArea(long container, long? other) => container == other || IsPartner(container, other);

    private QueryTreeArea? GetInner(QueryTreeNode source, QueryTreeNode target)
    {
        if (GetContainer(source) is not { } container
            || !IsSameArea(container, GetContainer(target))
            || !InnerAreas.TryGetValue(container, out var area))
        {
            return null;
        }

        return GetContainer(target) is { } other && other != container && InnerAreas.TryGetValue(other, out var partner)
            ? new QueryTreeArea(Math.Min(area.Left, partner.Left),
                                Math.Min(area.Top, partner.Top),
                                Math.Max(area.Right, partner.Right),
                                Math.Max(area.Bottom, partner.Bottom))
            : area;
    }

    private List<QueryTreeArea> GetObstacles(QueryTreeNode source, QueryTreeNode target)
    {
        var (from, to) = (GetContainer(source), GetContainer(target));

        return
        [
            .. ContainerAreas.Where(c => (c.Key != from || c.Key != to) && !IsPartner(c.Key, from) && !IsPartner(c.Key, to))
                             .Select(c => c.Value),
            .. HeaderAreas.Values,
            .. LabelAreas,
            .. ArrowAreas
        ];
    }

    private QueryTreeArrow GetArrow(long source, long target, long? from, long? to)
        => Flow.IsData(source, target) ? Flow.GetArrow(source, target, from, to) : QueryTreeArrow.None;

    private void AddArrowAreas(QueryTreeConnection connection)
    {
        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        var isEveryEnd = Flow.HasData && RoutedLinks.Contains(connection);

        var arrow = GetArrow(connection.Source, connection.Target, connection.From, connection.To);

        if (isEveryEnd || arrow == QueryTreeArrow.Target)
        {
            ArrowAreas.Add(GetArrowArea(last.X2, last.Y2, last.X1, last.Y1));
        }

        if (isEveryEnd || arrow == QueryTreeArrow.Source)
        {
            ArrowAreas.Add(GetArrowArea(first.X1, first.Y1, first.X2, first.Y2));
        }
    }

    private static QueryTreeArea GetArrowArea(Candidate candidate)
        => GetArrowArea(candidate.EdgeX, candidate.EdgeY, candidate.OutsideX, candidate.OutsideY);

    private static QueryTreeArea GetArrowArea(double x, double y, double towardX, double towardY)
    {
        var (dx, dy) = (Math.Sign(towardX - x), Math.Sign(towardY - y));

        var (endX, endY) = (x + dx * ArrowAreaDepth, y + dy * ArrowAreaDepth);

        var (spreadX, spreadY) = (dx == 0 ? ArrowAreaHalfWidth : 0, dy == 0 ? ArrowAreaHalfWidth : 0);

        return new(RoundDown(Math.Min(x, endX) - spreadX),
                   RoundDown(Math.Min(y, endY) - spreadY),
                   RoundUp(Math.Max(x, endX) + spreadX),
                   RoundUp(Math.Max(y, endY) + spreadY));
    }

    private bool IsArrowClear(QueryTreeArea area)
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

    private static QueryTreeArea GetArea(QueryTreeLabel label) => GetInflated(GetBounds(label), Clearance);

    private void Reserve(QueryTreeConnection connection)
    {
        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        Reserve(connection.Source, first.X1, first.Y1);

        Reserve(connection.Target, last.X2, last.Y2);
    }

    private static bool IsNearExit(RoutedLine routed, double x, double y)
    {
        var (first, last) = (routed.Connection.Lines[0], routed.Connection.Lines[^1]);

        var distance = Math.Abs(x - first.X1) + Math.Abs(y - first.Y1);

        return Math.Abs(y - first.Y1) <= 2 * QueryTreeNode.RowHeight
               && (routed.Connection.TargetRow < 0 || distance <= StalkLength)
               && distance < Math.Abs(x - last.X2) + Math.Abs(y - last.Y2);
    }

    private static double Round(double value) => Math.Round(value * 2) / 2;

    private static double RoundDown(double value) => Math.Floor(value * 2) / 2;

    private static double RoundUp(double value) => Math.Ceiling(value * 2) / 2;

    private static QueryTreeArea Inflate(QueryTreeNode node)
        => GetInflated(GetBounds(node), (node.Container ?? node.Panel) is null ? Clearance : ContainedClearance);

    private QueryTreeArea GetPassingArea(QueryTreeNode node)
    {
        var area = Inflate(node);

        return SideClearance is { } clearance
            ? area with
            {
                Left = Math.Min(area.Left, RoundDown(node.X - clearance)),
                Right = Math.Max(area.Right, RoundUp(node.X + node.Width + clearance))
            }
            : area;
    }

    private static QueryTreeArea GetInflated(QueryTreeArea area, double margin)
        => new(RoundDown(area.Left - margin), RoundDown(area.Top - margin), RoundUp(area.Right + margin), RoundUp(area.Bottom + margin));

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

        if (!slots.Exists(s => Math.Abs(s - position) < Tolerance))
        {
            slots.Add(position);
        }
    }

    private IEnumerable<double> GetFreePorts(QueryTreeNode node, Side side, double middle, double limit)
    {
        var slots = Slots.GetValueOrDefault((node.Id, side)) ?? [];

        for (var index = 0; Math.Abs(GetPort(index)) <= limit; index++)
        {
            var position = middle + GetPort(index);

            if (!slots.Exists(s => Math.Abs(s - position) < PortGap - Tolerance))
            {
                yield return position;
            }
        }
    }

    private Candidate? GetFirstCandidate(QueryTreeNode node,
                                         Side side,
                                         double middle,
                                         double limit,
                                         QueryTreeArea? outer,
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

                if (!slots.Exists(s => Math.Abs(s - position) < PortGap - Tolerance))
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

    private List<Candidate> GetExits(QueryTreeNode source,
                                     int row,
                                     bool isRightOnly,
                                     QueryTreeArea? outer,
                                     bool isArrow,
                                     bool isBottomExit = false)
    {
        if (isBottomExit && row < 0 && GetVerticalCandidates(source, row, [Side.Bottom], outer, isArrow) is { Count: > 0 } bottom)
        {
            return bottom;
        }

        ReadOnlySpan<Side> sides = isRightOnly ? [Side.Right] : [Side.Right, Side.Left];

        ReadOnlySpan<Side> verticals = row < 0 && !isRightOnly ? [Side.Top, Side.Bottom] : [];

        if (isArrow && GetArrowCandidates(source, row, sides, verticals, outer, true) is { Count: > 0 } arrows)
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

        AddVerticalCandidates(source, exits, verticals, outer, 0);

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

    private List<Candidate> GetEntries(QueryTreeNode target,
                                       int row,
                                       bool isRightOnly,
                                       QueryTreeArea? outer,
                                       bool isArrow,
                                       bool isHeaderEntry = false)
    {
        ReadOnlySpan<Side> sides = isRightOnly || isHeaderEntry ? [Side.Right] : [Side.Left, Side.Right];

        ReadOnlySpan<Side> verticals = row >= 0 || isRightOnly || isHeaderEntry ? [] : [Side.Top, Side.Bottom];

        if (isArrow && GetArrowCandidates(target, row, sides, verticals, outer, true) is { Count: > 0 } arrows)
        {
            return arrows;
        }

        var entries = new List<Candidate>();

        AddEntries(target, row, sides, outer, entries);

        AddVerticalCandidates(target, entries, verticals, outer, 0);

        if (entries.Count == 0 && isRightOnly)
        {
            AddEntries(target, row, [Side.Left], outer, entries);
        }

        if (entries.Count == 0)
        {
            foreach (var side in sides)
            {
                if (GetClearCandidate(target, side, GetRowMiddle(target, row), outer, isArrow ? ArrowAreaDepth : 0) is { } candidate)
                {
                    entries.Add(candidate);
                }
            }
        }

        return entries.Count == 0 && isHeaderEntry ? GetEntries(target, row, isRightOnly, outer, isArrow) : entries;
    }

    private void AddEntries(QueryTreeNode target, int row, ReadOnlySpan<Side> sides, QueryTreeArea? outer, List<Candidate> entries)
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

    private List<Candidate> GetVerticalCandidates(QueryTreeNode node,
                                                  int row,
                                                  ReadOnlySpan<Side> verticals,
                                                  QueryTreeArea? outer,
                                                  bool isArrow)
    {
        if (isArrow)
        {
            return GetArrowCandidates(node, row, [], verticals, outer, true);
        }

        var candidates = new List<Candidate>();

        AddVerticalCandidates(node, candidates, verticals, outer, 0);

        return candidates;
    }

    private List<Candidate> GetArrowCandidates(QueryTreeNode node,
                                               int row,
                                               ReadOnlySpan<Side> sides,
                                               ReadOnlySpan<Side> verticals,
                                               QueryTreeArea? outer,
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

        AddVerticalCandidates(node, candidates, verticals, outer, ArrowAreaDepth, isZoned);

        return candidates.Count > 0 || !isZoned ? candidates : GetArrowCandidates(node, row, sides, verticals, outer, false);
    }

    private static double GetPortLimit(int row) => (row >= 0 ? QueryTreeNode.RowHeight : QueryTreeNode.HeaderHeight) / 2 - 1;

    private void AddVerticalCandidates(QueryTreeNode node,
                                       List<Candidate> candidates,
                                       ReadOnlySpan<Side> verticals,
                                       QueryTreeArea? outer,
                                       double depth,
                                       bool isZoned = false)
    {
        foreach (var side in verticals)
        {
            if (GetFirstCandidate(node, side, node.X + node.Width / 2, node.Width / 2 - 1, outer, depth, isZoned) is { } candidate)
            {
                candidates.Add(candidate);
            }
        }
    }

    private QueryTreeArea? GetOuter(QueryTreeNode node, QueryTreeNode other)
        => GetContainer(node) is { } container
           && !IsSameArea(container, GetContainer(other))
           && ContainerAreas.TryGetValue(container, out var area)
            ? area
            : null;

    private Candidate? GetClearCandidate(QueryTreeNode node,
                                         Side side,
                                         double position,
                                         QueryTreeArea? outer,
                                         double depth,
                                         bool isZoned = false)
        => GetCandidate(node, side, position, outer, depth) is { } candidate
           && !ArrowAreas.Exists(a => a.Intersects(GetStub(candidate)))
           && (!isZoned || IsArrowClear(GetArrowArea(candidate)))
            ? candidate
            : null;

    private Candidate? GetCandidate(QueryTreeNode node, Side side, double position, QueryTreeArea? outer, double depth = 0)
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

        var container = GetContainer(node);

        var stub = GetStub(candidate);

        var isFoldedSide = IsFolded(node) && side is Side.Left or Side.Right;

        return !HeaderAreas.Any(h => !(isFoldedSide && h.Key == container) && h.Value.Intersects(stub))
               && !LabelAreas.Exists(a => a.Intersects(stub))
               && !Nodes.Any(b => !ReferenceEquals(b, node) && IsCrossing(b, candidate, outer is not null && GetContainer(b) == container))
            ? candidate
            : null;
    }

    private static QueryTreeArea GetStub(Candidate candidate)
        => GetBounds(candidate.EdgeX, candidate.EdgeY, candidate.OutsideX, candidate.OutsideY);

    private static bool IsCrossing(QueryTreeNode node, Candidate candidate, bool isBeside)
        => GetStub(candidate).Intersects(isBeside ? Inflate(node) : GetBounds(node));

    private QueryTreeArea GetScene()
        => new(0,
               0,
               Nodes.Max(n => n.X + n.Width) + RegionMargin,
               Nodes.Max(n => n.Y + n.Height) + RegionMargin);

    private bool IsCovered(in LinkKey link, double x, double y, bool isHorizontal, bool isSplit)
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

            if (!IsOwn(routed, link) && !(isSplit && IsBranch(routed, link)))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsNearCrossing(in RoutedLine branch, double x, double y, List<RoutedLine> merges)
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

            var isJoined = Math.Abs(position - along) <= Tolerance && merges.Contains(routed);

            if (at > start + Tolerance && at < end - Tolerance && !routed.Connection.IsSameTarget(branch.Connection) && !isJoined)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOwn(in RoutedLine line, in LinkKey link)
        => (line.IsLink || link.TargetRow >= 0 || line.Connection.Source == link.Source)
           && line.Connection.Target == link.Target
           && line.Connection.TargetRow == link.TargetRow;

    private static bool IsSibling(in RoutedLine line, in LinkKey link)
        => line.Connection.Source == link.Source && line.Connection.Row == link.Row;

    private static bool IsBranch(in RoutedLine line, in LinkKey link) => IsSibling(line, link) && !IsOwn(line, link);

    private List<QueryTreeLine> Straighten(LinkKey link,
                                           List<QueryTreeLine> lines,
                                           QueryTreeNode source,
                                           QueryTreeNode target,
                                           List<QueryTreeArea> areas)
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

                    if (IsClear(link, points[index - 2], moved, source, target, areas)
                        && IsClear(link, moved, points[index + 2], source, target, areas))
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

                    if (IsClear(link, points[index - 1], moved, source, target, areas)
                        && IsClear(link, moved, points[index + 3], source, target, areas))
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
            : [.. points.Zip(points.Skip(1)).Select(p => new QueryTreeLine(p.First.X, p.First.Y, p.Second.X, p.Second.Y))];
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

        var link = new LinkKey(connection);

        var areas = isContained ? GetObstacles(source, target) : [.. HeaderAreas.Values, .. LabelAreas, .. ArrowAreas];

        var inner = GetInner(source, target);

        return lines.All(l => IsClear(link, (l.X1, l.Y1), (l.X2, l.Y2), source, target, areas)
                              && (inner is not { } area || area.Covers(l.X1, l.Y1, l.X2, l.Y2)));
    }

    private bool IsClear(LinkKey link,
                         (double X, double Y) from,
                         (double X, double Y) to,
                         QueryTreeNode source,
                         QueryTreeNode target,
                         List<QueryTreeArea> areas)
    {
        var span = GetBounds(from.X, from.Y, to.X, to.Y);

        bool IsInside(QueryTreeNode node)
            => (ReferenceEquals(node, source) || ReferenceEquals(node, target) ? GetBounds(node) : GetPassingArea(node)).Intersects(span);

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

            if (!IsOwn(routed, link) && isOverlapping)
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

            if (!IsOwn(routed, link) && isCrossing && (Math.Abs(at - start) <= JunctionGap || Math.Abs(at - end) <= JunctionGap))
            {
                return false;
            }
        }

        return true;
    }

    private double GetPenalty(in LinkKey link,
                              double crossingCost,
                              double x1,
                              double y1,
                              double x2,
                              double y2,
                              bool isTurning,
                              ReadOnlySpan<(double X, double Y)> terminals,
                              out int crossings,
                              bool isEnforced = false)
    {
        crossings = 0;

        var isHorizontal = Math.Abs(y1 - y2) < Tolerance;

        var (low, high) = isHorizontal ? GetSpan(x1, x2) : GetSpan(y1, y2);

        var at = isHorizontal ? y1 : x1;

        var from = isHorizontal ? x1 : y1;

        var parallel = CollectionsMarshal.AsSpan(isHorizontal ? HorizontalLines : VerticalLines);

        var penalty = 0d;

        var isData = Flow.IsData(link.Source, link.Target);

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

            var isOwn = IsOwn(routed, link);

            if (isOwn && (distance <= 1 || distance >= LaneGap))
            {
                continue;
            }

            var isMixed = !isOwn && routed.IsLink && isData != Flow.IsData(routed.Connection.Source, routed.Connection.Target);

            var cost = isOwn ? NearbyCost : distance <= 1 ? OverlapCost : distance < LaneGap ? NearbyCost : isMixed ? MixedNearbyCost : 0;

            var (start, end) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var shared = Math.Min(end, high) - Math.Max(start, low);

            if (distance <= 1 && shared <= Tolerance && IsBranch(routed, link))
            {
                continue;
            }

            if (isEnforced && shared > Tolerance && distance < LaneGap - Tolerance && !isOwn
                && !(distance <= Tolerance && IsSibling(routed, link)))
            {
                return double.PositiveInfinity;
            }

            var isEndClose = distance <= 1 || (routed.IsLink && !isOwn && distance < LaneGap);

            if (isHorizontal && position - at is > Tolerance and < Lead - Tolerance && HasCrossing(routed, low - Lead, high + Lead))
            {
                penalty += NearCrossingCost;
            }

            if (shared > 0)
            {
                penalty += shared * cost;
            }
            else if (isEndClose && shared > -CollinearGap)
            {
                if (isEnforced && routed.IsLink && !isOwn && distance > Tolerance)
                {
                    return double.PositiveInfinity;
                }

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

            if (IsOwn(routed, link) || (Math.Abs(position - from) <= Tolerance && IsBranch(routed, link)))
            {
                continue;
            }

            var (start, end) = isHorizontal ? GetSpan(line.Y1, line.Y2) : GetSpan(line.X1, line.X2);

            if (at < start - Lead || at > end + Lead)
            {
                continue;
            }

            var isInside = at > start + Tolerance && at < end - Tolerance;

            if (isEnforced && isInside && SideClearance is { } clearance
                && (isHorizontal ? IsInOwnStalk(terminals, position, at, clearance) : IsInStalk(routed, at, clearance)))
            {
                return double.PositiveInfinity;
            }

            var (startLead, endLead) = GetEndLeads(routed);

            var isClear = at > start + startLead
                          && at < end - endLead
                          && !(isTurning && Math.Abs(position - from) < Lead)
                          && !HasJunctionNear(parallel, at, position, isHorizontal)
                          && !(isHorizontal
                                   ? IsNearTerminal(terminals, position, at, ArrowLead)
                                   : IsNearTerminal(terminals, at, position, ArrowLead));

            var isUnderLine = isHorizontal ? HasLineAbove(parallel, at, position) : HasLineAbove(across, position, at);

            penalty += (isClear ? crossingCost : crossingCost + NearCrossingCost) + (isUnderLine ? NearCrossingCost : 0);

            crossings++;
        }

        return penalty;
    }

    private bool IsInStalk(in RoutedLine routed, double x, double clearance)
    {
        var (line, connection) = (routed.Line, routed.Connection);

        if (routed.Index == 0 && Math.Abs(x - line.X1) < clearance && IsOnSide(connection.Source, line.X1, line.Y1))
        {
            return true;
        }

        return routed.Index == connection.Lines.Count - 1
               && Math.Abs(x - line.X2) < clearance
               && IsOnSide(connection.Target, line.X2, line.Y2);
    }

    private static bool IsInOwnStalk(ReadOnlySpan<(double X, double Y)> terminals, double x, double y, double clearance)
    {
        foreach (var (terminalX, terminalY) in terminals)
        {
            if (Math.Abs(terminalY - y) < Tolerance && Math.Abs(terminalX - x) < clearance)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOnSide(long id, double x, double y)
        => NodesById.TryGetValue(id, out var node) && GetSide(node, x, y) is Side.Left or Side.Right;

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

    private static bool HasLineAbove(ReadOnlySpan<RoutedLine> horizontals, double y, double x)
    {
        for (var index = FindFirst(horizontals, y - Lead + Tolerance, true); index < horizontals.Length; index++)
        {
            var line = horizontals[index].Line;

            if (line.Y1 >= y - Tolerance)
            {
                break;
            }

            var (left, right) = GetSpan(line.X1, line.X2);

            if (Math.Min(right, x + Lead) - Math.Max(left, x - Lead) > Tolerance)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasCrossing(in RoutedLine routed, double low, double high)
    {
        var line = routed.Line;

        var (start, end) = GetSpan(line.X1, line.X2);

        var verticals = CollectionsMarshal.AsSpan(VerticalLines);

        for (var index = FindFirst(verticals, Math.Max(low, start + QueryTreeHop.Radius), false); index < verticals.Length; index++)
        {
            ref readonly var vertical = ref verticals[index];

            if (vertical.Line.X1 >= Math.Min(high, end - QueryTreeHop.Radius))
            {
                break;
            }

            var (top, bottom) = GetSpan(vertical.Line.Y1, vertical.Line.Y2);

            if (!vertical.Connection.IsSameTarget(routed.Connection) && line.Y1 > top + Tolerance && line.Y1 < bottom - Tolerance)
            {
                return true;
            }
        }

        return false;
    }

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

    private readonly record struct LinkKey(long Source, int Row, long Target, int TargetRow, long? From, long? To)
    {
        public LinkKey(QueryTreeLink link) : this(link.Source, link.Row, link.Target, link.TargetRow, link.From, link.To)
        {
        }

        public LinkKey(QueryTreeConnection connection)
            : this(connection.Source, connection.Row, connection.Target, connection.TargetRow, connection.From, connection.To)
        {
        }
    }

    private readonly record struct Attempt(double? Margin,
                                           double CrossingCost,
                                           int MaximumExpansions,
                                           double EstimateWeight,
                                           bool IsEnforced);

    private readonly record struct RoutedLine(QueryTreeLine Line, QueryTreeConnection Connection, int Index, bool IsLink);

    private readonly record struct Candidate(Side Side, double EdgeX, double EdgeY, double OutsideX, double OutsideY, bool IsArrow = false);

    private sealed record Port(int Column,
                               int Row,
                               int Direction,
                               double EdgeX,
                               double EdgeY,
                               Side? Side,
                               IReadOnlyList<QueryTreeLine> Path);

    private sealed record Found(List<QueryTreeLine> Lines, Port Start, Port End)
    {
        public List<QueryTreeLine> GetPath(List<QueryTreeLine> lines) => [.. Start.Path, .. lines, .. End.Path];
    }

    private sealed class Grid
    {
        public Grid(QueryTreeRouter router,
                    LinkKey link,
                    Attempt attempt,
                    QueryTreeArea region,
                    List<Candidate> exits,
                    List<Candidate> entries,
                    List<RoutedLine> merges,
                    List<RoutedLine> branches,
                    List<QueryTreeArea> panels)
        {
            Router = router;

            Link = link;

            Attempt = attempt;

            Merges = merges;

            Obstacles =
            [
                .. router.Nodes.Select(n => attempt.IsEnforced && n.Id != link.Source && n.Id != link.Target
                                                ? router.GetPassingArea(n)
                                                : Inflate(n))
                               .Concat(panels)
                               .Where(region.Intersects)
            ];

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

            ValueTracks = new QueryTreeLaneMap();

            if (link.From.HasValue || link.To.HasValue)
            {
                foreach (var routed in router.HorizontalLines.Concat(router.VerticalLines))
                {
                    if (routed.IsLink && QueryTreeLaneMap.IsSameValue(link.From, link.To, routed.Connection)
                        && region.IsTouching(GetBounds(routed.Line)))
                    {
                        ValueTracks.Add(routed.Line);
                    }
                }

                xs.AddRange(ValueTracks.Columns);

                ys.AddRange(ValueTracks.Rows);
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

            Terminals = [.. Starts.Concat(Ends).Where(p => p.Side is not null).Select(p => (p.EdgeX, p.EdgeY))];

            for (var index = 0; index < Ends.Count; index++)
            {
                EndCells.TryAdd(GetCell(Ends[index].Column, Ends[index].Row), index);
            }

            if (Ends.Count > 0)
            {
                EndBounds = new QueryTreeArea(Ends.Min(e => Xs[e.Column]),
                                              Ends.Min(e => Ys[e.Row]),
                                              Ends.Max(e => Xs[e.Column]),
                                              Ends.Max(e => Ys[e.Row]));
            }
        }

        private QueryTreeRouter Router { get; }

        private QueryTreeLaneMap ValueTracks { get; }

        private LinkKey Link { get; }

        private Attempt Attempt { get; }

        private List<RoutedLine> Merges { get; }

        private List<QueryTreeArea> Obstacles { get; }

        private double[] Xs { get; }

        private double[] Ys { get; }

        private bool[] HorizontalBlocked { get; }

        private bool[] VerticalBlocked { get; }

        private List<Port> Starts { get; }

        private List<Port> Ends { get; }

        private (double X, double Y)[] Terminals { get; }

        private Dictionary<int, int> EndCells { get; } = [];

        private QueryTreeArea EndBounds { get; }

        public Found? Search()
        {
            if (Starts.Count == 0 || Ends.Count == 0)
            {
                return null;
            }

            var states = new Dictionary<int, SearchState>();

            var queue = new PriorityQueue<(int State, double Cost), double>();

            for (var index = 0; index < Starts.Count; index++)
            {
                var start = Starts[index];

                var state = GetState(start.Column, start.Row, start.Direction);

                var (x, y) = (Xs[start.Column], Ys[start.Row]);

                var cost = Math.Abs(x - start.EdgeX)
                           + Math.Abs(y - start.EdgeY)
                           + (start.Side is null ? 0 : GetPenalty(start.EdgeX, start.EdgeY, x, y, false))
                           + GetPortCost(start);

                ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(states, state, out var exists);

                if (!exists || cost < known.Cost)
                {
                    known = new SearchState(cost, -1, index);

                    queue.Enqueue((state, cost), cost + GetEstimate(start.Column, start.Row));
                }
            }

            var expansions = 0;

            var isEnforced = Router.IsSpacingEnforced && Attempt.IsEnforced;

            while (expansions < Attempt.MaximumExpansions && queue.TryDequeue(out var entry, out _))
            {
                var (state, cost) = entry;

                if (cost > states[state].Cost)
                {
                    continue;
                }

                expansions++;

                Router.Expansions++;

                var (column, row, direction) = GetParts(state);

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

                    var penalty = GetPenalty(Xs[column], Ys[row], Xs[nextColumn], Ys[nextRow], moveDirection != direction, isEnforced);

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

                    queue.Enqueue((next, nextCost), nextCost + GetEstimate(nextColumn, nextRow));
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
                  + GetPenalty(Xs[column], Ys[row], port.EdgeX, port.EdgeY, false);

        private double GetPenalty(double x1, double y1, double x2, double y2, bool isTurning, bool isEnforced = false)
            => Router.GetPenalty(Link, Attempt.CrossingCost, x1, y1, x2, y2, isTurning, Terminals, out _, isEnforced)
               + ValueTracks.GetTravelCost(x1, y1, x2, y2);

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

        private void Block(QueryTreeArea obstacle)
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
                    || Router.IsCovered(Link, x, y, isHorizontal, false)
                    || (routed.Connection.Source != Link.Source && IsNearExit(routed, x, y)))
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

            var isSharedArrival = Link.Row >= 0
                                  && Router.GetArrow(Link.Source, Link.Target, Link.From, Link.To) == QueryTreeArrow.Source
                                  && Router.GetArrow(routed.Connection.Source, routed.Connection.Target,
                                                     routed.Connection.From, routed.Connection.To) == QueryTreeArrow.Source;

            var isShortStalk = routed.Connection.Target != Link.Target && !isSharedArrival;

            var travelled = routed.Connection.Lines.Take(routed.Index).Sum(GetLength);

            if (isShortStalk && travelled > StalkLength)
            {
                yield break;
            }

            foreach (var (column, row, isHorizontal) in GetPoints(routed))
            {
                var (x, y) = (Xs[column], Ys[row]);

                if ((isShortStalk && travelled + Math.Abs(x - routed.Line.X1) + Math.Abs(y - routed.Line.Y1) > StalkLength)
                    || Math.Abs(x - end.X2) + Math.Abs(y - end.Y2) <= KeepOut
                    || Router.IsCovered(Link, x, y, isHorizontal, true)
                    || Router.IsNearCrossing(routed, x, y, Merges))
                {
                    continue;
                }

                var path = routed.Connection.Lines.Take(routed.Index).Append(routed.Line with { X2 = x, Y2 = y });

                yield return new Port(column, row, isHorizontal ? Vertical : Horizontal, x, y, null, GetPath(path));
            }

            if (GetCornerPort(routed) is { } corner && (!isShortStalk || travelled + GetLength(routed.Line) <= StalkLength))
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

            return Attempt.EstimateWeight * (across + along);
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

            RemoveStraightPoints(points);

            List<QueryTreeLine> lines =
            [
                .. points.Zip(points.Skip(1))
                         .Where(p => Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y) > Tolerance)
                         .Select(p => new QueryTreeLine(p.First.X, p.First.Y, p.Second.X, p.Second.Y))
            ];

            return new Found(lines, start, end);
        }

        private readonly record struct SearchState(double Cost, int Previous, int Origin);
    }
}
