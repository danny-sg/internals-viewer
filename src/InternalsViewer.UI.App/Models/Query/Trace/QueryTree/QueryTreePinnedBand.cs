using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreePinnedBand(QueryTreeScene scene, double shiftX, double shiftY)
{
    private const double MinimumRun = 12;

    public QueryTreeScene Scene { get; } = scene;

    public double ShiftX { get; } = shiftX;

    public double ShiftY { get; } = shiftY;

    public QueryTreeScene Tree => field ??= Copy(false);

    public QueryTreeScene Band => field ??= Copy(true);

    private double Jog { get; } = GetJog(scene);

    private Dictionary<(double X, double Y), double> Turns => field ??= GetTurns();

    private static double GetJog(QueryTreeScene scene)
    {
        var bottom = scene.Nodes.Where(n => scene.IsInPinnedBand(n.Y)).Select(n => n.Y + n.Height).DefaultIfEmpty(0).Max();

        return (bottom + scene.PinnedBandHeight) / 2;
    }

    private static bool IsEmpty(QueryTreeLine line) => line.X1 == line.X2 && line.Y1 == line.Y2;

    private static bool IsHorizontal(QueryTreeLine line) => line.Y1 == line.Y2;

    private static QueryTreeLine Flip(QueryTreeLine line) => line with { X1 = line.X2, Y1 = line.Y2, X2 = line.X1, Y2 = line.Y1 };

    private QueryTreeScene Copy(bool isBand)
    {
        var lines = Scene.Lines.SelectMany(l => GetLines(l, isBand)).ToList();

        var connections = Scene.Connections.Select(c => c with { Lines = [.. c.Lines.SelectMany(l => GetLines(l, isBand))] })
                                           .Where(c => c.Lines.Count > 0)
                                           .ToList();

        return new QueryTreeScene([.. Scene.Nodes.Where(n => Scene.IsInPinnedBand(n.Y) == isBand)],
                                  lines,
                                  connections,
                                  Scene.Hops,
                                  Scene.Width,
                                  Scene.Height,
                                  Scene.Focus)
        {
            Containers = [.. Scene.Containers.Where(c => Scene.IsInPinnedBand(c.Y) == isBand)],
            Labels = GetLabels(isBand),
            IsValueVisible = Scene.IsValueVisible,
            Lineage = Scene.Lineage,
            Branches = Scene.Branches,
            Links = Scene.Links,
            PinnedBandHeight = Scene.PinnedBandHeight
        };
    }

    private List<QueryTreeLine> GetLines(QueryTreeLine line, bool isBand)
    {
        var (isFirstInBand, isSecondInBand) = (Scene.IsInPinnedBand(line.Y1), Scene.IsInPinnedBand(line.Y2));

        if (isFirstInBand == isSecondInBand)
        {
            return isFirstInBand != isBand ? [] : isBand ? [MoveEnds(line)] : [line];
        }

        var (treeX, treeY, bandX, bandY) = isSecondInBand ? (line.X1, line.Y1, line.X2, line.Y2) : (line.X2, line.Y2, line.X1, line.Y1);

        var jog = Math.Max(bandY, Jog);

        var left = treeX - ShiftX;

        var turn = Turns.GetValueOrDefault((bandX, bandY), bandX);

        List<QueryTreeLine> pieces = isBand
            ? [line with { X1 = left, Y1 = Math.Max(treeY - ShiftY, Scene.PinnedBandHeight), X2 = left, Y2 = jog },
               line with { X1 = left, Y1 = jog, X2 = turn, Y2 = jog },
               line with { X1 = turn, Y1 = jog, X2 = turn, Y2 = bandY }]
            : [line with { X1 = treeX, Y1 = treeY, X2 = treeX, Y2 = jog + ShiftY }];

        pieces.RemoveAll(IsEmpty);

        if (isSecondInBand)
        {
            return pieces;
        }

        pieces.Reverse();

        return [.. pieces.Select(Flip)];
    }

    private QueryTreeLine MoveEnds(QueryTreeLine line)
        => IsHorizontal(line)
            ? line with
            {
                X1 = Turns.GetValueOrDefault((line.X1, line.Y1), line.X1),
                X2 = Turns.GetValueOrDefault((line.X2, line.Y2), line.X2)
            }
            : line;

    private List<QueryTreeLabel> GetLabels(bool isBand)
    {
        var labels = new List<QueryTreeLabel>();

        foreach (var label in Scene.Labels)
        {
            if (Scene.IsInPinnedBand(label.Y + label.Height / 2) != isBand)
            {
                continue;
            }

            if (!isBand || label.Line is not { } line)
            {
                labels.Add(label);
            }
            else if (GetBandLabel(label, line) is { } moved)
            {
                labels.Add(moved);
            }
        }

        return labels;
    }

    private QueryTreeLabel? GetBandLabel(QueryTreeLabel label, QueryTreeLine line)
    {
        if (!IsHorizontal(line))
        {
            var (x, y) = Scene.IsInPinnedBand(line.Y2) ? (line.X2, line.Y2) : (line.X1, line.Y1);

            return label with { X = label.X + Turns.GetValueOrDefault((x, y), x) - x };
        }

        var moved = MoveEnds(line);

        if (moved == line)
        {
            return label;
        }

        return Math.Abs(moved.X2 - moved.X1) < label.Width
            ? null
            : label with { X = label.X + (moved.X1 + moved.X2 - line.X1 - line.X2) / 2 };
    }

    private Dictionary<(double X, double Y), double> GetTurns()
    {
        var turns = new Dictionary<(double X, double Y), double>();

        foreach (var connection in Scene.Connections)
        {
            var lines = connection.Lines;

            for (var i = 0; i < lines.Count; i++)
            {
                var (isFirstInBand, isSecondInBand) = (Scene.IsInPinnedBand(lines[i].Y1), Scene.IsInPinnedBand(lines[i].Y2));

                if (isFirstInBand == isSecondInBand)
                {
                    continue;
                }

                var (x, y) = isSecondInBand ? (lines[i].X2, lines[i].Y2) : (lines[i].X1, lines[i].Y1);

                QueryTreeLine? run = isSecondInBand && i == lines.Count - 2 ? lines[^1]
                    : isFirstInBand && i == 1 ? Flip(lines[0])
                    : null;

                var turn = run is { } along && IsHorizontal(along) && (along.X1, along.Y1) == (x, y) ? GetTurn(x, along.X2) : x;

                turns[(x, y)] = Math.Max(turns.GetValueOrDefault((x, y), turn), turn);
            }
        }

        return turns;
    }

    private double GetTurn(double x, double far)
    {
        var turn = Math.Max(x - ShiftX, far + MinimumRun);

        return far < x && turn < x ? turn : x;
    }
}
