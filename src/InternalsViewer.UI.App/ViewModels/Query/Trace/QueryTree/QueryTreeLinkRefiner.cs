using System;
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

    private QueryTreeLinkLayout Links { get; } = links;

    private QueryTreeFlow Flow { get; } = flow;

    private double EndLead { get; } = endLead;

    private QueryTreeRouter Router => Links.Router;

    private List<QueryTreeLinkRoute> Routes => Links.Routes;

    public void Refine()
    {
        Reroute();

        Shift();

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

    private static bool IsArm(double end, double at, double position)
        => Math.Sign(position - end) == Math.Sign(at - end) && Math.Abs(position - end) >= MinimumArm;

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

    private static QueryTreeLinkRoute GetMoved(QueryTreeLinkRoute route, Segment segment, double position)
    {
        var (index, isVertical) = (segment.Index, segment.IsVertical);

        var moved = route.Lines.ToList();

        moved[index - 1] = isVertical ? moved[index - 1] with { X2 = position } : moved[index - 1] with { Y2 = position };

        moved[index] = isVertical
            ? moved[index] with { X1 = position, X2 = position }
            : moved[index] with { Y1 = position, Y2 = position };

        moved[index + 1] = isVertical ? moved[index + 1] with { X1 = position } : moved[index + 1] with { Y1 = position };

        var path = moved.Concat(route.Connection.Lines.Skip(route.Lines.Count)).ToList();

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

    private void Reroute()
    {
        var limit = Router.Expansions * (1 + RerouteWorkShare);

        var incoming = Routes.GroupBy(r => r.Link.Target)
                             .Select(g => (Routes: g.ToList(), Cost: GetCost(g)))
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

    private QueryTreeLinkRoute? GetExtended(QueryTreeLinkRoute route)
    {
        var (link, lines) = (route.Link, route.Lines);

        var isSource = Flow.GetArrow(link.Source, link.Target, link.From, link.To, true) == QueryTreeArrow.Source;

        if (route.Label is not null || lines.Count < 3 || (!isSource && route.Connection.Lines.Count != lines.Count))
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

        return Routes.Exists(r => r.Connection.IsSameTarget(route.Connection)
                                  && r.Link != route.Link
                                  && r.Connection.Lines.Any(l => lines.Exists(m => IsTouching(l, m))));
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
