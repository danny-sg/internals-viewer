using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreePinnedBand(QueryTreeScene scene, double shiftX, double shiftY)
{
    public QueryTreeScene Scene { get; } = scene;

    public double ShiftX { get; } = shiftX;

    public double ShiftY { get; } = shiftY;

    public QueryTreeScene Tree => field ??= Copy(false);

    public QueryTreeScene Band => field ??= Copy(true);

    private double Jog { get; } = GetJog(scene);

    private static double GetJog(QueryTreeScene scene)
    {
        var bottom = scene.Nodes.Where(n => scene.IsInPinnedBand(n.Y)).Select(n => n.Y + n.Height).DefaultIfEmpty(0).Max();

        return (bottom + scene.PinnedBandHeight) / 2;
    }

    private static bool IsEmpty(QueryTreeLine line) => line.X1 == line.X2 && line.Y1 == line.Y2;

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
            Labels = [.. Scene.Labels.Where(l => Scene.IsInPinnedBand(l.Y + l.Height / 2) == isBand)],
            ValuesHidden = Scene.ValuesHidden,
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
            return isFirstInBand == isBand ? [line] : [];
        }

        var (treeX, treeY, bandX, bandY) = isSecondInBand ? (line.X1, line.Y1, line.X2, line.Y2) : (line.X2, line.Y2, line.X1, line.Y1);

        var jog = Math.Max(bandY, Jog);

        var left = treeX - ShiftX;

        List<QueryTreeLine> pieces = isBand
            ? [line with { X1 = left, Y1 = Math.Max(treeY - ShiftY, Scene.PinnedBandHeight), X2 = left, Y2 = jog },
               line with { X1 = left, Y1 = jog, X2 = bandX, Y2 = jog },
               line with { X1 = bandX, Y1 = jog, X2 = bandX, Y2 = bandY }]
            : [line with { X1 = treeX, Y1 = treeY, X2 = treeX, Y2 = jog + ShiftY }];

        pieces.RemoveAll(IsEmpty);

        if (isSecondInBand)
        {
            return pieces;
        }

        pieces.Reverse();

        return [.. pieces.Select(Flip)];
    }
}
