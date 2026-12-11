using System.Collections.Generic;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

/// <summary>Parallel tracks beside the routed runs of a value</summary>
internal sealed class QueryTreeLaneMap
{
    public IEnumerable<double> Columns => Vertical.Keys;

    public IEnumerable<double> Rows => Horizontal.Keys;

    private Dictionary<double, List<(double Low, double High)>> Horizontal { get; } = [];

    private Dictionary<double, List<(double Low, double High)>> Vertical { get; } = [];

    public static bool IsSameValue(long? from, long? to, QueryTreeConnection other)
        => (from is { } start && (other.From == start || other.To == start))
           || (to is { } end && (other.From == end || other.To == end));

    public void Add(QueryTreeLine line)
    {
        var horizontal = IsHorizontal(line);

        var tracks = horizontal ? Horizontal : Vertical;

        var at = horizontal ? line.Y1 : line.X1;

        var span = horizontal ? GetSpan(line.X1, line.X2) : GetSpan(line.Y1, line.Y2);

        AddTrack(at - QueryTreeLayout.LinkGap);

        AddTrack(at + QueryTreeLayout.LinkGap);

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

    public double GetTravelCost(double x1, double y1, double x2, double y2)
    {
        if (Horizontal.Count == 0 && Vertical.Count == 0)
        {
            return 0;
        }

        var horizontal = Math.Abs(y1 - y2) < Tolerance;

        var (low, high) = horizontal ? GetSpan(x1, x2) : GetSpan(y1, y2);

        var followed = 0d;

        if ((horizontal ? Horizontal : Vertical).TryGetValue(horizontal ? y1 : x1, out var runs))
        {
            foreach (var run in runs)
            {
                followed = Math.Max(followed, Math.Min(high, run.High) - Math.Max(low, run.Low));
            }
        }

        return (high - low - followed) / 2;
    }
}