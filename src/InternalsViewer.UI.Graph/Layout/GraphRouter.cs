using System.Runtime.InteropServices;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using static InternalsViewer.UI.Graph.Layout.GraphGeometry;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed class GraphRouter(IReadOnlyList<GraphNode> nodes,
                                  IReadOnlyDictionary<long, GraphContainer> containers,
                                  GraphFlow? flow = null,
                                  bool isSpacingEnforced = true,
                                  List<(long Left, long Right)>? splits = null,
                                  double? sideClearance = null,
                                  GraphSearchBuffer? buffer = null)
{
    public const double Clearance = 6;

    public const double ArrowLead = ArrowAreaDepth + GraphHop.Radius;

    public const double StalkLength = LaneCount * LaneGap;

    private const int LaneCount = 6;

    private const double LaneGap = GraphLayout.LinkGap;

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

    private const double Lead = GraphHop.Lead;

    private const double NearCrossingCost = 400;

    private const double NearbyCost = 30;

    private const double MixedNearbyCost = 20;

    private const double CollinearGap = 12;

    private const double CollinearCost = 400;

    private const double ArrowMargin = 5;

    private const double ArrowAreaDepth = GraphConnection.ArrowLength + ArrowMargin;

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

    private IReadOnlyList<GraphNode> Nodes { get; } = nodes;

    private Dictionary<long, GraphNode> NodesById { get; } = nodes.ToDictionary(n => n.Id);

    private GraphFlow Flow { get; } = flow ?? GraphFlow.Empty;

    private Dictionary<long, GraphArea> ContainerAreas { get; } =
        containers.ToDictionary(g => g.Key, g => GetInflated(GetBounds(g.Value), ContainerClearance));

    private Dictionary<long, GraphArea> InnerAreas { get; } =
        containers.ToDictionary(g => g.Key,
                                g => new GraphArea(RoundUp(g.Value.X + InnerMargin),
                                                   RoundUp(g.Value.Y + InnerMargin),
                                                   RoundDown(g.Value.X + g.Value.Width - InnerMargin),
                                                   RoundDown(g.Value.Y + g.Value.Height - InnerMargin)));

    private Dictionary<long, long> EnclosingContainers { get; } = GetEnclosingContainers(nodes, containers);

    private Dictionary<long, long> Partners { get; } = GetPartners(splits ?? []);

    private Dictionary<long, GraphArea> HeaderAreas { get; } =
        containers.Where(c => c.Value.HasHeader).ToDictionary(c => c.Key, c => GetInflated(GetHeaderArea(c.Value), Clearance));

    private List<GraphArea> LabelAreas { get; } = [];

    private GraphSearchBuffer Buffer { get; } = buffer ?? new();

    private List<GraphArea> ClearAreas { get; } = [];

    private List<GraphArea> ArrowAreas { get; } = [];

    private List<RoutedLine> HorizontalLines { get; } = [];

    private List<RoutedLine> VerticalLines { get; } = [];

    private double ParallelRange => Flow.HasData ? 2 * LaneGap : LaneGap;

    private Dictionary<(long Node, Side Side), List<double>> Slots { get; } = [];

    private List<GraphConnection> Added { get; } = [];

    private HashSet<GraphConnection> RoutedLinks { get; } = [];

    private Dictionary<long, List<double>> Junctions { get; } = [];

    private bool IsJunctionsValid { get; set; }

    private List<(double X, double Y)> Terminals { get; } = [];

    private bool IsTerminalsValid { get; set; }

    private bool IsSpacingEnforced { get; } = isSpacingEnforced;

    private double? SideClearance { get; } = sideClearance;

    public void Add(GraphConnection connection, bool isLink)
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

        IsJunctionsValid = false;

        IsTerminalsValid = false;

        Reserve(connection);

        AddArrowAreas(connection);
    }

    public void Remove(GraphConnection connection)
    {
        if (!Added.Remove(connection))
        {
            return;
        }

        RoutedLinks.Remove(connection);

        HorizontalLines.RemoveAll(r => ReferenceEquals(r.Connection, connection));

        VerticalLines.RemoveAll(r => ReferenceEquals(r.Connection, connection));

        IsJunctionsValid = false;

        IsTerminalsValid = false;

        foreach (var slots in Slots.Values)
        {
            slots.Clear();
        }

        ArrowAreas.Clear();

        foreach (var added in Added)
        {
            Reserve(added);

            AddArrowAreas(added);
        }
    }

    public void AddLabel(GraphLabel label) => LabelAreas.Add(GetArea(label));

    public void RemoveLabel(GraphLabel label) => LabelAreas.Remove(GetArea(label));

    public (int Crossings, double Cost) GetCost(GraphConnection connection, IReadOnlyList<GraphLine> lines)
        => GetCost(new LinkKey(connection), lines);

    public bool IsClear(GraphConnection connection, IEnumerable<GraphLine> lines, bool isKeptInside = true)
        => IsClear(connection, lines, true, isKeptInside);

    public bool IsClearAcrossContainers(GraphConnection connection, IEnumerable<GraphLine> lines, bool isKeptInside = true)
        => IsClear(connection, lines, false, isKeptInside);

    public bool IsInside(GraphConnection connection)
    {
        if (!NodesById.TryGetValue(connection.Source, out var source)
            || !NodesById.TryGetValue(connection.Target, out var target)
            || GetInner(source, target) is not { } inner)
        {
            return false;
        }

        foreach (var line in connection.Lines)
        {
            if (!inner.Covers(line.X1, line.Y1, line.X2, line.Y2))
            {
                return false;
            }
        }

        return true;
    }

    public bool IsNearJunction(GraphConnection connection, IReadOnlyList<GraphLine> lines)
    {
        var junctions = GetJunctions();

        var terminals = GetTerminals();

        Span<(double X, double Y)> own = stackalloc (double X, double Y)[2];

        if (connection.Lines.Count > 0)
        {
            own[0] = (connection.Lines[0].X1, connection.Lines[0].Y1);

            own[1] = (connection.Lines[^1].X2, connection.Lines[^1].Y2);
        }
        else
        {
            own = own[..0];
        }

        var lead = Math.Max(ArrowLead, SideClearance ?? 0);

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];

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

                if (isCrossing
                    && (isHorizontal
                            ? IsNearJunction(junctions, lines, terminals, own, lead, position, at)
                            : IsNearJunction(junctions, lines, terminals, own, lead, at, position)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsNearJunction(Dictionary<long, List<double>> junctions,
                                       IReadOnlyList<GraphLine> lines,
                                       List<(double X, double Y)> terminals,
                                       ReadOnlySpan<(double X, double Y)> own,
                                       double lead,
                                       double x,
                                       double y)
    {
        if (junctions.TryGetValue(GetKey(y), out var xs) && HasNear(xs, x, Lead))
        {
            return true;
        }

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];

            if ((Math.Abs(line.Y1 - y) < Tolerance && Math.Abs(line.X1 - x) < Lead)
                || (Math.Abs(line.Y2 - y) < Tolerance && Math.Abs(line.X2 - x) < Lead))
            {
                return true;
            }
        }

        return IsNearTerminal(CollectionsMarshal.AsSpan(terminals), x, y, lead) || IsNearTerminal(own, x, y, lead);
    }

    public GraphRoute? Route(GraphLink link,
                             GraphNode source,
                             GraphNode target,
                             bool isRightExitOnly = false,
                             bool isRightEntryOnly = false,
                             bool isRerouting = false,
                             bool isLeftExitOnly = false)
    {
        var sides = new RouteSides(isRightExitOnly, isRightEntryOnly, isLeftExitOnly);

        return FindRoute(link, source, target, sides, isRerouting, link.IsDotted, Flow.HasData)
               ?? (link.IsDotted ? FindRoute(link, source, target, sides, isRerouting, false, Flow.HasData) : null)
               ?? (Flow.HasData ? FindRoute(link, source, target, sides, isRerouting, false, false) : null);
    }

    private GraphRoute? FindRoute(GraphLink link,
                                  GraphNode source,
                                  GraphNode target,
                                  RouteSides routeSides,
                                  bool isRerouting,
                                  bool isFillRouting,
                                  bool isArrow)
    {
        var (isRightExitOnly, isRightEntryOnly, isLeftExitOnly) = routeSides;

        if (ReferenceEquals(source, target))
        {
            return null;
        }

        var key = new LinkKey(link);

        var (row, targetRow) = (link.Row, link.TargetRow);

        var isRightOnly = !isLeftExitOnly && (link.IsDotted || isRightExitOnly);

        var isRightExit = isRightOnly && !(isFillRouting && row >= 0 && !(isRightExitOnly && source.Rows.ElementAtOrDefault(row).IsRight));

        var isHeaderEntry = isFillRouting && !target.IsPinned;

        var exits = GetExits(source, row, isRightExit, GetOuter(source, target), isArrow, isFillRouting, isLeftExitOnly);

        var entries = GetEntries(target, targetRow, isRightEntryOnly, GetOuter(target, source), isArrow, isHeaderEntry);

        var panels = GetObstacles(source, target);

        AddArrowAreas(panels, exits);

        AddArrowAreas(panels, entries);

        var merges = Buffer.Merges;

        merges.Clear();

        AddMerges(merges, HorizontalLines, key, link.IsDotted, isRightEntryOnly, target);

        AddMerges(merges, VerticalLines, key, link.IsDotted, isRightEntryOnly, target);

        var branches = Buffer.Branches;

        branches.Clear();

        AddBranches(branches, HorizontalLines, key, link.IsDotted);

        AddBranches(branches, VerticalLines, key, link.IsDotted);

        var attempts = isRerouting ? RerouteAttempts : Attempts;

        var inside = GetInner(source, target) is { } inner
            ? RouteIn(key, source, target, exits, entries, merges, branches, panels, attempts, inner)
            : null;

        Found? outside = null;

        if (inside is null)
        {
            outside = RouteIn(key, source, target, exits, entries, merges, branches, panels, attempts, null);
        }
        else if ((isRightOnly || isLeftExitOnly)
                 && inside.Lines.Count > SimpleLineCount
                 && GetContainer(source) is { } container
                 && ContainerAreas.TryGetValue(container, out var outer))
        {
            var outerExits = GetExits(source, row, isRightExit, outer, isArrow, isFillRouting, isLeftExitOnly);

            var outerEntries = GetEntries(target, targetRow, isRightEntryOnly, outer, isArrow, isHeaderEntry);

            var obstacles = GetObstacles(source, target);

            obstacles.Add(outer);

            AddArrowAreas(obstacles, outerExits);

            AddArrowAreas(obstacles, outerEntries);

            outside = RouteIn(key, source, target, outerExits, outerEntries, merges, branches, obstacles, attempts, null);
        }

        if ((inside is null || (outside is not null && IsSimpler(key, outside, inside)) ? outside : inside) is not { } found)
        {
            return null;
        }

        return new GraphRoute(found.Lines, [.. found.StartPath, .. found.Lines, .. found.EndPath], found.StartPath.Count);
    }

    private static void AddMerges(List<RoutedLine> merges,
                                  List<RoutedLine> lines,
                                  in LinkKey key,
                                  bool isDotted,
                                  bool isRightEntryOnly,
                                  GraphNode target)
    {
        foreach (var routed in lines)
        {
            if (IsOwn(routed, key)
                && routed.Connection.IsDotted == isDotted
                && (!isRightEntryOnly || (!routed.IsLink && key.TargetRow < 0) || IsEnteringRight(routed.Connection, target)))
            {
                merges.Add(routed);
            }
        }
    }

    private static void AddBranches(List<RoutedLine> branches, List<RoutedLine> lines, in LinkKey key, bool isDotted)
    {
        foreach (var routed in lines)
        {
            if (IsBranch(routed, key) && routed.Connection.IsDotted == isDotted)
            {
                branches.Add(routed);
            }
        }
    }

    private static void AddArrowAreas(List<GraphArea> areas, List<Candidate> candidates)
    {
        foreach (var candidate in candidates)
        {
            if (candidate.IsArrow)
            {
                areas.Add(GetArrowArea(candidate));
            }
        }
    }

    private static bool IsEnteringRight(GraphConnection connection, GraphNode target)
        => connection.Lines[^1].X2 >= target.X + target.Width - Tolerance;

    private (int Crossings, double Cost) GetCost(in LinkKey link, IReadOnlyList<GraphLine> lines)
    {
        var crossings = 0;

        var cost = Math.Max(0, lines.Count - 1) * BendCost;

        Span<(double X, double Y)> terminals = stackalloc (double X, double Y)[2];

        terminals = terminals[..GetTerminals(link, lines, terminals)];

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
                           GraphNode source,
                           GraphNode target,
                           List<Candidate> exits,
                           List<Candidate> entries,
                           List<RoutedLine> merges,
                           List<RoutedLine> branches,
                           List<GraphArea> panels,
                           Attempt[] attempts,
                           GraphArea? inner)
    {
        foreach (var attempt in attempts)
        {
            var region = attempt.Margin is { } margin
                ? new GraphArea(Math.Max(0, Math.Min(source.X, target.X) - margin),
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
                    var before = GetCost(link, route.GetPath(Buffer.CostLines, route.Lines));

                    var after = GetCost(link, route.GetPath(Buffer.CostLines, straight));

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
        if (IsJunctionsValid)
        {
            return Junctions;
        }

        foreach (var xs in Junctions.Values)
        {
            xs.Clear();
        }

        AddJunctions(HorizontalLines);

        AddJunctions(VerticalLines);

        IsJunctionsValid = true;

        return Junctions;
    }

    private void AddJunctions(List<RoutedLine> lines)
    {
        foreach (var routed in lines)
        {
            AddJunction(routed.Line.X1, routed.Line.Y1);

            AddJunction(routed.Line.X2, routed.Line.Y2);
        }
    }

    private void AddJunction(double x, double y)
    {
        if (!Junctions.TryGetValue(GetKey(y), out var xs))
        {
            xs = [];

            Junctions[GetKey(y)] = xs;
        }

        xs.Add(x);
    }

    private List<(double X, double Y)> GetTerminals()
    {
        if (IsTerminalsValid)
        {
            return Terminals;
        }

        Terminals.Clear();

        foreach (var connection in Added)
        {
            Terminals.Add((connection.Lines[0].X1, connection.Lines[0].Y1));

            Terminals.Add((connection.Lines[^1].X2, connection.Lines[^1].Y2));
        }

        IsTerminalsValid = true;

        return Terminals;
    }

    private int GetTerminals(in LinkKey link, IReadOnlyList<GraphLine> lines, Span<(double X, double Y)> terminals)
    {
        if (lines.Count == 0)
        {
            return 0;
        }

        var (first, last) = (lines[0], lines[^1]);

        var isFromNode = NodesById.TryGetValue(link.Source, out var source) && GetSide(source, first.X1, first.Y1) is not null;

        var isToNode = NodesById.TryGetValue(link.Target, out var target) && GetSide(target, last.X2, last.Y2) is not null;

        var count = 0;

        if (isFromNode)
        {
            terminals[count++] = (first.X1, first.Y1);
        }

        if (isToNode)
        {
            terminals[count++] = (last.X2, last.Y2);
        }

        return count;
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

    private static Dictionary<long, long> GetEnclosingContainers(IReadOnlyList<GraphNode> nodes,
                                                                 IReadOnlyDictionary<long, GraphContainer> containers)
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

    private long? GetContainer(GraphNode node)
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

    internal bool IsFanClear(GraphConnection connection)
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

            var areas = exit.HasValue || entry.HasValue ? [.. obstacles.Where(a => a != exit && a != entry)] : obstacles;

            if (!IsClear(key, (line.X1, line.Y1), (line.X2, line.Y2), source, target, areas)
                || (inner is { } area && !area.Covers(line.X1, line.Y1, line.X2, line.Y2)))
            {
                return false;
            }
        }

        return true;
    }

    internal static GraphArea GetHeaderArea(GraphContainer container)
        => GraphArea.FromSize(container.X, container.HeaderTop, container.HeaderRight - container.X, container.HeaderHeight);

    internal bool CrossesHeader(GraphLine line)
        => !IsHorizontal(line) && HeaderAreas.Values.Any(a => a.Intersects(GetBounds(line)));

    private bool IsPartner(long container, long? other)
        => other is { } id && Partners.TryGetValue(id, out var partner) && partner == container;

    private bool IsSameArea(long container, long? other) => container == other || IsPartner(container, other);

    private GraphArea? GetInner(GraphNode source, GraphNode target)
    {
        if (GetContainer(source) is not { } container
            || !IsSameArea(container, GetContainer(target))
            || !InnerAreas.TryGetValue(container, out var area))
        {
            return null;
        }

        return GetContainer(target) is { } other && other != container && InnerAreas.TryGetValue(other, out var partner)
            ? new GraphArea(Math.Min(area.Left, partner.Left),
                            Math.Min(area.Top, partner.Top),
                            Math.Max(area.Right, partner.Right),
                            Math.Max(area.Bottom, partner.Bottom))
            : area;
    }

    private List<GraphArea> GetObstacles(GraphNode source, GraphNode target)
    {
        var obstacles = new List<GraphArea>();

        AddObstacles(obstacles, source, target);

        return obstacles;
    }

    private void AddObstacles(List<GraphArea> obstacles, GraphNode source, GraphNode target)
    {
        var (from, to) = (GetContainer(source), GetContainer(target));

        foreach (var (id, area) in ContainerAreas)
        {
            if ((id != from || id != to) && !IsPartner(id, from) && !IsPartner(id, to))
            {
                obstacles.Add(area);
            }
        }

        obstacles.AddRange(HeaderAreas.Values);

        obstacles.AddRange(LabelAreas);

        obstacles.AddRange(ArrowAreas);
    }

    private GraphArrow GetArrow(long source, long target, long? from, long? to)
        => Flow.IsData(source, target) ? Flow.GetArrow(source, target, from, to) : GraphArrow.None;

    private void AddArrowAreas(GraphConnection connection)
    {
        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        var isEveryEnd = Flow.HasData && RoutedLinks.Contains(connection);

        var arrow = GetArrow(connection.Source, connection.Target, connection.From, connection.To);

        if (isEveryEnd || arrow == GraphArrow.Target)
        {
            ArrowAreas.Add(GetArrowArea(last.X2, last.Y2, last.X1, last.Y1));
        }

        if (isEveryEnd || arrow == GraphArrow.Source)
        {
            ArrowAreas.Add(GetArrowArea(first.X1, first.Y1, first.X2, first.Y2));
        }
    }

    private static GraphArea GetArrowArea(Candidate candidate)
        => GetArrowArea(candidate.EdgeX, candidate.EdgeY, candidate.OutsideX, candidate.OutsideY);

    private static GraphArea GetArrowArea(double x, double y, double towardX, double towardY)
    {
        var (dx, dy) = (Math.Sign(towardX - x), Math.Sign(towardY - y));

        var (endX, endY) = (x + dx * ArrowAreaDepth, y + dy * ArrowAreaDepth);

        var (spreadX, spreadY) = (dx == 0 ? ArrowAreaHalfWidth : 0, dy == 0 ? ArrowAreaHalfWidth : 0);

        return new(RoundDown(Math.Min(x, endX) - spreadX),
                   RoundDown(Math.Min(y, endY) - spreadY),
                   RoundUp(Math.Max(x, endX) + spreadX),
                   RoundUp(Math.Max(y, endY) + spreadY));
    }

    private bool IsArrowClear(GraphArea area)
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

    private static GraphArea GetArea(GraphLabel label) => GetInflated(GetBounds(label), Clearance);

    private void Reserve(GraphConnection connection)
    {
        var (first, last) = (connection.Lines[0], connection.Lines[^1]);

        Reserve(connection.Source, first.X1, first.Y1);

        Reserve(connection.Target, last.X2, last.Y2);
    }

    private static bool IsNearExit(RoutedLine routed, double x, double y)
    {
        var (first, last) = (routed.Connection.Lines[0], routed.Connection.Lines[^1]);

        var distance = Math.Abs(x - first.X1) + Math.Abs(y - first.Y1);

        return Math.Abs(y - first.Y1) <= 2 * GraphNode.RowHeight
               && (routed.Connection.TargetRow < 0 || distance <= StalkLength)
               && distance < Math.Abs(x - last.X2) + Math.Abs(y - last.Y2);
    }

    private static double Round(double value) => Math.Round(value * 2) / 2;

    private static double RoundDown(double value) => Math.Floor(value * 2) / 2;

    private static double RoundUp(double value) => Math.Ceiling(value * 2) / 2;

    private static GraphArea Inflate(GraphNode node)
        => GetInflated(GetBounds(node), (node.Container ?? node.Panel) is null ? Clearance : ContainedClearance);

    private GraphArea GetPassingArea(GraphNode node)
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

    private static GraphArea GetInflated(GraphArea area, double margin)
        => new(RoundDown(area.Left - margin), RoundDown(area.Top - margin), RoundUp(area.Right + margin), RoundUp(area.Bottom + margin));

    private static double GetRowMiddle(GraphNode node, int row) => node.Y + GraphGeometry.GetRowMiddle(node, row);

    public static double GetPort(int index) => index == 0 ? 0 : (index % 2 == 1 ? -1 : 1) * ((index + 1) / 2) * PortGap;

    private static Side? GetSide(GraphNode node, double x, double y)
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

        if (!HasNear(slots, position, Tolerance))
        {
            slots.Add(position);
        }
    }

    private static bool HasNear(List<double>? values, double position, double distance)
    {
        if (values is null)
        {
            return false;
        }

        foreach (var value in values)
        {
            if (Math.Abs(value - position) < distance)
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerable<double> GetFreePorts(GraphNode node, Side side, double middle, double limit)
    {
        var slots = Slots.GetValueOrDefault((node.Id, side));

        for (var index = 0; Math.Abs(GetPort(index)) <= limit; index++)
        {
            var position = middle + GetPort(index);

            if (!HasNear(slots, position, PortGap - Tolerance))
            {
                yield return position;
            }
        }
    }

    private Candidate? GetFirstCandidate(GraphNode node,
                                         Side side,
                                         double middle,
                                         double limit,
                                         GraphArea? outer,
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

    private IEnumerable<double> GetFreeEitherSide(GraphNode node, Side side, double middle, double limit)
    {
        var slots = Slots.GetValueOrDefault((node.Id, side));

        int[] directions = [-1, 1];

        foreach (var direction in directions)
        {
            for (var offset = 0d; offset <= limit; offset += PortGap)
            {
                var position = middle + direction * offset;

                if (!HasNear(slots, position, PortGap - Tolerance))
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

    private List<Candidate> GetExits(GraphNode source,
                                     int row,
                                     bool isRightOnly,
                                     GraphArea? outer,
                                     bool isArrow,
                                     bool isBottomExit = false,
                                     bool isLeftOnly = false)
    {
        if (isBottomExit && row < 0 && GetVerticalCandidates(source, row, [Side.Bottom], outer, isArrow) is { Count: > 0 } bottom)
        {
            return bottom;
        }

        ReadOnlySpan<Side> sides = isLeftOnly ? [Side.Left] : isRightOnly ? [Side.Right] : [Side.Right, Side.Left];

        ReadOnlySpan<Side> verticals = row < 0 && !isRightOnly && !isLeftOnly ? [Side.Top, Side.Bottom] : [];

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

        if (isLeftOnly && GetFirstCandidate(source, Side.Right, GetRowMiddle(source, row), limit, outer, 0) is { } right)
        {
            exits.Add(right);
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

    private List<Candidate> GetEntries(GraphNode target,
                                       int row,
                                       bool isRightOnly,
                                       GraphArea? outer,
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

    private void AddEntries(GraphNode target, int row, ReadOnlySpan<Side> sides, GraphArea? outer, List<Candidate> entries)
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

    private List<Candidate> GetVerticalCandidates(GraphNode node,
                                                  int row,
                                                  ReadOnlySpan<Side> verticals,
                                                  GraphArea? outer,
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

    private List<Candidate> GetArrowCandidates(GraphNode node,
                                               int row,
                                               ReadOnlySpan<Side> sides,
                                               ReadOnlySpan<Side> verticals,
                                               GraphArea? outer,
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

    private static double GetPortLimit(int row) => (row >= 0 ? GraphNode.RowHeight : GraphNode.HeaderHeight) / 2 - 1;

    private void AddVerticalCandidates(GraphNode node,
                                       List<Candidate> candidates,
                                       ReadOnlySpan<Side> verticals,
                                       GraphArea? outer,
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

    private GraphArea? GetOuter(GraphNode node, GraphNode other)
        => GetContainer(node) is { } container
           && !IsSameArea(container, GetContainer(other))
           && ContainerAreas.TryGetValue(container, out var area)
            ? area
            : null;

    private Candidate? GetClearCandidate(GraphNode node,
                                         Side side,
                                         double position,
                                         GraphArea? outer,
                                         double depth,
                                         bool isZoned = false)
        => GetCandidate(node, side, position, outer, depth) is { } candidate
           && !ArrowAreas.Exists(a => a.Intersects(GetStub(candidate)))
           && (!isZoned || IsArrowClear(GetArrowArea(candidate)))
            ? candidate
            : null;

    private Candidate? GetCandidate(GraphNode node, Side side, double position, GraphArea? outer, double depth = 0)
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

    private static GraphArea GetStub(Candidate candidate)
        => GetBounds(candidate.EdgeX, candidate.EdgeY, candidate.OutsideX, candidate.OutsideY);

    private static bool IsCrossing(GraphNode node, Candidate candidate, bool isBeside)
        => GetStub(candidate).Intersects(isBeside ? Inflate(node) : GetBounds(node));

    private GraphArea GetScene()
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

    private List<GraphLine> Straighten(LinkKey link,
                                       List<GraphLine> lines,
                                       GraphNode source,
                                       GraphNode target,
                                       List<GraphArea> areas)
    {
        if (lines.Count < 3)
        {
            return lines;
        }

        var points = Buffer.StraightPoints;

        points.Clear();

        points.Add((lines[0].X1, lines[0].Y1));

        foreach (var line in lines)
        {
            points.Add((line.X2, line.Y2));
        }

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

        if (points.Count == count)
        {
            return lines;
        }

        var straight = new List<GraphLine>(points.Count - 1);

        for (var index = 1; index < points.Count; index++)
        {
            straight.Add(new GraphLine(points[index - 1].X, points[index - 1].Y, points[index].X, points[index].Y));
        }

        return straight;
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

    private bool IsClear(GraphConnection connection, IEnumerable<GraphLine> lines, bool isContained, bool isKeptInside)
    {
        if (!NodesById.TryGetValue(connection.Source, out var source) || !NodesById.TryGetValue(connection.Target, out var target))
        {
            return false;
        }

        var link = new LinkKey(connection);

        var areas = ClearAreas;

        areas.Clear();

        if (isContained)
        {
            AddObstacles(areas, source, target);
        }
        else
        {
            areas.AddRange(HeaderAreas.Values);

            areas.AddRange(LabelAreas);

            areas.AddRange(ArrowAreas);
        }

        var inner = isKeptInside ? GetInner(source, target) : null;

        if (lines is List<GraphLine> list)
        {
            foreach (var line in list)
            {
                if (!IsClear(link, line, source, target, areas, inner))
                {
                    return false;
                }
            }

            return true;
        }

        foreach (var line in lines)
        {
            if (!IsClear(link, line, source, target, areas, inner))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsClear(LinkKey link, GraphLine line, GraphNode source, GraphNode target, List<GraphArea> areas, GraphArea? inner)
        => IsClear(link, (line.X1, line.Y1), (line.X2, line.Y2), source, target, areas)
           && (inner is not { } area || area.Covers(line.X1, line.Y1, line.X2, line.Y2));

    private bool IsClear(LinkKey link,
                         (double X, double Y) from,
                         (double X, double Y) to,
                         GraphNode source,
                         GraphNode target,
                         List<GraphArea> areas)
    {
        var span = GetBounds(from.X, from.Y, to.X, to.Y);

        for (var index = 0; index < Nodes.Count; index++)
        {
            var node = Nodes[index];

            if ((ReferenceEquals(node, source) || ReferenceEquals(node, target) ? GetBounds(node) : GetPassingArea(node)).Intersects(span))
            {
                return false;
            }
        }

        foreach (var area in areas)
        {
            if (area.Intersects(span))
            {
                return false;
            }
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
        => GetPenalty(link,
                      Flow.IsData(link.Source, link.Target),
                      crossingCost,
                      x1,
                      y1,
                      x2,
                      y2,
                      isTurning,
                      terminals,
                      (-1, -1),
                      out crossings,
                      out _,
                      isEnforced);

    private double GetPenalty(in LinkKey link,
                              bool isData,
                              double crossingCost,
                              double x1,
                              double y1,
                              double x2,
                              double y2,
                              bool isTurning,
                              ReadOnlySpan<(double X, double Y)> terminals,
                              (int Parallel, int Across) starts,
                              out int crossings,
                              out bool isTurnSensitive,
                              bool isEnforced)
    {
        crossings = 0;

        isTurnSensitive = false;

        var isHorizontal = Math.Abs(y1 - y2) < Tolerance;

        var (low, high) = isHorizontal ? GetSpan(x1, x2) : GetSpan(y1, y2);

        var at = isHorizontal ? y1 : x1;

        var from = isHorizontal ? x1 : y1;

        var parallel = CollectionsMarshal.AsSpan(isHorizontal ? HorizontalLines : VerticalLines);

        var penalty = 0d;

        var range = ParallelRange;

        var parallelStart = starts.Parallel >= 0 ? starts.Parallel : FindFirst(parallel, at - range, isHorizontal);

        for (var index = parallelStart; index < parallel.Length; index++)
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

            var cost = isOwn ? NearbyCost
                       : distance <= 1 ? OverlapCost
                       : distance < LaneGap ? NearbyCost
                       : IsMixed(routed, isData) ? MixedNearbyCost : 0;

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

        var acrossStart = starts.Across >= 0 ? starts.Across : FindFirst(across, low + Tolerance, !isHorizontal);

        for (var index = acrossStart; index < across.Length; index++)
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

            isTurnSensitive |= Math.Abs(position - from) < Lead;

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

    private bool IsMixed(in RoutedLine routed, bool isData)
        => routed.IsLink && isData != Flow.IsData(routed.Connection.Source, routed.Connection.Target);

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

        for (var index = FindFirst(verticals, Math.Max(low, start + GraphHop.Radius), false); index < verticals.Length; index++)
        {
            ref readonly var vertical = ref verticals[index];

            if (vertical.Line.X1 >= Math.Min(high, end - GraphHop.Radius))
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

    internal enum Side
    {
        Left,
        Right,
        Top,
        Bottom
    }

    internal enum PortJoin
    {
        None,
        Merge,
        Split,
        Corner
    }

    private readonly record struct LinkKey(long Source, int Row, long Target, int TargetRow, long? From, long? To)
    {
        public LinkKey(GraphLink link) : this(link.Source, link.Row, link.Target, link.TargetRow, link.From, link.To)
        {
        }

        public LinkKey(GraphConnection connection)
            : this(connection.Source, connection.Row, connection.Target, connection.TargetRow, connection.From, connection.To)
        {
        }
    }

    private readonly record struct Attempt(double? Margin,
                                           double AttemptCrossingCost,
                                           int AttemptMaximumExpansions,
                                           double AttemptEstimateWeight,
                                           bool IsEnforced);

    internal readonly record struct RoutedLine(GraphLine Line, GraphConnection Connection, int Index, bool IsLink);

    private readonly record struct Candidate(Side Side, double EdgeX, double EdgeY, double OutsideX, double OutsideY, bool IsArrow = false);

    private readonly record struct RouteSides(bool IsRightExitOnly, bool IsRightEntryOnly, bool IsLeftExitOnly);

    internal readonly record struct Port(int Column,
                                         int Row,
                                         int Direction,
                                         double EdgeX,
                                         double EdgeY,
                                         Side? PortSide,
                                         int Joined = -1,
                                         PortJoin Join = PortJoin.None);

    private sealed record Found(List<GraphLine> Lines, List<GraphLine> StartPath, List<GraphLine> EndPath)
    {
        public List<GraphLine> GetPath(List<GraphLine> path, List<GraphLine> lines)
        {
            path.Clear();

            path.AddRange(StartPath);

            path.AddRange(lines);

            path.AddRange(EndPath);

            return path;
        }
    }

    private sealed class Grid
    {
        public Grid(GraphRouter router,
                    LinkKey link,
                    Attempt attempt,
                    GraphArea region,
                    List<Candidate> exits,
                    List<Candidate> entries,
                    List<RoutedLine> merges,
                    List<RoutedLine> branches,
                    List<GraphArea> panels)
        {
            Router = router;

            Link = link;

            Attempt = attempt;

            Merges = merges;

            Obstacles = router.Buffer.Obstacles;

            Obstacles.Clear();

            foreach (var node in router.Nodes)
            {
                var area = attempt.IsEnforced && node.Id != link.Source && node.Id != link.Target
                    ? router.GetPassingArea(node)
                    : Inflate(node);

                if (region.Intersects(area))
                {
                    Obstacles.Add(area);
                }
            }

            foreach (var panel in panels)
            {
                if (region.Intersects(panel))
                {
                    Obstacles.Add(panel);
                }
            }

            Starts = router.Buffer.Starts;

            Starts.Clear();

            Ends = router.Buffer.Ends;

            Ends.Clear();

            Joins = router.Buffer.Joins;

            Joins.Clear();

            Terminals = router.Buffer.Terminals;

            Terminals.Clear();

            EndCells = router.Buffer.EndCells;

            EndCells.Clear();

            var xs = router.Buffer.Columns;

            xs.Clear();

            xs.Add(region.Left);

            xs.Add(region.Right);

            var ys = router.Buffer.Rows;

            ys.Clear();

            ys.Add(region.Top);

            ys.Add(region.Bottom);

            AddCandidates(exits, xs, ys);

            AddCandidates(entries, xs, ys);

            AddLines(merges, xs, ys);

            AddLines(branches, xs, ys);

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

            ValueTracks = new GraphLaneMap();

            if (link.From.HasValue || link.To.HasValue)
            {
                foreach (var routed in router.HorizontalLines.Concat(router.VerticalLines))
                {
                    if (routed.IsLink && GraphLaneMap.IsSameValue(link.From, link.To, routed.Connection)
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

            router.Buffer.HorizontalBlocked = GetCleared(router.Buffer.HorizontalBlocked, Xs.Length * Ys.Length);

            router.Buffer.VerticalBlocked = GetCleared(router.Buffer.VerticalBlocked, Xs.Length * Ys.Length);

            HorizontalBlocked = router.Buffer.HorizontalBlocked;

            VerticalBlocked = router.Buffer.VerticalBlocked;

            IsData = router.Flow.IsData(link.Source, link.Target);

            router.Buffer.RowStarts = GetSized(router.Buffer.RowStarts, Ys.Length);

            router.Buffer.ColumnStarts = GetSized(router.Buffer.ColumnStarts, Xs.Length);

            RowStarts = router.Buffer.RowStarts;

            ColumnStarts = router.Buffer.ColumnStarts;

            SetLineStarts();

            HasValueTracks = !ValueTracks.IsEmpty;

            router.Buffer.RowTracks = GetSized(router.Buffer.RowTracks, Ys.Length);

            router.Buffer.ColumnTracks = GetSized(router.Buffer.ColumnTracks, Xs.Length);

            RowTracks = router.Buffer.RowTracks;

            ColumnTracks = router.Buffer.ColumnTracks;

            if (HasValueTracks)
            {
                SetValueTracks();
            }

            foreach (var obstacle in Obstacles)
            {
                Block(obstacle);
            }

            foreach (var exit in exits)
            {
                if (GetPort(exit) is { } port)
                {
                    Starts.Add(port);
                }
            }

            foreach (var branch in branches)
            {
                AddSplitPorts(branch);
            }

            foreach (var entry in entries)
            {
                if (GetPort(entry) is { } port)
                {
                    Ends.Add(port);
                }
            }

            foreach (var merge in merges)
            {
                AddMergePorts(merge);
            }

            AddTerminals(Starts);

            AddTerminals(Ends);

            for (var index = 0; index < Ends.Count; index++)
            {
                EndCells.TryAdd(GetCell(Ends[index].Column, Ends[index].Row), index);
            }

            EndCellBounds = GetEndCellBounds();

            if (Ends.Count > 0)
            {
                EndBounds = GetEndBounds();
            }
        }

        private GraphRouter Router { get; }

        private GraphLaneMap ValueTracks { get; }

        private LinkKey Link { get; }

        private Attempt Attempt { get; }

        private List<RoutedLine> Merges { get; }

        private List<GraphArea> Obstacles { get; }

        private double[] Xs { get; }

        private double[] Ys { get; }

        private bool[] HorizontalBlocked { get; }

        private bool[] VerticalBlocked { get; }

        private List<Port> Starts { get; }

        private List<Port> Ends { get; }

        private List<RoutedLine> Joins { get; }

        private List<(double X, double Y)> Terminals { get; }

        private Dictionary<int, int> EndCells { get; }

        private GraphArea EndBounds { get; }

        private (int Left, int Top, int Right, int Bottom) EndCellBounds { get; }

        private bool IsData { get; }

        private bool HasValueTracks { get; }

        private (int Parallel, int Across)[] RowStarts { get; }

        private (int Parallel, int Across)[] ColumnStarts { get; }

        private List<(double Low, double High)>?[] RowTracks { get; }

        private List<(double Low, double High)>?[] ColumnTracks { get; }

        public Found? Search()
        {
            if (Starts.Count == 0 || Ends.Count == 0)
            {
                return null;
            }

            var states = Router.Buffer.States;

            states.Clear();

            var queue = Router.Buffer.Queue;

            queue.Clear();

            Router.Buffer.CellPenalties.Clear();

            Router.Buffer.MovePenalties.Clear();

            for (var index = 0; index < Starts.Count; index++)
            {
                var start = Starts[index];

                var state = GetState(start.Column, start.Row, start.Direction);

                var (x, y) = (Xs[start.Column], Ys[start.Row]);

                var cost = Math.Abs(x - start.EdgeX)
                           + Math.Abs(y - start.EdgeY)
                           + (start.PortSide is null ? 0 : GetPenalty(start.EdgeX, start.EdgeY, x, y, false))
                           + GetPortCost(start);

                ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(states, state, out var exists);

                if (!exists || cost < known.Cost)
                {
                    known = new GraphSearchState(cost, -1, index);

                    queue.Enqueue((state, cost), cost + GetEstimate(start.Column, start.Row));
                }
            }

            var expansions = 0;

            var isEnforced = Router.IsSpacingEnforced && Attempt.IsEnforced;

            while (expansions < Attempt.AttemptMaximumExpansions && queue.TryDequeue(out var entry, out _))
            {
                var (state, cost) = entry;

                if (cost > states[state].Cost)
                {
                    continue;
                }

                expansions++;

                Router.Expansions++;

                var (column, row, direction) = GetParts(state);

                if (IsEndCell(column, row, out var found))
                {
                    return Build(state, states, Ends[found]);
                }

                var slots = GetPenaltySlots(GetCell(column, row));

                for (var move = 0; move < MoveCount; move++)
                {
                    if (GetMove(column, row, move) is not var (nextColumn, nextRow, moveDirection))
                    {
                        continue;
                    }

                    var length = Math.Abs(Xs[nextColumn] - Xs[column]) + Math.Abs(Ys[nextRow] - Ys[row]);

                    var penalty = GetMovePenalty(column, row, nextColumn, nextRow, moveDirection != direction, isEnforced, slots + move);

                    if (double.IsPositiveInfinity(penalty))
                    {
                        continue;
                    }

                    var next = GetState(nextColumn, nextRow, moveDirection);

                    var isEnd = IsEndCell(nextColumn, nextRow, out var end);

                    var isTurnedEnd = isEnd && Ends[end].PortSide is not null && Ends[end].Direction != moveDirection;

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

                    known = new GraphSearchState(nextCost, state, -1);

                    queue.Enqueue((next, nextCost), nextCost + GetEstimate(nextColumn, nextRow));
                }
            }

            return null;
        }

        private static double GetPortCost(in Port port) => port.PortSide is Side.Top or Side.Bottom ? VerticalPortCost : 0;

        private double GetLeadCost(in Port port, int column, int row)
            => port.PortSide is null
                ? 0
                : Math.Abs(Xs[column] - port.EdgeX)
                  + Math.Abs(Ys[row] - port.EdgeY)
                  + GetPenalty(Xs[column], Ys[row], port.EdgeX, port.EdgeY, false);

        private double GetPenalty(double x1, double y1, double x2, double y2, bool isTurning)
            => Router.GetPenalty(Link,
                                 IsData,
                                 Attempt.AttemptCrossingCost,
                                 x1,
                                 y1,
                                 x2,
                                 y2,
                                 isTurning,
                                 CollectionsMarshal.AsSpan(Terminals),
                                 (-1, -1),
                                 out _,
                                 out _,
                                 false)
               + ValueTracks.GetTravelCost(x1, y1, x2, y2);

        private double GetMovePenalty(int column, int row, int nextColumn, int nextRow, bool isTurning, bool isEnforced, int slot)
        {
            var penalties = Router.Buffer.MovePenalties;

            if (!double.IsNaN(penalties[slot]))
            {
                return penalties[slot];
            }

            var isHorizontal = row == nextRow;

            var starts = isHorizontal
                ? (RowStarts[row].Parallel, ColumnStarts[Math.Min(column, nextColumn)].Across)
                : (ColumnStarts[column].Parallel, RowStarts[Math.Min(row, nextRow)].Across);

            var (x1, y1, x2, y2) = (Xs[column], Ys[row], Xs[nextColumn], Ys[nextRow]);

            var penalty = Router.GetPenalty(Link,
                                            IsData,
                                            Attempt.AttemptCrossingCost,
                                            x1,
                                            y1,
                                            x2,
                                            y2,
                                            isTurning,
                                            CollectionsMarshal.AsSpan(Terminals),
                                            starts,
                                            out _,
                                            out var isTurnSensitive,
                                            isEnforced);

            if (HasValueTracks)
            {
                var (low, high) = isHorizontal ? GetSpan(x1, x2) : GetSpan(y1, y2);

                penalty += GraphLaneMap.GetTravelCost(low, high, isHorizontal ? RowTracks[row] : ColumnTracks[column]);
            }

            if (!isTurnSensitive)
            {
                penalties[slot] = penalty;
            }

            return penalty;
        }

        private int GetPenaltySlots(int cell)
        {
            var penalties = Router.Buffer.MovePenalties;

            ref var slots = ref CollectionsMarshal.GetValueRefOrAddDefault(Router.Buffer.CellPenalties, cell, out var exists);

            if (!exists)
            {
                slots = penalties.Count;

                for (var move = 0; move < MoveCount; move++)
                {
                    penalties.Add(double.NaN);
                }
            }

            return slots;
        }

        private bool IsEndCell(int column, int row, out int end)
        {
            var (left, top, right, bottom) = EndCellBounds;

            if (column < left || column > right || row < top || row > bottom)
            {
                end = -1;

                return false;
            }

            return EndCells.TryGetValue(GetCell(column, row), out end);
        }

        private (int Left, int Top, int Right, int Bottom) GetEndCellBounds()
        {
            var (left, top, right, bottom) = (int.MaxValue, int.MaxValue, -1, -1);

            foreach (var end in Ends)
            {
                (left, top) = (Math.Min(left, end.Column), Math.Min(top, end.Row));

                (right, bottom) = (Math.Max(right, end.Column), Math.Max(bottom, end.Row));
            }

            return (left, top, right, bottom);
        }

        private void SetLineStarts()
        {
            var range = Router.ParallelRange;

            var horizontals = CollectionsMarshal.AsSpan(Router.HorizontalLines);

            var verticals = CollectionsMarshal.AsSpan(Router.VerticalLines);

            for (var row = 0; row < Ys.Length; row++)
            {
                RowStarts[row] = (FindFirst(horizontals, Ys[row] - range, true), FindFirst(horizontals, Ys[row] + Tolerance, true));
            }

            for (var column = 0; column < Xs.Length; column++)
            {
                ColumnStarts[column] = (FindFirst(verticals, Xs[column] - range, false),
                                        FindFirst(verticals, Xs[column] + Tolerance, false));
            }
        }

        private void SetValueTracks()
        {
            for (var row = 0; row < Ys.Length; row++)
            {
                RowTracks[row] = ValueTracks.GetRuns(true, Ys[row]);
            }

            for (var column = 0; column < Xs.Length; column++)
            {
                ColumnTracks[column] = ValueTracks.GetRuns(false, Xs[column]);
            }
        }

        private static double[] GetCoordinates(List<double> values, double low, double high)
        {
            var count = 0;

            for (var index = 0; index < values.Count; index++)
            {
                var rounded = Round(values[index]);

                if (rounded >= low && rounded <= high)
                {
                    values[count++] = rounded;
                }
            }

            values.RemoveRange(count, values.Count - count);

            values.Sort();

            var distinct = 0;

            for (var index = 0; index < values.Count; index++)
            {
                if (distinct == 0 || values[index] - values[distinct - 1] > Tolerance / 2)
                {
                    values[distinct++] = values[index];
                }
            }

            values.RemoveRange(distinct, values.Count - distinct);

            return [.. values];
        }

        private List<GraphLine> GetPath(in Port port)
        {
            var path = new List<GraphLine>();

            if (port.Joined < 0)
            {
                return path;
            }

            var routed = Joins[port.Joined];

            var lines = routed.Connection.Lines;

            var (first, last) = port.Join switch
            {
                PortJoin.Merge => (routed.Index + 1, lines.Count),
                PortJoin.Split => (0, Math.Min(routed.Index, lines.Count)),
                _ => (0, Math.Min(routed.Index + 1, lines.Count))
            };

            if (port.Join == PortJoin.Merge)
            {
                AddLength(path, routed.Line with { X1 = port.EdgeX, Y1 = port.EdgeY });
            }

            for (var index = first; index < last; index++)
            {
                AddLength(path, lines[index]);
            }

            if (port.Join == PortJoin.Split)
            {
                AddLength(path, routed.Line with { X2 = port.EdgeX, Y2 = port.EdgeY });
            }

            return path;
        }

        private static void AddLength(List<GraphLine> path, GraphLine line)
        {
            if (GetLength(line) > Tolerance)
            {
                path.Add(line);
            }
        }

        private void Block(GraphArea obstacle)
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

            if (column < 0 || row < 0 || IsInObstacle(column, row))
            {
                return null;
            }

            var direction = candidate.Side is Side.Left or Side.Right ? Horizontal : Vertical;

            return new Port(column, row, direction, candidate.EdgeX, candidate.EdgeY, candidate.Side);
        }

        private void AddMergePorts(RoutedLine routed)
        {
            var joined = Joins.Count;

            Joins.Add(routed);

            foreach (var (column, row) in GetPoints(routed, out var isHorizontal))
            {
                var (x, y) = (Xs[column], Ys[row]);

                if (IsNearNode(routed, x, y)
                    || Router.IsCovered(Link, x, y, isHorizontal, false)
                    || (routed.Connection.Source != Link.Source && IsNearExit(routed, x, y)))
                {
                    continue;
                }

                Ends.Add(new Port(column, row, isHorizontal ? Vertical : Horizontal, x, y, null, joined, PortJoin.Merge));
            }
        }

        private void AddSplitPorts(RoutedLine routed)
        {
            var joined = Joins.Count;

            Joins.Add(routed);

            var end = routed.Connection.Lines[^1];

            var isSharedArrival = Link.Row >= 0
                                  && Router.GetArrow(Link.Source, Link.Target, Link.From, Link.To) == GraphArrow.Source
                                  && Router.GetArrow(routed.Connection.Source, routed.Connection.Target,
                                                     routed.Connection.From, routed.Connection.To) == GraphArrow.Source;

            var isShortStalk = routed.Connection.Target != Link.Target && !isSharedArrival;

            var travelled = 0d;

            for (var index = 0; index < routed.Index && index < routed.Connection.Lines.Count; index++)
            {
                travelled += GetLength(routed.Connection.Lines[index]);
            }

            if (isShortStalk && travelled > StalkLength)
            {
                return;
            }

            foreach (var (column, row) in GetPoints(routed, out var isHorizontal))
            {
                var (x, y) = (Xs[column], Ys[row]);

                if ((isShortStalk && travelled + Math.Abs(x - routed.Line.X1) + Math.Abs(y - routed.Line.Y1) > StalkLength)
                    || Math.Abs(x - end.X2) + Math.Abs(y - end.Y2) <= KeepOut
                    || Router.IsCovered(Link, x, y, isHorizontal, true)
                    || Router.IsNearCrossing(routed, x, y, Merges))
                {
                    continue;
                }

                Starts.Add(new Port(column, row, isHorizontal ? Vertical : Horizontal, x, y, null, joined, PortJoin.Split));
            }

            if (GetCornerPort(routed, joined) is { } corner && (!isShortStalk || travelled + GetLength(routed.Line) <= StalkLength))
            {
                Starts.Add(corner);
            }
        }

        private Port? GetCornerPort(RoutedLine routed, int joined)
        {
            var line = routed.Line;

            if (routed.Index != routed.Connection.Lines.Count - 2)
            {
                return null;
            }

            var (column, row) = (FindNearest(Xs, line.X2), FindNearest(Ys, line.Y2));

            if (column < 0 || row < 0 || IsInObstacle(column, row))
            {
                return null;
            }

            return new Port(column, row, IsHorizontal(line) ? Horizontal : Vertical, Xs[column], Ys[row], null, joined, PortJoin.Corner);
        }

        private List<(int Column, int Row)> GetPoints(RoutedLine routed, out bool isHorizontal)
        {
            var points = Router.Buffer.Points;

            points.Clear();

            var line = routed.Line;

            isHorizontal = IsHorizontal(line);

            var values = isHorizontal ? Xs : Ys;

            var (low, high) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var fixedIndex = isHorizontal ? FindNearest(Ys, line.Y1) : FindNearest(Xs, line.X1);

            if (fixedIndex < 0)
            {
                return points;
            }

            for (var index = FindAbove(values, low - Tolerance); index < values.Length && values[index] <= high + Tolerance; index++)
            {
                var (column, row) = isHorizontal ? (index, fixedIndex) : (fixedIndex, index);

                if (!IsInObstacle(column, row))
                {
                    points.Add((column, row));
                }
            }

            return points;
        }

        private static void AddCandidates(List<Candidate> candidates, List<double> xs, List<double> ys)
        {
            foreach (var candidate in candidates)
            {
                xs.Add(candidate.OutsideX);

                ys.Add(candidate.OutsideY);
            }
        }

        private static void AddLines(List<RoutedLine> lines, List<double> xs, List<double> ys)
        {
            foreach (var routed in lines)
            {
                xs.Add(routed.Line.X1);

                xs.Add(routed.Line.X2);

                ys.Add(routed.Line.Y1);

                ys.Add(routed.Line.Y2);
            }
        }

        private void AddTerminals(List<Port> ports)
        {
            foreach (var port in ports)
            {
                if (port.PortSide is not null)
                {
                    Terminals.Add((port.EdgeX, port.EdgeY));
                }
            }
        }

        private GraphArea GetEndBounds()
        {
            var (left, top, right, bottom) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);

            foreach (var end in Ends)
            {
                left = Math.Min(left, Xs[end.Column]);

                top = Math.Min(top, Ys[end.Row]);

                right = Math.Max(right, Xs[end.Column]);

                bottom = Math.Max(bottom, Ys[end.Row]);
            }

            return new GraphArea(left, top, right, bottom);
        }

        private static T[] GetSized<T>(T[] buffer, int count) => buffer.Length < count ? new T[Math.Max(count, 2 * buffer.Length)] : buffer;

        private static bool[] GetCleared(bool[] buffer, int count)
        {
            if (buffer.Length < count)
            {
                return new bool[Math.Max(count, 2 * buffer.Length)];
            }

            Array.Clear(buffer, 0, count);

            return buffer;
        }

        private bool IsInObstacle(int column, int row)
        {
            foreach (var obstacle in Obstacles)
            {
                if (obstacle.Contains(Xs[column], Ys[row]))
                {
                    return true;
                }
            }

            return false;
        }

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

            return Attempt.AttemptEstimateWeight * (across + along);
        }

        private int GetCell(int column, int row) => column * Ys.Length + row;

        private int GetState(int column, int row, int direction) => GetCell(column, row) * DirectionCount + direction;

        private (int Column, int Row, int Direction) GetParts(int state)
        {
            var point = state / DirectionCount;

            return (point / Ys.Length, point % Ys.Length, state % DirectionCount);
        }

        private Found Build(int state, Dictionary<int, GraphSearchState> states, Port end)
        {
            var points = Router.Buffer.RoutePoints;

            points.Clear();

            points.Add((end.EdgeX, end.EdgeY));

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

            var lines = new List<GraphLine>(points.Count - 1);

            for (var index = 1; index < points.Count; index++)
            {
                var (first, second) = (points[index - 1], points[index]);

                if (Math.Abs(first.X - second.X) + Math.Abs(first.Y - second.Y) > Tolerance)
                {
                    lines.Add(new GraphLine(first.X, first.Y, second.X, second.Y));
                }
            }

            return new Found(lines, GetPath(start), GetPath(end));
        }
    }
}
