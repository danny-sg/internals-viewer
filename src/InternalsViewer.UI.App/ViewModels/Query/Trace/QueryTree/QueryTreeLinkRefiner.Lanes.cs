using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed partial class QueryTreeLinkRefiner
{
    internal void AssignLanes()
    {
        for (var index = 0; index < Routes.Count; index++)
        {
            var route = Routes[index];

            if (route.Label is not null)
            {
                continue;
            }

            for (var i = 1; i + 1 < route.Lines.Count; i++)
            {
                if (GetSegment(route.Lines, i) is not { } segment || IsJoined(route, i))
                {
                    continue;
                }

                var line = route.Lines[i];

                if (Links.Spacer.GetChannel(line, !segment.IsVertical) is not { } channel)
                {
                    continue;
                }

                var guides = GetLaneGuides(index, route, line, channel.Low, channel.High);

                Router.Remove(route.Connection);

                var placed = GetLaneRoute(route, segment, guides, channel.Low, channel.High);

                Router.Add(route.Connection, true);

                if (placed is not null)
                {
                    Links.ReplaceRoute(index, placed);

                    route = placed;
                }
            }
        }
    }

    private QueryTreeLinkRoute? GetLaneRoute(QueryTreeLinkRoute route, Segment segment, List<LaneGuide> guides, double low, double high)
    {
        var original = Router.GetCost(route.Connection, route.Lines);

        var best = GetBand(segment.At, guides);

        var movement = double.PositiveInfinity;

        QueryTreeLinkRoute? result = null;

        for (var at = low + QueryTreeRouter.Clearance + LinkGap; at <= high - QueryTreeRouter.Clearance; at += LinkGap)
        {
            var distance = Math.Abs(at - segment.At);

            var band = GetBand(at, guides);

            var order = band.CompareTo(best);

            if (order < 0 || (order == 0 && distance >= movement)
                || !IsArm(segment.From, segment.At, at) || !IsArm(segment.To, segment.At, at))
            {
                continue;
            }

            var moved = GetMoved(route, segment, at);

            var cost = Router.GetCost(route.Connection, moved.Lines);

            if (cost.Crossings > original.Crossings || cost.Cost > original.Cost + Tolerance
                || !IsClear(route, moved, segment, at) || IsNearJunction(route, moved, segment) || IsJoined(moved, segment.Index))
            {
                continue;
            }

            best = band;

            movement = distance;

            result = distance < Tolerance ? null : moved;
        }

        return result;
    }

    private List<LaneGuide> GetLaneGuides(int index, QueryTreeLinkRoute route, QueryTreeLine line, double low, double high)
    {
        var guides = new List<LaneGuide>();

        var horizontal = IsHorizontal(line);

        var span = horizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

        for (var i = 0; i < index; i++)
        {
            var other = Routes[i];

            var rank = GetAffinity(route.Connection, other.Connection);

            if (rank == 0)
            {
                continue;
            }

            foreach (var run in other.Lines)
            {
                var at = GetAt(run);

                if (IsHorizontal(run) != horizontal || at < low || at > high)
                {
                    continue;
                }

                var (start, end) = horizontal ? GetSpan(run.X1, run.X2) : GetSpan(run.Y1, run.Y2);

                var overlap = Math.Min(end, span.High) - Math.Max(start, span.Low);

                if (overlap >= LinkGap)
                {
                    guides.Add(new LaneGuide(at, overlap, rank));
                }
            }
        }

        return guides;
    }

    private int GetAffinity(QueryTreeConnection link, QueryTreeConnection other)
    {
        if (QueryTreeLaneMap.IsSameValue(link.From, link.To, other)
            || (link.From is null && other.From is null && link.Row >= 0 && link.Source == other.Source && link.Row == other.Row)
            || (link.To is null && other.To is null && link.TargetRow >= 0 && link.Target == other.Target && link.TargetRow == other.TargetRow))
        {
            return 3;
        }

        if (link.Source == other.Source || link.Target == other.Target || link.Source == other.Target || link.Target == other.Source)
        {
            return 2;
        }

        var from = Router.GetContainer(link.Source);

        var to = Router.GetContainer(link.Target);

        var first = Router.GetContainer(other.Source);

        var second = Router.GetContainer(other.Target);

        return (from.HasValue && (from == first || from == second)) || (to.HasValue && (to == first || to == second)) ? 1 : 0;
    }

    private static (double Value, double Node, double Container) GetBand(double at, List<LaneGuide> guides)
    {
        var (value, node, container) = (0d, 0d, 0d);

        foreach (var guide in guides)
        {
            var distance = Math.Abs(guide.At - at);

            if (distance < LinkGap - Tolerance)
            {
                continue;
            }

            var score = guide.Overlap / distance;

            switch (guide.Rank)
            {
                case 3: value = Math.Max(value, score); break;
                case 2: node = Math.Max(node, score); break;
                case 1: container = Math.Max(container, score); break;
            }
        }

        return (value, node, container);
    }

    private readonly record struct LaneGuide(double At, double Overlap, int Rank);
}