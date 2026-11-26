using System;
using System.Collections.Generic;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed class CompilationTreeScene(List<CompilationTreeBox> boxes,
                                         List<CompilationTreeLine> lines,
                                         List<CompilationTreeConnection> connections,
                                         CompilationTreeHop[] hops,
                                         double width,
                                         double height,
                                         int focus)
{
    private const double Tolerance = 0.5;

    public static CompilationTreeScene Empty { get; } = new([], [], [], [], 0, 0, -1);

    public List<CompilationTreeBox> Boxes { get; } = boxes;

    public List<CompilationTreeLine> Lines { get; } = lines;

    public List<CompilationTreeConnection> Connections { get; } = connections;

    public CompilationTreeHop[] Hops { get; } = hops;

    public double Width { get; } = width;

    public double Height { get; } = height;

    public int Focus { get; } = focus;

    public List<CompilationTreePanel> Panels { get; init; } = [];

    public List<CompilationTreeContainer> Containers { get; init; } = [];

    public List<CompilationTreeLabel> Labels { get; init; } = [];

    public IReadOnlySet<long> ValuesHidden { get; init; } = new HashSet<long>();

    public CompilationTreeLineage Lineage { get; init; } = CompilationTreeLineage.Empty;

    public ReadOnlySpan<CompilationTreeHop> GetHops(CompilationTreeLine line)
    {
        if (Math.Abs(line.Y1 - line.Y2) >= Tolerance || Hops.Length == 0)
        {
            return [];
        }

        var (left, right) = (Math.Min(line.X1, line.X2), Math.Max(line.X1, line.X2));

        var (low, high) = (0, Hops.Length);

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (Hops[middle].Y < line.Y1 - Tolerance)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        while (low < Hops.Length && Hops[low].Y <= line.Y1 + Tolerance && Hops[low].Left < left)
        {
            low++;
        }

        var end = low;

        while (end < Hops.Length && Hops[end].Y <= line.Y1 + Tolerance && Hops[end].Right <= right)
        {
            end++;
        }

        return Hops.AsSpan(low, end - low);
    }
}
