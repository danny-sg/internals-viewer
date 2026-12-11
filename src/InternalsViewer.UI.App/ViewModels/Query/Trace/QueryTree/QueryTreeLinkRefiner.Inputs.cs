using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed partial class QueryTreeLinkRefiner
{
    private void GroupInputs()
    {
        var groups = Routes.Where(r => r.Link.Row >= 0 && r.Link.TargetRow >= 0 && !r.Link.IsDotted && r.Label is null
                                       && r.Lines.Count == r.Connection.Lines.Count && r.Lines.Count > 0
                                       && IsHorizontal(r.Lines[0]) && IsHorizontal(r.Lines[^1]) && !IsShared(r))
                           .Select(GetInput)
                           .Where(i => i.Direction != 0 && i.Direction * (i.FeedX - i.PortX) > 0)
                           .GroupBy(i => (i.Hub, i.Direction))
                           .Where(g => g.Select(i => i.Feed).Distinct().Skip(1).Any())
                           .Select(g => g.OrderBy(i => i.PortY).ToList())
                           .ToList();

        foreach (var group in groups)
        {
            if (group.Select(i => i.PortY).Distinct().Count() == group.Count)
            {
                GroupInputs(group);
            }
        }
    }

    private Input GetInput(QueryTreeLinkRoute route)
    {
        var link = route.Link;

        var reverse = Flow.GetArrow(link.Source, link.Target, link.From, link.To) == QueryTreeArrow.Source;

        var (first, last) = (route.Lines[0], route.Lines[^1]);

        var input = reverse
            ? new Input(route, link.Source, link.Target, true, first.X1, first.Y1, last.X2, last.Y2, Math.Sign(first.X2 - first.X1))
            : new Input(route, link.Target, link.Source, false, last.X2, last.Y2, first.X1, first.Y1, Math.Sign(last.X1 - last.X2));

        var feedSide = reverse ? Math.Sign(last.X1 - last.X2) : Math.Sign(first.X2 - first.X1);

        var sides = Links.GetSides(link);

        if (feedSide == input.Direction && (input.Direction < 0 || !(reverse ? sides.IsRightEntryOnly : sides.IsRightExitOnly))
            && Router.GetFanPort(input.Feed, reverse ? link.TargetRow : link.Row, input.Hub, -input.Direction, false) is { } port)
        {
            return input with { FeedX = port.X, FeedY = port.Y };
        }

        return input;
    }

    private void GroupInputs(List<Input> group)
    {
        var direction = group[0].Direction;

        var near = group.Max(i => direction * Router.GetFanEdge(i.Hub, i.Feed, i.PortX, direction));

        var far = group.Min(i => direction * Router.GetFanEdge(i.Feed, i.Hub, i.FeedX, -direction));

        var width = (group.Count - 1) * LinkGap;

        if (far - near < 2 * width + LinkGap)
        {
            return;
        }

        var originals = group.Select(i => i.Route).ToList();

        var crossings = GetCost(originals).Crossings;

        var previousRun = GetCommonRun(originals);

        foreach (var route in originals)
        {
            Links.RemoveRoute(route);
        }

        var levels = group.SelectMany((i, index) => new[] { i.FeedY - index * LinkGap, i.PortY - index * LinkGap });

        var candidates = levels.SelectMany(y => new[] { y, y - LinkGap, y + LinkGap }).Distinct()
                               .OrderBy(y => group.Select((i, index) => Math.Abs(i.FeedY - y - index * LinkGap)).Sum());

        var tracks = Router.GetFanTracks(near, far, direction, width, group.Min(i => Math.Min(i.PortY, i.FeedY)) - width,
                                         group.Max(i => Math.Max(i.PortY, i.FeedY)) + width);

        foreach (var y in candidates)
        {
            foreach (var nearOrder in new[] { -1, 1 })
            {
                foreach (var track in tracks)
                {
                    foreach (var farOrder in new[] { -1, 1 })
                    {
                        if (TryFan(group, originals, y, near, track, nearOrder, farOrder, previousRun, crossings))
                        {
                            return;
                        }
                    }
                }
            }
        }

        foreach (var route in originals)
        {
            Links.AddRoute(route);
        }
    }

    private bool TryFan(List<Input> group, List<QueryTreeLinkRoute> originals, double level, double near, double far,
                        int nearOrder, int farOrder, double previousRun, int crossings)
    {
        var added = new List<QueryTreeLinkRoute>();

        for (var i = 0; i < group.Count; i++)
        {
            var start = group[i].Direction * (near + (nearOrder > 0 ? i : group.Count - 1 - i) * LinkGap);

            var end = group[i].Direction * (far - (farOrder > 0 ? i : group.Count - 1 - i) * LinkGap);

            var route = GetInputRoute(group[i], start, end, level + i * LinkGap);

            if (!Router.IsFanClear(route.Connection))
            {
                break;
            }

            Links.AddRoute(route);

            added.Add(route);
        }

        if (added.Count == group.Count && GetCommonRun(added) > previousRun + Tolerance
            && GetCost(added).Crossings <= crossings && added.TrueForAll(r => !Router.IsNearJunction(r.Connection, r.Lines)))
        {
            for (var i = 0; i < added.Count; i++)
            {
                Routes[Routes.IndexOf(originals[i])] = added[i];
            }

            return true;
        }

        foreach (var route in added)
        {
            Links.RemoveRoute(route);
        }

        return false;
    }

    private static double GetCommonRun(List<QueryTreeLinkRoute> routes)
    {
        var first = routes[0].Lines.Where(IsHorizontal);

        var best = 0d;

        foreach (var line in first)
        {
            var (low, high) = GetSpan(line.X1, line.X2);

            for (var i = 1; i < routes.Count && high > low; i++)
            {
                var match = routes[i].Lines.Where(l => IsHorizontal(l) && Math.Abs(l.Y1 - line.Y1 - i * LinkGap) < Tolerance)
                                     .OrderByDescending(l => Math.Min(high, Math.Max(l.X1, l.X2)) - Math.Max(low, Math.Min(l.X1, l.X2)))
                                     .FirstOrDefault();

                var span = GetSpan(match.X1, match.X2);

                low = Math.Max(low, span.Low);

                high = Math.Min(high, span.High);
            }

            best = Math.Max(best, high - low);
        }

        return best;
    }

    private static QueryTreeLinkRoute GetInputRoute(Input input, double start, double end, double level)
    {
        List<(double X, double Y)> points = [(input.PortX, input.PortY)];

        if (input.PortY != level)
        {
            points.Add((start, input.PortY));
            points.Add((start, level));
        }

        if (input.FeedY != level)
        {
            points.Add((end, level));
            points.Add((end, input.FeedY));
        }

        points.Add((input.FeedX, input.FeedY));

        if (!input.IsReverse)
        {
            points.Reverse();
        }

        var lines = points.Zip(points.Skip(1), (a, b) => new QueryTreeLine(a.X, a.Y, b.X, b.Y)).ToList();

        return input.Route with { Lines = lines, Connection = input.Route.Connection with { Lines = lines } };
    }

    private sealed record Input(QueryTreeLinkRoute Route, long Hub, long Feed, bool IsReverse,
                                double PortX, double PortY, double FeedX, double FeedY, int Direction);
}