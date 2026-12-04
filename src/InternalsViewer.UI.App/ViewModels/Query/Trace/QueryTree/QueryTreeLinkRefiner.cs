using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeLinkRefiner(QueryTreeLinkLayout links, QueryTreeFlow flow, double endLead)
{
    private const double RerouteWorkShare = 3;

    private const int MaximumShiftPasses = 3;

    private const int MaximumShiftSteps = 40;

    private const double ShiftStep = 6;

    private const double MinimumArm = LinkGap;

    private const int MaximumLeadSteps = 4;

    private const double StraightenStep = 1.5;

    private const int StepLineCount = 5;

    private QueryTreeLinkLayout Links { get; } = links;

    private QueryTreeFlow Flow { get; } = flow;

    private double EndLead { get; } = endLead;

    private QueryTreeRouter Router => Links.Router;

    private List<QueryTreeLinkRoute> Routes => Links.Routes;

    public void Refine()
    {
        Reroute();

        Order();

        Shift();

        Straighten();

        ExtendLeads();
    }

    private static bool IsTouching(QueryTreeLine first, QueryTreeLine second)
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

    private static bool IsArm(double end, double at, double position, double arm = MinimumArm)
        => Math.Sign(position - end) == Math.Sign(at - end) && Math.Abs(position - end) >= arm;

    private static Segment? GetSegment(IReadOnlyList<QueryTreeLine> lines, int index)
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

    private static int GetStart(QueryTreeLinkRoute route) => FindWindow(route.Connection.Lines, [.. route.Lines]);

    private static QueryTreeLinkRoute GetMoved(QueryTreeLinkRoute route, Segment segment, double position)
    {
        var (index, isVertical) = (segment.Index, segment.IsVertical);

        var moved = route.Lines.ToList();

        moved[index - 1] = isVertical ? moved[index - 1] with { X2 = position } : moved[index - 1] with { Y2 = position };

        moved[index] = isVertical
            ? moved[index] with { X1 = position, X2 = position }
            : moved[index] with { Y1 = position, Y2 = position };

        moved[index + 1] = isVertical ? moved[index + 1] with { X1 = position } : moved[index + 1] with { Y1 = position };

        var start = GetStart(route);

        List<QueryTreeLine> path =
        [
            .. route.Connection.Lines.Take(start),
            .. moved,
            .. route.Connection.Lines.Skip(start + route.Lines.Count)
        ];

        return route with { Lines = moved, Connection = route.Connection with { Lines = path } };
    }

    private static IEnumerable<QueryTreeLine> GetChanged(IReadOnlyList<QueryTreeLine> lines,
                                                         QueryTreeLine line,
                                                         Segment segment,
                                                         double position)
    {
        yield return line;

        foreach (var (arm, end) in new[] { (lines[segment.Index - 1], segment.From), (lines[segment.Index + 1], segment.To) })
        {
            if (Math.Abs(position - end) <= Math.Abs(segment.At - end))
            {
                continue;
            }

            var across = segment.IsVertical ? arm.Y1 : arm.X1;

            yield return segment.IsVertical
                ? new QueryTreeLine(segment.At, across, position, across, false)
                : new QueryTreeLine(across, segment.At, across, position, false);
        }
    }

    private static string GetTurns(IReadOnlyList<QueryTreeLine> lines) => string.Concat(lines.Select(GetHeading));

    private static char GetHeading(QueryTreeLine line)
        => IsHorizontal(line) ? (line.X2 > line.X1 ? 'E' : 'W') : (line.Y2 > line.Y1 ? 'S' : 'N');

    private static double GetLeftness(QueryTreeLine line, double x, double y)
        => Math.Sign(line.Y2 - line.Y1) * x - Math.Sign(line.X2 - line.X1) * y;

    private static double GetAt(QueryTreeLine line) => IsHorizontal(line) ? line.Y1 : line.X1;

    private static double GetLeftSign(QueryTreeLine line)
        => IsHorizontal(line) ? -Math.Sign(line.X2 - line.X1) : Math.Sign(line.Y2 - line.Y1);

    private bool IsBundled(QueryTreeLinkRoute route)
        => route.Label is null
           && route.Link.TargetRow >= 0
           && route.Lines.Count > 2
           && route.Lines.Count == route.Connection.Lines.Count
           && !IsShared(route);

    private bool IsShared(QueryTreeLinkRoute route) => Routes.Exists(r => r.Link != route.Link && IsCopied(r, route.Lines));

    private static (long Source, long Target, bool IsDotted) GetBundleKey(QueryTreeLinkRoute route)
        => (route.Link.Source, route.Link.Target, route.Link.IsDotted);

    private static bool IsRising(List<double> values) => values.Zip(values.Skip(1)).All(p => p.Second > p.First + Tolerance);

    private static List<(QueryTreeLinkRoute Route, QueryTreeLinkRoute Placed)>? GetOrdered(List<QueryTreeLinkRoute> bundle)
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

        var ordered = new List<(QueryTreeLinkRoute Route, QueryTreeLinkRoute Placed)>();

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

    private static QueryTreeLinkRoute? GetPlaced(QueryTreeLinkRoute route,
                                                 IReadOnlyList<QueryTreeLine> template,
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

        var placed = new List<QueryTreeLine>();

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

    private static IEnumerable<QueryTreeLine> GetPlacedParts(IReadOnlyList<QueryTreeLine> lines, IReadOnlyList<QueryTreeLine> placed)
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

    private static IEnumerable<QueryTreeLine> GetMovedEnds(IReadOnlyList<QueryTreeLine> lines, IReadOnlyList<QueryTreeLine> placed)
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

    private static bool IsStartMoved(IReadOnlyList<QueryTreeLine> lines, IReadOnlyList<QueryTreeLine> placed)
        => Math.Abs(placed[0].X1 - lines[0].X1) + Math.Abs(placed[0].Y1 - lines[0].Y1) > Tolerance;

    private static bool IsEndMoved(IReadOnlyList<QueryTreeLine> lines, IReadOnlyList<QueryTreeLine> placed)
        => Math.Abs(placed[^1].X2 - lines[^1].X2) + Math.Abs(placed[^1].Y2 - lines[^1].Y2) > Tolerance;

    private List<(QueryTreeLinkRoute Route, QueryTreeLinkRoute Placed)>? GetFollowed(List<QueryTreeLinkRoute> bundle,
                                                                                    QueryTreeLinkRoute leader,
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

        var ordered = new List<(QueryTreeLinkRoute Route, QueryTreeLinkRoute Placed)>();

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
        var limit = Router.Expansions * (1 + RerouteWorkShare);

        var incoming = GetGroups().Select(g => (Routes: g, Cost: GetCost(g)))
                                  .Where(g => g.Cost.Crossings > 0)
                                  .OrderByDescending(g => g.Cost.Crossings)
                                  .ThenByDescending(g => g.Cost.Total)
                                  .Select(g => g.Routes)
                                  .ToList();

        foreach (var targetRoutes in incoming.TakeWhile(_ => Router.Expansions <= limit))
        {
            Reroute(targetRoutes);
        }
    }

    private List<List<QueryTreeLinkRoute>> GetGroups()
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

    private void Reroute(List<QueryTreeLinkRoute> targetRoutes)
    {
        var before = GetCost(targetRoutes);

        foreach (var route in targetRoutes)
        {
            Links.RemoveRoute(route);
        }

        var rerouted = new List<QueryTreeLinkRoute>();

        foreach (var route in targetRoutes)
        {
            if (Links.RouteLink(route.Link, true) is not { } next)
            {
                break;
            }

            Links.AddRoute(next);

            rerouted.Add(next);
        }

        var after = GetCost(rerouted);

        var isBetter = after.Crossings < before.Crossings
                       || (after.Crossings == before.Crossings && after.Total < before.Total - Tolerance);

        var isClear = rerouted.TrueForAll(r => !Router.IsNearJunction(r.Connection, r.Lines));

        if (rerouted.Count == targetRoutes.Count && isBetter && isClear)
        {
            foreach (var (route, next) in targetRoutes.Zip(rerouted))
            {
                Routes[Routes.IndexOf(route)] = next;
            }

            return;
        }

        foreach (var next in rerouted)
        {
            Links.RemoveRoute(next);
        }

        foreach (var route in targetRoutes)
        {
            Links.AddRoute(route);
        }
    }

    private void Order()
    {
        var keys = Routes.Where(IsBundled)
                         .GroupBy(GetBundleKey)
                         .Where(g => g.Count() > 1)
                         .Select(g => g.Key)
                         .ToList();

        foreach (var key in keys)
        {
            if (GetOrdered(GetBundle(key)) is { } ordered)
            {
                Replace(ordered);
            }

            for (var index = 0; index < GetBundle(key).Count; index++)
            {
                for (var anchor = 0; anchor < GetBundle(key).Count; anchor++)
                {
                    var bundle = GetBundle(key);

                    if (GetFollowed(bundle, bundle[index], anchor) is { } followed)
                    {
                        Replace(followed);
                    }
                }
            }
        }
    }

    private List<QueryTreeLinkRoute> GetBundle((long Source, long Target, bool IsDotted) key)
        => [.. Routes.Where(r => IsBundled(r) && GetBundleKey(r) == key)];

    private void Replace(List<(QueryTreeLinkRoute Route, QueryTreeLinkRoute Placed)> ordered)
    {
        var before = GetCost(ordered.Select(o => o.Route));

        foreach (var (route, _) in ordered)
        {
            Links.RemoveRoute(route);
        }

        var added = new List<QueryTreeLinkRoute>();

        foreach (var (route, placed) in ordered)
        {
            if (!placed.Lines.SequenceEqual(route.Lines) && !IsClear(route, placed))
            {
                break;
            }

            Links.AddRoute(placed);

            added.Add(placed);
        }

        var after = GetCost(added);

        var isBetter = after.Crossings < before.Crossings
                       || (after.Crossings == before.Crossings && after.Total < before.Total - Tolerance);

        if (added.Count == ordered.Count && isBetter && added.TrueForAll(r => !Router.IsNearJunction(r.Connection, r.Lines)))
        {
            foreach (var (route, placed) in ordered)
            {
                Routes[Routes.IndexOf(route)] = placed;
            }

            return;
        }

        foreach (var placed in added)
        {
            Links.RemoveRoute(placed);
        }

        foreach (var (route, _) in ordered)
        {
            Links.AddRoute(route);
        }
    }

    private bool IsClear(QueryTreeLinkRoute route, QueryTreeLinkRoute placed)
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
            if (Routes[index].Label is not null || GetStart(Routes[index]) > 0)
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
            if (GetExtended(Routes[index]) is { } extended)
            {
                Links.ReplaceRoute(index, extended);
            }
        }
    }

    private QueryTreeLinkRoute? GetShifted(QueryTreeLinkRoute route, int index)
    {
        if (GetSegment(route.Lines, index) is not { } segment)
        {
            return null;
        }

        var best = Router.GetCost(route.Connection, route.Lines);

        QueryTreeLinkRoute? shifted = null;

        for (var step = -MaximumShiftSteps; step <= MaximumShiftSteps; step++)
        {
            var position = segment.At + step * ShiftStep;

            if (step == 0 || !IsArm(segment.From, segment.At, position) || !IsArm(segment.To, segment.At, position))
            {
                continue;
            }

            var moved = GetMoved(route, segment, position);

            if (!IsClear(route, moved, segment, position))
            {
                continue;
            }

            var cost = Router.GetCost(route.Connection, moved.Lines);

            var isBetter = cost.Crossings < best.Crossings || (cost.Crossings == best.Crossings && cost.Cost < best.Cost - Tolerance);

            if (isBetter && !IsNearJunction(route, moved, segment))
            {
                best = cost;

                shifted = moved;
            }
        }

        return shifted;
    }

    private static QueryTreeLinkRoute GetStraightened(QueryTreeLinkRoute route, int offset, double position)
    {
        var lines = route.Connection.Lines;

        List<QueryTreeLine> path =
        [
            .. lines.Take(offset),
            .. GetStraightLines(lines, offset, position),
            .. lines.Skip(offset + StepLineCount)
        ];

        var count = route.Lines.Count;

        var routed = path.Take(count <= offset + 1 ? count : count <= offset + StepLineCount - 1 ? offset + 2 : count - 2).ToList();

        return route with { Lines = routed, Connection = route.Connection with { Lines = path } };
    }

    private static List<QueryTreeLine> GetStraightLines(IReadOnlyList<QueryTreeLine> lines, int offset, double position)
    {
        var (before, first, second, after) = (lines[offset], lines[offset + 1], lines[offset + 3], lines[offset + 4]);

        return IsHorizontal(first)
            ?
            [
                before with { Y2 = position },
                new QueryTreeLine(first.X1, position, second.X2, position, first.IsNew),
                after with { Y1 = position }
            ]
            :
            [
                before with { X2 = position },
                new QueryTreeLine(position, first.Y1, position, second.Y2, first.IsNew),
                after with { X1 = position }
            ];
    }

    private static List<QueryTreeLine> GetAddedLines(List<QueryTreeLine> changed,
                                                     double firstAt,
                                                     double secondAt,
                                                     double start,
                                                     double end,
                                                     bool isVertical)
    {
        var (before, straight, after) = (changed[0], changed[1], changed[2]);

        var position = isVertical ? straight.X1 : straight.Y1;

        var added = new List<QueryTreeLine> { straight };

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

    private static bool IsSameLine(QueryTreeLine first, QueryTreeLine second)
        => Math.Abs(first.X1 - second.X1) <= Tolerance
           && Math.Abs(first.Y1 - second.Y1) <= Tolerance
           && Math.Abs(first.X2 - second.X2) <= Tolerance
           && Math.Abs(first.Y2 - second.Y2) <= Tolerance;

    private static int FindWindow(IReadOnlyList<QueryTreeLine> lines, List<QueryTreeLine> window)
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

    private static bool IsAtPoint(QueryTreeLine line, double x, double y)
        => (Math.Abs(line.X1 - x) <= Tolerance && Math.Abs(line.Y1 - y) <= Tolerance)
           || (Math.Abs(line.X2 - x) <= Tolerance && Math.Abs(line.Y2 - y) <= Tolerance);

    private List<(int Index, int Offset)>? GetSharing(QueryTreeLinkRoute route, List<QueryTreeLine> window)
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

            if (FindWindow(other.Connection.Lines, window) is >= 0 and var offset && GetStart(other) == 0)
            {
                sharing.Add((index, offset));

                continue;
            }

            var isTouching = other.Connection.Lines.Any(l => window.Skip(1).Take(StepLineCount - 2).Any(m => IsTouching(l, m))
                                                             || ((IsTouching(l, start) || IsTouching(l, end))
                                                                 && !IsAtPoint(l, start.X1, start.Y1)
                                                                 && !IsAtPoint(l, end.X2, end.Y2)));

            if (isSelf || isTouching)
            {
                return null;
            }
        }

        return sharing;
    }

    private double? GetStraightPosition(QueryTreeLinkRoute route, int index)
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

            List<QueryTreeLine> moved = [.. lines.Take(index - 1), .. changed, .. lines.Skip(index + 4)];

            var cost = Router.GetCost(route.Connection, moved);

            var isBetter = straight is null
                ? cost.Crossings <= best.Crossings
                : cost.Crossings < best.Crossings || (cost.Crossings == best.Crossings && cost.Cost < best.Cost - Tolerance);

            if (!isBetter)
            {
                continue;
            }

            best = cost;

            straight = position;
        }

        return straight;
    }

    private static double GetDelta(QueryTreeLine line) => IsHorizontal(line) ? line.X2 - line.X1 : line.Y2 - line.Y1;

    private QueryTreeLinkRoute? GetExtended(QueryTreeLinkRoute route)
    {
        var (link, lines) = (route.Link, route.Lines);

        var isSource = Flow.GetArrow(link.Source, link.Target, link.From, link.To, true) == QueryTreeArrow.Source;

        var start = GetStart(route);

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

        QueryTreeLinkRoute? extended = null;

        for (var step = 0; step < MaximumLeadSteps && extended is null; step++)
        {
            var position = edge + Math.Sign(segment.At - edge) * (EndLead + step * ShiftStep);

            if (!IsArm(end, segment.At, position))
            {
                break;
            }

            var moved = GetMoved(route, segment, position);

            var isClear = IsClear(route, moved, segment, position)
                          && Router.GetCost(route.Connection, moved.Lines).Crossings <= crossings
                          && !IsNearJunction(route, moved, segment);

            extended = isClear && !IsJoined(moved, index) ? moved : null;
        }

        Router.Add(route.Connection, true);

        return extended;
    }

    private bool IsClear(QueryTreeLinkRoute route, QueryTreeLinkRoute moved, Segment segment, double position)
        => Router.IsClear(route.Connection, GetChanged(route.Lines, moved.Lines[segment.Index], segment, position));

    private bool IsNearJunction(QueryTreeLinkRoute route, QueryTreeLinkRoute moved, Segment segment)
        => Router.IsNearJunction(route.Connection, moved.Lines.Skip(segment.Index - 1).Take(3).ToList());

    private bool IsJoined(QueryTreeLinkRoute route, int segment)
    {
        var lines = route.Lines.Skip(segment - 1).Take(3).ToList();

        return Routes.Exists(r => r.Link != route.Link
                                  && (r.Connection.IsSameTarget(route.Connection)
                                          ? r.Connection.Lines.Any(l => lines.Exists(m => IsTouching(l, m)))
                                          : IsCopied(r, lines)));
    }

    private static bool IsCopied(QueryTreeLinkRoute other, IReadOnlyList<QueryTreeLine> lines)
    {
        var start = GetStart(other);

        var copies = other.Connection.Lines.Take(start).Concat(other.Connection.Lines.Skip(start + other.Lines.Count));

        return copies.Any(l => lines.Any(m => IsHorizontal(l) == IsHorizontal(m) && IsTouching(l, m)));
    }

    private (int Crossings, double Total) GetCost(IEnumerable<QueryTreeLinkRoute> routes)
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
