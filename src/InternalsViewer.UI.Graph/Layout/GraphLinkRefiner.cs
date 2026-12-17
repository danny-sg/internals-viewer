using System.Diagnostics;
using InternalsViewer.UI.Graph.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static InternalsViewer.UI.Graph.Layout.GraphGeometry;
using static InternalsViewer.UI.Graph.Layout.GraphLayout;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed partial class GraphLinkRefiner(GraphLinkLayout links,
                                               GraphFlow flow,
                                               double endLead,
                                               ILogger? logger = null)
{
    private const double RerouteWorkShare = 3;

    private const int MaximumShiftPasses = 3;

    private const int MaximumShiftSteps = 40;

    private const double ShiftStep = 6;

    private const double MinimumArm = LinkGap;

    private const int MaximumLeadSteps = 4;

    private const double StraightenStep = 1.5;

    private const int StepLineCount = 5;

    private GraphLinkLayout Links { get; } = links;

    private GraphFlow Flow { get; } = flow;

    private double EndLead { get; } = endLead;

    private ILogger Logger { get; } = logger ?? NullLogger.Instance;

    private bool IsLogged => Logger.IsEnabled(LogLevel.Debug);

    private GraphRouter Router => Links.Router;

    private List<GraphLinkRoute> Routes => Links.Routes;

    private List<GraphLine> ChangedLines { get; } = [];

    private List<GraphLine> WindowLines { get; } = [];

    private List<GraphLine> MovedLines { get; } = [];

    public void Refine()
    {
        var times = IsLogged ? new List<(string Step, double Elapsed)>() : null;

        Run("reroute", Reroute);

        Run("order", Order);

        Run("shift", Shift);

        Run("straighten", Straighten);

        Run("uncross ends", UncrossEnds);

        Run("extend leads", ExtendLeads);

        Run("assign lanes", AssignLanes);

        Run("group inputs", GroupInputs);

        if (times is not null)
        {
            Logger.LogDebug("Refine links took {Elapsed:0.0} ms ({Steps})",
                            times.Sum(t => t.Elapsed),
                            string.Join(", ", times.Select(t => $"{t.Step} {t.Elapsed:0.0} ms")));
        }

        void Run(string step, Action action)
        {
            var start = Stopwatch.GetTimestamp();

            action();

            times?.Add((step, Stopwatch.GetElapsedTime(start).TotalMilliseconds));
        }
    }

    internal static bool IsBetter(int crossings, double cost, int bestCrossings, double bestCost)
        => crossings < bestCrossings || (crossings == bestCrossings && cost < bestCost - Tolerance);

    private static bool IsTouching(GraphLine first, GraphLine second) => GetBounds(first).IsTouching(GetBounds(second));

    private static bool IsArm(double end, double at, double position, double arm = MinimumArm)
        => Math.Sign(position - end) == Math.Sign(at - end) && Math.Abs(position - end) >= arm;

    private static Segment? GetSegment(IReadOnlyList<GraphLine> lines, int index)
    {
        var (before, line, after) = (lines[index - 1], lines[index], lines[index + 1]);

        var isVertical = !IsHorizontal(line);

        if (IsHorizontal(before) != isVertical || IsHorizontal(after) != isVertical)
        {
            return null;
        }

        return isVertical
            ? new Segment(index, true, line.X1, before.X1, after.X2)
            : new Segment(index, false, line.Y1, before.Y1, after.Y2);
    }

    private static GraphLinkRoute GetMoved(GraphLinkRoute route, Segment segment, double position)
    {
        var moved = route.Lines.ToList();

        Move(moved, segment, position);

        var start = route.Start;

        var lines = route.Connection.Lines;

        var path = new List<GraphLine>(lines.Count);

        for (var index = 0; index < start && index < lines.Count; index++)
        {
            path.Add(lines[index]);
        }

        path.AddRange(moved);

        for (var index = Math.Max(0, start + route.Lines.Count); index < lines.Count; index++)
        {
            path.Add(lines[index]);
        }

        return route with { Lines = moved, Connection = route.Connection with { Lines = path } };
    }

    private List<GraphLine> GetMovedLines(IReadOnlyList<GraphLine> lines, Segment segment, double position)
    {
        var moved = MovedLines;

        moved.Clear();

        for (var index = 0; index < lines.Count; index++)
        {
            moved.Add(lines[index]);
        }

        Move(moved, segment, position);

        return moved;
    }

    private static void Move(List<GraphLine> moved, Segment segment, double position)
    {
        var (index, isVertical) = (segment.Index, segment.IsVertical);

        moved[index - 1] = isVertical ? moved[index - 1] with { X2 = position } : moved[index - 1] with { Y2 = position };

        moved[index] = isVertical
            ? moved[index] with { X1 = position, X2 = position }
            : moved[index] with { Y1 = position, Y2 = position };

        moved[index + 1] = isVertical ? moved[index + 1] with { X1 = position } : moved[index + 1] with { Y1 = position };
    }

    private List<GraphLine> GetChanged(IReadOnlyList<GraphLine> lines,
                                       GraphLine line,
                                       Segment segment,
                                       double position)
    {
        var changed = ChangedLines;

        changed.Clear();

        changed.Add(line);

        AddChangedArm(changed, lines[segment.Index - 1], segment.From, segment, position);

        AddChangedArm(changed, lines[segment.Index + 1], segment.To, segment, position);

        return changed;
    }

    private static void AddChangedArm(List<GraphLine> changed, GraphLine arm, double end, Segment segment, double position)
    {
        if (Math.Abs(position - end) <= Math.Abs(segment.At - end))
        {
            return;
        }

        var across = segment.IsVertical ? arm.Y1 : arm.X1;

        changed.Add(segment.IsVertical
                        ? new GraphLine(segment.At, across, position, across)
                        : new GraphLine(across, segment.At, across, position));
    }

    private static string GetTurns(IReadOnlyList<GraphLine> lines) => string.Concat(lines.Select(GetHeading));

    private static char GetHeading(GraphLine line)
        => IsHorizontal(line) ? (line.X2 > line.X1 ? 'E' : 'W') : (line.Y2 > line.Y1 ? 'S' : 'N');

    private static double GetLeftness(GraphLine line, double x, double y)
        => Math.Sign(line.Y2 - line.Y1) * x - Math.Sign(line.X2 - line.X1) * y;

    private static double GetAt(GraphLine line) => IsHorizontal(line) ? line.Y1 : line.X1;

    private static double GetLeftSign(GraphLine line)
        => IsHorizontal(line) ? -Math.Sign(line.X2 - line.X1) : Math.Sign(line.Y2 - line.Y1);

    private bool IsBundled(GraphLinkRoute route)
        => route.Label is null
           && route.Link.TargetRow >= 0
           && route.Lines.Count > 2
           && route.Lines.Count == route.Connection.Lines.Count
           && !IsShared(route);

    private bool IsShared(GraphLinkRoute route) => Routes.Exists(r => r.Link != route.Link && IsCopied(r, route.Lines));

    private static (long Source, long Target, bool IsDotted) GetBundleKey(GraphLinkRoute route)
        => (route.Link.Source, route.Link.Target, route.Link.IsDotted);

    private static bool IsRising(List<double> values) => values.Zip(values.Skip(1)).All(p => p.Second > p.First + Tolerance);

    private static List<(GraphLinkRoute Route, GraphLinkRoute Placed)>? GetOrdered(List<GraphLinkRoute> bundle)
    {
        if (bundle.Select(r => GetTurns(r.Lines)).Distinct().Skip(1).Any())
        {
            return null;
        }

        var ranked = bundle.OrderBy(r => GetLeftness(r.Lines[0], r.Lines[0].X1, r.Lines[0].Y1)).ToList();

        var starts = ranked.Select(r => GetLeftness(r.Lines[0], r.Lines[0].X1, r.Lines[0].Y1)).ToList();

        var ends = ranked.Select(r => GetLeftness(r.Lines[^1], r.Lines[^1].X2, r.Lines[^1].Y2)).ToList();

        if (!IsRising(starts) || !IsRising(ends))
        {
            return null;
        }

        var positions = ranked.Select(r => r.Lines.Select(GetAt).ToArray()).ToList();

        var isChanged = false;

        for (var index = 1; index + 1 < positions[0].Length; index++)
        {
            var line = ranked[0].Lines[index];

            var sorted = positions.Select(p => p[index]).OrderBy(p => GetLeftness(line, p, p)).ToList();

            for (var rank = 0; rank < ranked.Count; rank++)
            {
                isChanged |= Math.Abs(positions[rank][index] - sorted[rank]) > Tolerance;

                positions[rank][index] = sorted[rank];
            }
        }

        if (!isChanged)
        {
            return null;
        }

        var ordered = new List<(GraphLinkRoute Route, GraphLinkRoute Placed)>();

        for (var rank = 0; rank < ranked.Count; rank++)
        {
            var lines = ranked[rank].Lines;

            if (GetPlaced(ranked[rank], lines, positions[rank], (lines[0].X1, lines[0].Y1), (lines[^1].X2, lines[^1].Y2)) is not { } placed)
            {
                return null;
            }

            ordered.Add((ranked[rank], placed));
        }

        return ordered;
    }

    private static GraphLinkRoute? GetPlaced(GraphLinkRoute route,
                                             IReadOnlyList<GraphLine> template,
                                             double[] positions,
                                             (double X, double Y) start,
                                             (double X, double Y) end)
    {
        var points = new List<(double X, double Y)> { start };

        for (var index = 1; index < template.Count; index++)
        {
            points.Add(IsHorizontal(template[index - 1])
                           ? (positions[index], positions[index - 1])
                           : (positions[index - 1], positions[index]));
        }

        points.Add(end);

        var placed = new List<GraphLine>();

        for (var index = 0; index < template.Count; index++)
        {
            var (from, to) = (points[index], points[index + 1]);

            var line = route.Lines[0] with { X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y };

            if (GetLength(line) <= Tolerance || GetHeading(line) != GetHeading(template[index]))
            {
                return null;
            }

            placed.Add(line);
        }

        return route with { Lines = placed, Connection = route.Connection with { Lines = placed } };
    }

    private static IEnumerable<GraphLine> GetPlacedParts(IReadOnlyList<GraphLine> lines, IReadOnlyList<GraphLine> placed)
    {
        for (var index = 1; index + 1 < placed.Count; index++)
        {
            yield return placed[index];
        }

        var (first, last) = (placed[0], placed[^1]);

        if (!IsStartMoved(lines, placed) && GetLength(first) > GetLength(lines[0]) + Tolerance)
        {
            yield return first with { X1 = lines[0].X2, Y1 = lines[0].Y2 };
        }

        if (!IsEndMoved(lines, placed) && GetLength(last) > GetLength(lines[^1]) + Tolerance)
        {
            yield return last with { X2 = lines[^1].X1, Y2 = lines[^1].Y1 };
        }
    }

    private static IEnumerable<GraphLine> GetMovedEnds(IReadOnlyList<GraphLine> lines, IReadOnlyList<GraphLine> placed)
    {
        if (IsStartMoved(lines, placed))
        {
            yield return placed[0];
        }

        if (IsEndMoved(lines, placed))
        {
            yield return placed[^1];
        }
    }

    private static bool IsStartMoved(IReadOnlyList<GraphLine> lines, IReadOnlyList<GraphLine> placed)
        => Math.Abs(placed[0].X1 - lines[0].X1) + Math.Abs(placed[0].Y1 - lines[0].Y1) > Tolerance;

    private static bool IsEndMoved(IReadOnlyList<GraphLine> lines, IReadOnlyList<GraphLine> placed)
        => Math.Abs(placed[^1].X2 - lines[^1].X2) + Math.Abs(placed[^1].Y2 - lines[^1].Y2) > Tolerance;

    private List<(GraphLinkRoute Route, GraphLinkRoute Placed)>? GetFollowed(List<GraphLinkRoute> bundle,
                                                                                    GraphLinkRoute leader,
                                                                                    int anchor)
    {
        var template = leader.Lines;

        var (first, last) = (template[0], template[^1]);

        if (!IsHorizontal(first)
            || !IsHorizontal(last)
            || bundle.Exists(r => !IsHorizontal(r.Lines[0]) || !IsHorizontal(r.Lines[^1]) || !Links.HasSameSides(r.Link, leader.Link)))
        {
            return null;
        }

        var ranked = bundle.OrderBy(r => GetLeftness(first, first.X1, r.Lines[0].Y1)).ToList();

        if (!IsRising([.. ranked.Select(r => GetLeftness(first, first.X1, r.Lines[0].Y1))])
            || !IsRising([.. ranked.Select(r => GetLeftness(last, last.X2, r.Lines[^1].Y2))]))
        {
            return null;
        }

        var ordered = new List<(GraphLinkRoute Route, GraphLinkRoute Placed)>();

        for (var rank = 0; rank < ranked.Count; rank++)
        {
            var route = ranked[rank];

            var offset = (rank - anchor) * LinkGap;

            var positions = template.Select(l => GetAt(l) + offset * GetLeftSign(l)).ToArray();

            (positions[0], positions[^1]) = (route.Lines[0].Y1, route.Lines[^1].Y2);

            if (GetPlaced(route, template, positions, (first.X1, route.Lines[0].Y1), (last.X2, route.Lines[^1].Y2)) is not { } placed)
            {
                return null;
            }

            ordered.Add((route, placed));
        }

        return ordered.TrueForAll(o => o.Placed.Lines.SequenceEqual(o.Route.Lines)) ? null : ordered;
    }

    private void Reroute()
    {
        var start = Router.Expansions;

        var limit = start * (1 + RerouteWorkShare);

        var groups = GetGroups();

        var incoming = groups.Select(g => (Routes: g, Cost: GetCost(g)))
                             .Where(g => g.Cost.Crossings > 0)
                             .OrderByDescending(g => g.Cost.Crossings)
                             .ThenByDescending(g => g.Cost.Total)
                             .Select(g => g.Routes)
                             .ToList();

        var before = IsLogged ? GetCost(Routes).Crossings : 0;

        var (tried, kept, reversed, reversedKept) = (0, 0, 0, 0);

        foreach (var targetRoutes in incoming.TakeWhile(_ => Router.Expansions <= limit))
        {
            var result = Reroute(targetRoutes);

            tried++;

            kept += result.IsKept ? 1 : 0;

            reversed += result.IsReversed ? 1 : 0;

            reversedKept += result.IsReversedKept ? 1 : 0;
        }

        if (IsLogged)
        {
            Logger.LogDebug("Reroute: {Groups} groups, {Crossing} with crossings, {Tried} tried, {Kept} kept, "
                            + "{Reversed} tried in reverse, {ReversedKept} kept in reverse, {Skipped} skipped at the limit, "
                            + "crossings counted per route {Before} to {After}, {Expansions} expansions of {Budget}",
                            groups.Count,
                            incoming.Count,
                            tried,
                            kept,
                            reversed,
                            reversedKept,
                            incoming.Count - tried,
                            before,
                            GetCost(Routes).Crossings,
                            Router.Expansions - start,
                            limit - start);
        }
    }

    private List<List<GraphLinkRoute>> GetGroups()
    {
        var groups = Enumerable.Range(0, Routes.Count).ToArray();

        int Find(int index) => groups[index] == index ? index : groups[index] = Find(groups[index]);

        var indexed = Routes.Select((r, i) => (r.Link, Index: i)).ToList();

        List<List<int>> joined =
        [
            .. indexed.GroupBy(p => p.Link.Target).Select(g => g.Select(p => p.Index).ToList()),
            .. indexed.GroupBy(p => (p.Link.Source, p.Link.Row)).Select(g => g.Select(p => p.Index).ToList())
        ];

        foreach (var members in joined)
        {
            foreach (var index in members.Skip(1))
            {
                groups[Find(index)] = Find(members[0]);
            }
        }

        return [.. Routes.Select((r, i) => (Route: r, Group: Find(i))).GroupBy(p => p.Group).Select(g => g.Select(p => p.Route).ToList())];
    }

    private (bool IsKept, bool IsReversed, bool IsReversedKept) Reroute(List<GraphLinkRoute> targetRoutes)
    {
        var (placed, isKept) = TryReplace(targetRoutes, (r, _) => Links.RouteLink(r.Link, true));

        if (GetCost(placed).Crossings == 0)
        {
            return (isKept, false, false);
        }

        var (_, isReversedKept) = TryReplace([.. Enumerable.Reverse(placed)], (r, _) => Links.RouteLink(r.Link, true), true);

        return (isKept, true, isReversedKept);
    }

    private (List<GraphLinkRoute> Placed, bool IsReplaced) TryReplace(List<GraphLinkRoute> targetRoutes,
                                                                      Func<GraphLinkRoute, int, GraphLinkRoute?> getNext,
                                                                      bool isFewerCrossingsRequired = false,
                                                                      bool isNearJunctionKept = false)
    {
        var before = GetCost(targetRoutes);

        var wasNear = isNearJunctionKept ? targetRoutes.ConvertAll(r => Router.IsNearJunction(r.Connection, r.Lines)) : null;

        foreach (var route in targetRoutes)
        {
            Links.RemoveRoute(route);
        }

        var added = new List<GraphLinkRoute>();

        for (var index = 0; index < targetRoutes.Count; index++)
        {
            if (getNext(targetRoutes[index], index) is not { } next)
            {
                break;
            }

            Links.AddRoute(next);

            added.Add(next);
        }

        var after = GetCost(added);

        if (added.Count == targetRoutes.Count
            && (isFewerCrossingsRequired
                    ? after.Crossings < before.Crossings
                    : IsBetter(after.Crossings, after.Total, before.Crossings, before.Total))
            && IsClearOfJunctions(added, wasNear))
        {
            foreach (var (route, next) in targetRoutes.Zip(added))
            {
                Routes[Routes.IndexOf(route)] = next;
            }

            return (added, true);
        }

        foreach (var next in added)
        {
            Links.RemoveRoute(next);
        }

        foreach (var route in targetRoutes)
        {
            Links.AddRoute(route);
        }

        return (targetRoutes, false);
    }

    private bool IsClearOfJunctions(List<GraphLinkRoute> added, List<bool>? wasNear)
    {
        for (var index = 0; index < added.Count; index++)
        {
            if (wasNear?[index] != true && Router.IsNearJunction(added[index].Connection, added[index].Lines))
            {
                return false;
            }
        }

        return true;
    }

    private void Order()
    {
        var keys = Routes.Where(IsBundled)
                         .GroupBy(GetBundleKey)
                         .Where(g => g.Count() > 1)
                         .Select(g => g.Key)
                         .ToList();

        var (orderable, orderedKept, followedTried, followedKept) = (0, 0, 0, 0);

        foreach (var key in keys)
        {
            if (GetOrdered(GetBundle(key)) is { } ordered)
            {
                orderable++;

                orderedKept += Replace(ordered) ? 1 : 0;
            }

            for (var index = 0; index < GetBundle(key).Count; index++)
            {
                for (var anchor = 0; anchor < GetBundle(key).Count; anchor++)
                {
                    var bundle = GetBundle(key);

                    if (GetFollowed(bundle, bundle[index], anchor) is { } followed)
                    {
                        followedTried++;

                        followedKept += Replace(followed) ? 1 : 0;
                    }
                }
            }
        }

        if (IsLogged)
        {
            Logger.LogDebug("Order: {Bundles} bundles, {Orderable} with matching turns, {OrderedKept} kept in order, "
                            + "{FollowedTried} follow the leader tried, {FollowedKept} kept",
                            keys.Count,
                            orderable,
                            orderedKept,
                            followedTried,
                            followedKept);
        }
    }

    private List<GraphLinkRoute> GetBundle((long Source, long Target, bool IsDotted) key)
        => [.. Routes.Where(r => IsBundled(r) && GetBundleKey(r) == key)];

    private bool Replace(List<(GraphLinkRoute Route, GraphLinkRoute Placed)> ordered)
        => TryReplace([.. ordered.Select(o => o.Route)],
                      (r, i) => ordered[i].Placed.Lines.SequenceEqual(r.Lines) || IsClear(r, ordered[i].Placed) ? ordered[i].Placed : null)
               .IsReplaced;

    private bool IsClear(GraphLinkRoute route, GraphLinkRoute placed)
        => Router.IsClear(placed.Connection, GetPlacedParts(route.Lines, placed.Lines))
           && Router.IsClearAcrossContainers(placed.Connection, GetMovedEnds(route.Lines, placed.Lines));

    private void Shift()
    {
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

                    Router.Remove(route.Connection);

                    var shifted = GetShifted(route, segment);

                    Router.Add(route.Connection, true);

                    if (shifted is null || IsJoined(shifted, segment))
                    {
                        continue;
                    }

                    Links.ReplaceRoute(index, shifted);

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

    private void Straighten()
    {
        var pass = 0;

        while (pass < MaximumShiftPasses && StraightenAll())
        {
            pass++;
        }
    }

    private bool StraightenAll()
    {
        var isImproved = false;

        for (var index = 0; index < Routes.Count; index++)
        {
            if (Routes[index].Label is not null || Routes[index].Start > 0)
            {
                continue;
            }

            for (var segment = 1; segment + 3 <= Routes[index].Lines.Count && segment + 3 < Routes[index].Connection.Lines.Count; segment++)
            {
                var route = Routes[index];

                var window = route.Connection.Lines.Skip(segment - 1).Take(StepLineCount).ToList();

                if (GetSharing(route, window) is not { } sharing)
                {
                    continue;
                }

                foreach (var (shared, _) in sharing)
                {
                    Router.Remove(Routes[shared].Connection);
                }

                var position = GetStraightPosition(route, segment);

                foreach (var (shared, _) in sharing)
                {
                    Router.Add(Routes[shared].Connection, true);
                }

                if (position is not { } straight)
                {
                    continue;
                }

                foreach (var (shared, offset) in sharing)
                {
                    Links.ReplaceRoute(shared, GetStraightened(Routes[shared], offset, straight));
                }

                isImproved = true;
            }
        }

        return isImproved;
    }

    private void ExtendLeads()
    {
        if (!Flow.HasData)
        {
            return;
        }

        for (var index = 0; index < Routes.Count; index++)
        {
            foreach (var isSource in (ReadOnlySpan<bool>)[false, true])
            {
                if (GetExtended(Routes[index], isSource) is { } extended)
                {
                    Links.ReplaceRoute(index, extended);
                }
            }
        }
    }

    private GraphLinkRoute? GetShifted(GraphLinkRoute route, int index)
    {
        if (GetSegment(route.Lines, index) is not { } segment)
        {
            return null;
        }

        var best = Router.GetCost(route.Connection, route.Lines);

        double? shifted = null;

        for (var step = -MaximumShiftSteps; step <= MaximumShiftSteps; step++)
        {
            var position = segment.At + step * ShiftStep;

            if (step == 0 || !IsArm(segment.From, segment.At, position) || !IsArm(segment.To, segment.At, position))
            {
                continue;
            }

            var moved = GetMovedLines(route.Lines, segment, position);

            if (!IsClear(route, moved[segment.Index], segment, position))
            {
                continue;
            }

            var cost = Router.GetCost(route.Connection, moved);

            var isBetter = IsBetter(cost.Crossings, cost.Cost, best.Crossings, best.Cost);

            if (isBetter && !IsNearJunction(route, moved, segment))
            {
                best = cost;

                shifted = position;
            }
        }

        return shifted is { } at ? GetMoved(route, segment, at) : null;
    }

    private static GraphLinkRoute GetStraightened(GraphLinkRoute route, int offset, double position)
    {
        var lines = route.Connection.Lines;

        List<GraphLine> path =
        [
            .. lines.Take(offset),
            .. GetStraightLines(lines, offset, position),
            .. lines.Skip(offset + StepLineCount)
        ];

        var count = route.Lines.Count;

        var routed = path.Take(count <= offset + 1 ? count : count <= offset + StepLineCount - 1 ? offset + 2 : count - 2).ToList();

        return route with { Lines = routed, Connection = route.Connection with { Lines = path } };
    }

    private static List<GraphLine> GetStraightLines(IReadOnlyList<GraphLine> lines, int offset, double position)
    {
        var (before, first, second, after) = (lines[offset], lines[offset + 1], lines[offset + 3], lines[offset + 4]);

        return IsHorizontal(first)
            ?
            [
                before with { Y2 = position },
                new GraphLine(first.X1, position, second.X2, position),
                after with { Y1 = position }
            ]
            :
            [
                before with { X2 = position },
                new GraphLine(position, first.Y1, position, second.Y2),
                after with { X1 = position }
            ];
    }

    private static List<GraphLine> GetAddedLines(List<GraphLine> changed,
                                                 double firstAt,
                                                 double secondAt,
                                                 double start,
                                                 double end,
                                                 bool isVertical)
    {
        var (before, straight, after) = (changed[0], changed[1], changed[2]);

        var position = isVertical ? straight.X1 : straight.Y1;

        var added = new List<GraphLine> { straight };

        if (Math.Abs(position - start) > Math.Abs(firstAt - start))
        {
            added.Add(isVertical ? before with { X1 = firstAt } : before with { Y1 = firstAt });
        }

        if (Math.Abs(end - position) > Math.Abs(end - secondAt))
        {
            added.Add(isVertical ? after with { X2 = secondAt } : after with { Y2 = secondAt });
        }

        return added;
    }

    private static bool IsSameLine(GraphLine first, GraphLine second)
        => Math.Abs(first.X1 - second.X1) <= Tolerance
           && Math.Abs(first.Y1 - second.Y1) <= Tolerance
           && Math.Abs(first.X2 - second.X2) <= Tolerance
           && Math.Abs(first.Y2 - second.Y2) <= Tolerance;

    private static int FindWindow(IReadOnlyList<GraphLine> lines, List<GraphLine> window)
    {
        for (var offset = 0; offset + window.Count <= lines.Count; offset++)
        {
            var isFound = true;

            for (var line = 0; line < window.Count && isFound; line++)
            {
                isFound = IsSameLine(lines[offset + line], window[line]);
            }

            if (isFound)
            {
                return offset;
            }
        }

        return -1;
    }

    private static bool IsAtPoint(GraphLine line, double x, double y)
        => (Math.Abs(line.X1 - x) <= Tolerance && Math.Abs(line.Y1 - y) <= Tolerance)
           || (Math.Abs(line.X2 - x) <= Tolerance && Math.Abs(line.Y2 - y) <= Tolerance);

    private static bool IsTouchingWindow(IReadOnlyList<GraphLine> lines, List<GraphLine> window, GraphLine start, GraphLine end)
    {
        var last = Math.Min(window.Count, StepLineCount - 1);

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];

            for (var inside = 1; inside < last; inside++)
            {
                if (IsTouching(line, window[inside]))
                {
                    return true;
                }
            }

            if ((IsTouching(line, start) || IsTouching(line, end))
                && !IsAtPoint(line, start.X1, start.Y1)
                && !IsAtPoint(line, end.X2, end.Y2))
            {
                return true;
            }
        }

        return false;
    }

    private List<(int Index, int Offset)>? GetSharing(GraphLinkRoute route, List<GraphLine> window)
    {
        var (start, end) = (window[0], window[^1]);

        var sharing = new List<(int Index, int Offset)>();

        for (var index = 0; index < Routes.Count; index++)
        {
            var other = Routes[index];

            var isSelf = ReferenceEquals(other, route);

            if (!isSelf && other.Link == route.Link)
            {
                continue;
            }

            if (!isSelf && !other.Connection.IsSameTarget(route.Connection))
            {
                if (IsCopied(other, window))
                {
                    return null;
                }

                continue;
            }

            if (FindWindow(other.Connection.Lines, window) is >= 0 and var offset && other.Start == 0)
            {
                sharing.Add((index, offset));

                continue;
            }

            var isTouching = IsTouchingWindow(other.Connection.Lines, window, start, end);

            if (isSelf || isTouching)
            {
                return null;
            }
        }

        return sharing;
    }

    private double? GetStraightPosition(GraphLinkRoute route, int index)
    {
        var lines = route.Connection.Lines;

        var (before, first, middle, second, after) = (lines[index - 1], lines[index], lines[index + 1], lines[index + 2], lines[index + 3]);

        var isVertical = !IsHorizontal(first);

        if (IsHorizontal(second) == isVertical
            || IsHorizontal(middle) != isVertical
            || IsHorizontal(before) != isVertical
            || IsHorizontal(after) != isVertical
            || Math.Sign(GetDelta(first)) != Math.Sign(GetDelta(second)))
        {
            return null;
        }

        var (firstAt, secondAt) = isVertical ? (first.X1, second.X1) : (first.Y1, second.Y1);

        var (start, end) = isVertical ? (before.X1, after.X2) : (before.Y1, after.Y2);

        var startArm = index == 1 ? Math.Max(MinimumArm, EndLead) : MinimumArm;

        var endArm = index + 4 == lines.Count ? Math.Max(MinimumArm, EndLead) : MinimumArm;

        var best = Router.GetCost(route.Connection, lines);

        double? straight = null;

        for (var position = Math.Min(firstAt, secondAt); position <= Math.Max(firstAt, secondAt) + Tolerance; position += StraightenStep)
        {
            if (!IsArm(start, firstAt, position, startArm) || !IsArm(end, secondAt, position, endArm))
            {
                continue;
            }

            var changed = GetStraightLines(lines, index - 1, position);

            var added = GetAddedLines(changed, firstAt, secondAt, start, end, isVertical);

            if (!Router.IsClear(route.Connection, added) || Router.IsNearJunction(route.Connection, added))
            {
                continue;
            }

            List<GraphLine> moved = [.. lines.Take(index - 1), .. changed, .. lines.Skip(index + 4)];

            var cost = Router.GetCost(route.Connection, moved);

            var isBetter = straight is null
                ? cost.Crossings <= best.Crossings
                : IsBetter(cost.Crossings, cost.Cost, best.Crossings, best.Cost);

            if (!isBetter)
            {
                continue;
            }

            best = cost;

            straight = position;
        }

        return straight;
    }

    private static double GetDelta(GraphLine line) => IsHorizontal(line) ? line.X2 - line.X1 : line.Y2 - line.Y1;

    private GraphLinkRoute? GetExtended(GraphLinkRoute route, bool isSource)
    {
        var lines = route.Lines;

        var start = route.Start;

        var isShared = isSource ? start > 0 : start + lines.Count != route.Connection.Lines.Count;

        if (route.Label is not null || lines.Count < 3 || isShared)
        {
            return null;
        }

        var (lead, index) = isSource ? (lines[0], 1) : (lines[^1], lines.Count - 2);

        if (GetLength(lead) >= EndLead - Tolerance || IsJoined(route, index) || GetSegment(lines, index) is not { } segment)
        {
            return null;
        }

        var (edge, end) = isSource ? (segment.From, segment.To) : (segment.To, segment.From);

        Router.Remove(route.Connection);

        var crossings = Router.GetCost(route.Connection, lines).Crossings;

        GraphLinkRoute? extended = null;

        for (var step = 0; step < MaximumLeadSteps && extended is null; step++)
        {
            var position = edge + Math.Sign(segment.At - edge) * (EndLead + step * ShiftStep);

            if (!IsArm(end, segment.At, position))
            {
                break;
            }

            var moved = GetMovedLines(route.Lines, segment, position);

            var isClear = IsClear(route, moved[segment.Index], segment, position)
                          && Router.GetCost(route.Connection, moved).Crossings <= crossings
                          && !IsNearJunction(route, moved, segment);

            extended = isClear && !IsJoined(route, moved, index) ? GetMoved(route, segment, position) : null;
        }

        Router.Add(route.Connection, true);

        return extended;
    }

    private bool IsClear(GraphLinkRoute route, GraphLine moved, Segment segment, double position)
        => Router.IsClear(route.Connection, GetChanged(route.Lines, moved, segment, position));

    private bool IsNearJunction(GraphLinkRoute route, List<GraphLine> moved, Segment segment)
        => Router.IsNearJunction(route.Connection, GetWindow(moved, segment.Index - 1));

    private bool IsJoined(GraphLinkRoute route, int segment) => IsJoined(route, route.Lines, segment);

    private bool IsJoined(GraphLinkRoute route, IReadOnlyList<GraphLine> moved, int segment)
    {
        var lines = GetWindow(moved, segment - 1);

        foreach (var other in Routes)
        {
            if (other.Link != route.Link
                && (other.Connection.IsSameTarget(route.Connection)
                        ? IsAnyTouching(other.Connection.Lines, lines)
                        : IsCopied(other, lines)))
            {
                return true;
            }
        }

        return false;
    }

    private List<GraphLine> GetWindow(IReadOnlyList<GraphLine> lines, int start)
    {
        var window = WindowLines;

        window.Clear();

        var first = Math.Max(0, start);

        for (var index = first; index < lines.Count && index < first + 3; index++)
        {
            window.Add(lines[index]);
        }

        return window;
    }

    private static bool IsAnyTouching(IReadOnlyList<GraphLine> lines, List<GraphLine> others)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            foreach (var other in others)
            {
                if (IsTouching(lines[index], other))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsCopied(GraphLinkRoute other, IReadOnlyList<GraphLine> lines)
    {
        var start = other.Start;

        var end = start + other.Lines.Count;

        var connection = other.Connection.Lines;

        for (var index = 0; index < connection.Count; index++)
        {
            if (index >= start && index < end)
            {
                continue;
            }

            var copy = connection[index];

            for (var line = 0; line < lines.Count; line++)
            {
                if (IsHorizontal(copy) == IsHorizontal(lines[line]) && IsTouching(copy, lines[line]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private (int Crossings, double Total) GetCost(IEnumerable<GraphLinkRoute> routes)
    {
        var (crossings, total) = (0, 0d);

        foreach (var route in routes)
        {
            var cost = Router.GetCost(route.Connection, route.Lines);

            crossings += cost.Crossings;

            total += cost.Cost;
        }

        return (crossings, total);
    }

    private readonly record struct Segment(int Index, bool IsVertical, double At, double From, double To);
}
