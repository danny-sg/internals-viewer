using InternalsViewer.UI.Graph.Models;
using Microsoft.Extensions.Logging;
using static InternalsViewer.UI.Graph.Layout.GraphGeometry;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed partial class GraphLinkRefiner
{
    private void UncrossEnds()
    {
        var groups = Routes.SelectMany((r, i) => GetEdgeEnds(r, i))
                           .GroupBy(e => (e.Node, Y: Math.Round(e.Y)))
                           .Where(g => g.Select(e => e.Index).Distinct().Skip(1).Any())
                           .Select(g => g.ToList())
                           .ToList();

        var (tried, swapped) = (0, 0);

        foreach (var group in groups)
        {
            for (var first = 0; first < group.Count; first++)
            {
                for (var second = first + 1; second < group.Count; second++)
                {
                    var (one, other) = (group[first], group[second]);

                    if (one.Index == other.Index || !IsCrossing(Routes[one.Index].Lines, Routes[other.Index].Lines))
                    {
                        continue;
                    }

                    var (route, otherRoute) = (Routes[one.Index], Routes[other.Index]);

                    if (GetMovedEnd(route, one.IsStart, GetEndX(otherRoute, other.IsStart)) is not { } moved
                        || GetMovedEnd(otherRoute, other.IsStart, GetEndX(route, one.IsStart)) is not { } otherMoved)
                    {
                        continue;
                    }

                    tried++;

                    List<GraphLine> occupied = [.. route.Lines, .. otherRoute.Lines];

                    GraphLinkRoute[] placed = [moved, otherMoved];

                    var (_, isSwapped) = TryReplace([route, otherRoute],
                                                    (r, i) => IsSwapClear(r, placed[i], occupied) ? placed[i] : null,
                                                    isNearJunctionKept: true);

                    swapped += isSwapped ? 1 : 0;
                }
            }
        }

        if (IsLogged)
        {
            Logger.LogDebug("Uncross ends: {Tried} crossing pairs tried, {Swapped} swapped", tried, swapped);
        }
    }

    private static IEnumerable<(int Index, long Node, double Y, bool IsStart)> GetEdgeEnds(GraphLinkRoute route, int index)
    {
        var lines = route.Lines;

        if (lines.Count < 2 || lines.Count != route.Connection.Lines.Count)
        {
            yield break;
        }

        if (!IsHorizontal(lines[0]) && IsHorizontal(lines[1]))
        {
            yield return (index, route.Connection.Source, lines[0].Y1, true);
        }

        if (!IsHorizontal(lines[^1]) && IsHorizontal(lines[^2]))
        {
            yield return (index, route.Connection.Target, lines[^1].Y2, false);
        }
    }

    private static double GetEndX(GraphLinkRoute route, bool isStart) => isStart ? route.Lines[0].X1 : route.Lines[^1].X2;

    private static GraphLinkRoute? GetMovedEnd(GraphLinkRoute route, bool isStart, double x)
    {
        var lines = route.Lines.ToList();

        var (end, turn) = isStart ? (0, 1) : (lines.Count - 1, lines.Count - 2);

        lines[end] = lines[end] with { X1 = x, X2 = x };

        lines[turn] = isStart ? lines[turn] with { X1 = x } : lines[turn] with { X2 = x };

        if (GetLength(lines[turn]) <= Tolerance || GetHeading(lines[turn]) != GetHeading(route.Lines[turn]))
        {
            return null;
        }

        var label = route.Label;

        if (label?.Line == route.Lines[end])
        {
            return null;
        }

        if (label?.Line == route.Lines[turn])
        {
            var (low, high) = GetSpan(lines[turn].X1, lines[turn].X2);

            if (label.Value.X < low - Tolerance || label.Value.X + label.Value.Width > high + Tolerance)
            {
                return null;
            }

            label = label.Value with { Line = lines[turn] };
        }

        return route with { Lines = lines, Connection = route.Connection with { Lines = lines }, Label = label };
    }

    private bool IsSwapClear(GraphLinkRoute route, GraphLinkRoute placed, List<GraphLine> occupied)
    {
        var isInside = Router.IsInside(route.Connection);

        return Router.IsClear(placed.Connection,
                              placed.Lines.Where(l => !route.Lines.Contains(l)).SelectMany(l => GetUncovered(l, occupied)),
                              isInside)
               && Router.IsClearAcrossContainers(placed.Connection, GetMovedEnds(route.Lines, placed.Lines), isInside);
    }

    private static IEnumerable<GraphLine> GetUncovered(GraphLine line, List<GraphLine> occupied)
    {
        var isHorizontal = IsHorizontal(line);

        var at = isHorizontal ? line.Y1 : line.X1;

        var (low, high) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

        var covers = occupied.Where(o => IsHorizontal(o) == isHorizontal && Math.Abs((isHorizontal ? o.Y1 : o.X1) - at) < Tolerance)
                             .Select(o => isHorizontal ? GetSpan(o.X1, o.X2) : GetSpan(o.Y1, o.Y2))
                             .OrderBy(s => s.Low);

        var from = low;

        foreach (var (coverLow, coverHigh) in covers)
        {
            if (coverLow > from + Tolerance)
            {
                yield return GetPart(line, isHorizontal, from, Math.Min(coverLow, high));
            }

            from = Math.Max(from, coverHigh);

            if (from >= high - Tolerance)
            {
                yield break;
            }
        }

        yield return GetPart(line, isHorizontal, from, high);
    }

    private static GraphLine GetPart(GraphLine line, bool isHorizontal, double from, double to)
        => isHorizontal ? line with { X1 = from, X2 = to } : line with { Y1 = from, Y2 = to };

    private static bool IsCrossing(IReadOnlyList<GraphLine> lines, IReadOnlyList<GraphLine> others)
        => lines.Any(l => others.Any(o => IsCrossing(l, o)));

    private static bool IsCrossing(GraphLine line, GraphLine other)
    {
        if (IsHorizontal(line) == IsHorizontal(other))
        {
            return false;
        }

        var (horizontal, vertical) = IsHorizontal(line) ? (line, other) : (other, line);

        return IsBetween(vertical.X1, horizontal.X1, horizontal.X2) && IsBetween(horizontal.Y1, vertical.Y1, vertical.Y2);
    }

    private static bool IsBetween(double value, double first, double second)
        => value > Math.Min(first, second) + Tolerance && value < Math.Max(first, second) - Tolerance;
}
