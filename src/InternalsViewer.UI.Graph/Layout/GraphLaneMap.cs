using InternalsViewer.UI.Graph.Models;
using static InternalsViewer.UI.Graph.Layout.GraphGeometry;

namespace InternalsViewer.UI.Graph.Layout;

internal sealed class GraphLaneMap
{
    public IEnumerable<double> Columns => Vertical.Keys;

    public IEnumerable<double> Rows => Horizontal.Keys;

    public bool IsEmpty => Horizontal.Count == 0 && Vertical.Count == 0;

    private Dictionary<double, List<(double Low, double High)>> Horizontal { get; } = [];

    private Dictionary<double, List<(double Low, double High)>> Vertical { get; } = [];

    public static bool IsSameValue(long? from, long? to, GraphConnection other)
        => (from is { } start && (other.From == start || other.To == start))
           || (to is { } end && (other.From == end || other.To == end));

    public void Add(GraphLine line)
    {
        var horizontal = IsHorizontal(line);

        var tracks = horizontal ? Horizontal : Vertical;

        var at = horizontal ? line.Y1 : line.X1;

        var span = horizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

        AddTrack(at - GraphLayout.LinkGap);

        AddTrack(at + GraphLayout.LinkGap);

        return;

        void AddTrack(double position)
        {
            position = Math.Round(position * 2) / 2;

            if (!tracks.TryGetValue(position, out var runs))
            {
                tracks[position] = runs = [];
            }

            runs.Add(span);
        }
    }

    public static double GetTravelCost(double low, double high, List<(double Low, double High)>? runs)
    {
        var followed = 0d;

        if (runs is not null)
        {
            foreach (var run in runs)
            {
                followed = Math.Max(followed, Math.Min(high, run.High) - Math.Max(low, run.Low));
            }
        }

        return (high - low - followed) / 2;
    }

    public double GetTravelCost(double x1, double y1, double x2, double y2)
    {
        if (IsEmpty)
        {
            return 0;
        }

        var horizontal = Math.Abs(y1 - y2) < Tolerance;

        var (low, high) = horizontal ? GetSpan(x1, x2) : GetSpan(y1, y2);

        return GetTravelCost(low, high, GetRuns(horizontal, horizontal ? y1 : x1));
    }

    public List<(double Low, double High)>? GetRuns(bool isHorizontal, double at)
        => (isHorizontal ? Horizontal : Vertical).GetValueOrDefault(at);
}