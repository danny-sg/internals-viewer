using System;
using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeRouter(IReadOnlyList<CompilationTreeBox> boxes, double laneGap)
{
    public const double Clearance = 6;

    private const int LaneCount = 4;

    private const double RegionMargin = 120;

    private const int MaximumRegionTries = 2;

    private const double BendCost = 30;

    private const double OverlapCost = 100;

    private const double AvoidingCrossingCost = 400;

    private const double CrossingCost = 16;

    private const double Tolerance = 0.5;

    private const int MaximumExpansions = 30_000;

    private const int AvoidingExpansions = 2_000;

    private const double EstimateWeight = 2;

    private const double AvoidingEstimateWeight = 1;

    private const int Horizontal = 0;

    private const int Vertical = 1;

    private const int DirectionCount = 2;

    private IReadOnlyList<CompilationTreeBox> Boxes { get; } = boxes;

    private double LaneGap { get; } = laneGap;

    private List<CompilationTreeLine> HorizontalLines { get; } = [];

    private List<CompilationTreeLine> VerticalLines { get; } = [];

    private double Crossing { get; set; } = AvoidingCrossingCost;

    public void Add(IEnumerable<CompilationTreeLine> lines)
    {
        foreach (var line in lines)
        {
            if (IsHorizontal(line))
            {
                HorizontalLines.Add(line);
            }
            else
            {
                VerticalLines.Add(line);
            }
        }

        HorizontalLines.Sort((a, b) => a.Y1.CompareTo(b.Y1));

        VerticalLines.Sort((a, b) => a.X1.CompareTo(b.X1));
    }

    public List<CompilationTreeLine>? Route(CompilationTreeBox source, double fromY, CompilationTreeBox target, double toY)
    {
        if (ReferenceEquals(source, target))
        {
            return null;
        }

        for (var attempt = 0; attempt <= MaximumRegionTries; attempt++)
        {
            var isAvoiding = attempt == 0;

            var margin = RegionMargin * (isAvoiding ? MaximumRegionTries : 1 << (attempt - 1));

            Crossing = isAvoiding ? AvoidingCrossingCost : CrossingCost;

            var region = new Area(Math.Max(0, Math.Min(source.X, target.X) - margin),
                                  Math.Max(0, Math.Min(source.Y, target.Y) - margin),
                                  Math.Max(source.X + source.Width, target.X + target.Width) + margin,
                                  Math.Max(source.Y + source.Height, target.Y + target.Height) + margin);

            var grid = new Grid(this, region, source, fromY, target, toY);

            var route = isAvoiding
                ? grid.Search(AvoidingExpansions, AvoidingEstimateWeight)
                : grid.Search(MaximumExpansions, EstimateWeight);

            if (route is not null)
            {
                return route;
            }
        }

        return null;
    }

    private static bool IsHorizontal(CompilationTreeLine line) => Math.Abs(line.Y1 - line.Y2) < Tolerance;

    private static double Round(double value) => Math.Round(value * 2) / 2;

    private static Area Inflate(CompilationTreeBox box)
        => new(box.X - Clearance, box.Y - Clearance, box.X + box.Width + Clearance, box.Y + box.Height + Clearance);

    private double GetPenalty(double x1, double y1, double x2, double y2)
    {
        var isHorizontal = Math.Abs(y1 - y2) < Tolerance;

        var (low, high) = isHorizontal ? GetSpan(x1, x2) : GetSpan(y1, y2);

        var at = isHorizontal ? y1 : x1;

        var parallel = isHorizontal ? HorizontalLines : VerticalLines;

        var penalty = 0d;

        for (var index = FindFirst(parallel, at - 1, isHorizontal); index < parallel.Count; index++)
        {
            var line = parallel[index];

            var position = isHorizontal ? line.Y1 : line.X1;

            if (position > at + 1)
            {
                break;
            }

            var (start, end) = isHorizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

            var shared = Math.Min(end, high) - Math.Max(start, low);

            if (shared > 0)
            {
                penalty += shared * OverlapCost;
            }
        }

        var across = isHorizontal ? VerticalLines : HorizontalLines;

        for (var index = FindFirst(across, low + Tolerance, !isHorizontal); index < across.Count; index++)
        {
            var line = across[index];

            var position = isHorizontal ? line.X1 : line.Y1;

            if (position >= high - Tolerance)
            {
                break;
            }

            var (start, end) = isHorizontal ? GetSpan(line.Y1, line.Y2) : GetSpan(line.X1, line.X2);

            if (at > start + Tolerance && at < end - Tolerance)
            {
                penalty += Crossing;
            }
        }

        return penalty;
    }

    private static (double Low, double High) GetSpan(double first, double second) => (Math.Min(first, second), Math.Max(first, second));

    private static int FindFirst(List<CompilationTreeLine> lines, double value, bool isByY)
    {
        var low = 0;

        var high = lines.Count;

        while (low < high)
        {
            var middle = (low + high) / 2;

            var position = isByY ? lines[middle].Y1 : lines[middle].X1;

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

    private readonly record struct Area(double Left, double Top, double Right, double Bottom)
    {
        public bool Intersects(Area other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

        public bool Contains(double x, double y) => x > Left && x < Right && y > Top && y < Bottom;
    }

    private readonly record struct Port(int Column, int Row, double EdgeX, double EdgeY);

    private sealed class Grid
    {
        public Grid(CompilationTreeRouter router,
                    Area region,
                    CompilationTreeBox source,
                    double fromY,
                    CompilationTreeBox target,
                    double toY)
        {
            Router = router;

            Obstacles = [.. router.Boxes.Select(Inflate).Where(region.Intersects)];

            var xs = new List<double> { region.Left, region.Right };

            var ys = new List<double> { region.Top, region.Bottom, Round(fromY), Round(toY) };

            foreach (var obstacle in Obstacles)
            {
                for (var lane = 0; lane < LaneCount; lane++)
                {
                    var offset = lane * router.LaneGap;

                    xs.Add(obstacle.Left - offset);

                    xs.Add(obstacle.Right + offset);

                    ys.Add(obstacle.Top - offset);

                    ys.Add(obstacle.Bottom + offset);
                }
            }

            Xs = GetCoordinates(xs, region.Left, region.Right);

            Ys = GetCoordinates(ys, region.Top, region.Bottom);

            foreach (var obstacle in Obstacles)
            {
                Block(obstacle);
            }

            Starts = GetPorts(source, fromY);

            Ends = GetPorts(target, toY);
        }

        private CompilationTreeRouter Router { get; }

        private List<Area> Obstacles { get; }

        private double[] Xs { get; }

        private double[] Ys { get; }

        private HashSet<int> HorizontalBlocked { get; } = [];

        private HashSet<int> VerticalBlocked { get; } = [];

        private List<Port> Starts { get; }

        private List<Port> Ends { get; }

        private double Weight { get; set; }

        public List<CompilationTreeLine>? Search(int maximumExpansions, double weight)
        {
            Weight = weight;

            if (Starts.Count == 0 || Ends.Count == 0)
            {
                return null;
            }

            var costs = new Dictionary<int, double>();

            var previous = new Dictionary<int, int>();

            var queue = new PriorityQueue<int, double>();

            var origins = new Dictionary<int, Port>();

            foreach (var start in Starts)
            {
                var state = GetState(start.Column, start.Row, Horizontal);

                var cost = Math.Abs(Xs[start.Column] - start.EdgeX)
                           + Router.GetPenalty(start.EdgeX, start.EdgeY, Xs[start.Column], start.EdgeY);

                if (!costs.TryGetValue(state, out var known) || cost < known)
                {
                    costs[state] = cost;

                    origins[state] = start;

                    queue.Enqueue(state, cost + GetEstimate(start.Column, start.Row));
                }
            }

            var expansions = 0;

            while (queue.TryDequeue(out var state, out _) && expansions++ < maximumExpansions)
            {
                var (column, row, direction) = GetParts(state);

                var cost = costs[state];

                if (Ends.FindIndex(e => e.Column == column && e.Row == row) is >= 0 and var found)
                {
                    return Build(state, previous, origins, Ends[found]);
                }

                foreach (var (nextColumn, nextRow, moveDirection) in GetMoves(column, row))
                {
                    var length = Math.Abs(Xs[nextColumn] - Xs[column]) + Math.Abs(Ys[nextRow] - Ys[row]);

                    var next = GetState(nextColumn, nextRow, moveDirection);

                    var isVerticalEnd = moveDirection == Vertical && Ends.Exists(e => e.Column == nextColumn && e.Row == nextRow);

                    var nextCost = cost
                                   + length
                                   + (moveDirection != direction ? BendCost : 0)
                                   + Router.GetPenalty(Xs[column], Ys[row], Xs[nextColumn], Ys[nextRow])
                                   + (isVerticalEnd ? BendCost : 0);

                    if (costs.TryGetValue(next, out var known) && known <= nextCost)
                    {
                        continue;
                    }

                    costs[next] = nextCost;

                    previous[next] = state;

                    queue.Enqueue(next, nextCost + GetEstimate(nextColumn, nextRow));
                }
            }

            return null;
        }

        private static double[] GetCoordinates(List<double> values, double low, double high)
        {
            var sorted = values.Select(Round).Where(v => v >= low && v <= high).Order().ToList();

            var coordinates = new List<double>(sorted.Count);

            foreach (var value in sorted)
            {
                if (coordinates.Count == 0 || value - coordinates[^1] > Tolerance)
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
                    HorizontalBlocked.Add(GetCell(column, row));
                }
            }

            for (var column = firstColumn; column <= lastColumn; column++)
            {
                for (var row = Math.Max(0, firstRow - 1); row <= lastRow && row + 1 < Ys.Length; row++)
                {
                    VerticalBlocked.Add(GetCell(column, row));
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

        private List<Port> GetPorts(CompilationTreeBox box, double y)
        {
            var ports = new List<Port>();

            var row = FindNearest(Ys, y);

            if (row < 0)
            {
                return ports;
            }

            var right = box.X + box.Width;

            foreach (var (edge, outside) in new[] { (right, right + Clearance), (box.X, box.X - Clearance) })
            {
                var column = FindNearest(Xs, outside);

                if (column >= 0 && !Obstacles.Exists(o => o.Contains(Xs[column], Ys[row])))
                {
                    ports.Add(new Port(column, row, edge, Ys[row]));
                }
            }

            return ports;
        }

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

        private IEnumerable<(int Column, int Row, int Direction)> GetMoves(int column, int row)
        {
            if (column + 1 < Xs.Length && !HorizontalBlocked.Contains(GetCell(column, row)))
            {
                yield return (column + 1, row, Horizontal);
            }

            if (column > 0 && !HorizontalBlocked.Contains(GetCell(column - 1, row)))
            {
                yield return (column - 1, row, Horizontal);
            }

            if (row + 1 < Ys.Length && !VerticalBlocked.Contains(GetCell(column, row)))
            {
                yield return (column, row + 1, Vertical);
            }

            if (row > 0 && !VerticalBlocked.Contains(GetCell(column, row - 1)))
            {
                yield return (column, row - 1, Vertical);
            }
        }

        private double GetEstimate(int column, int row)
            => Weight * Ends.Min(e => Math.Abs(Xs[e.Column] - Xs[column]) + Math.Abs(Ys[e.Row] - Ys[row]));

        private int GetCell(int column, int row) => column * Ys.Length + row;

        private int GetState(int column, int row, int direction) => GetCell(column, row) * DirectionCount + direction;

        private (int Column, int Row, int Direction) GetParts(int state)
        {
            var point = state / DirectionCount;

            return (point / Ys.Length, point % Ys.Length, state % DirectionCount);
        }

        private List<CompilationTreeLine> Build(int state,
                                                Dictionary<int, int> previous,
                                                Dictionary<int, Port> origins,
                                                Port end)
        {
            var points = new List<(double X, double Y)> { (end.EdgeX, end.EdgeY) };

            var current = state;

            while (true)
            {
                var (column, row, _) = GetParts(current);

                points.Add((Xs[column], Ys[row]));

                if (!previous.TryGetValue(current, out var before))
                {
                    break;
                }

                current = before;
            }

            var start = origins[current];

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

            return [.. corners.Zip(corners.Skip(1))
                              .Where(p => Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y) > Tolerance)
                              .Select(p => new CompilationTreeLine(p.First.X, p.First.Y, p.Second.X, p.Second.Y, false))];
        }
    }
}
