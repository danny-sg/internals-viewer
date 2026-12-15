namespace InternalsViewer.UI.Graph.Models;

public sealed class GraphScene(List<GraphNode> nodes,
                               List<GraphLine> lines,
                               List<GraphConnection> connections,
                               GraphHop[] hops,
                               double width,
                               double height)
{
    private const double Tolerance = 0.5;

    public static GraphScene Empty { get; } = new([], [], [], [], 0, 0);

    public List<GraphNode> Nodes { get; } = nodes;

    public List<GraphLine> Lines { get; } = lines;

    public List<GraphConnection> Connections { get; } = connections;

    public GraphHop[] Hops { get; } = hops;

    public double Width { get; } = width;

    public double Height { get; } = height;

    public List<GraphContainer> Containers { get; init; } = [];

    public List<GraphLabel> Labels { get; init; } = [];

    public double BandHeight { get; init; }

    public ReadOnlySpan<GraphHop> GetHops(GraphLine line) => GetHops(Hops, line);

    public static ReadOnlySpan<GraphHop> GetHops(GraphHop[] hops, GraphLine line)
    {
        if (Math.Abs(line.Y1 - line.Y2) >= Tolerance || hops.Length == 0)
        {
            return [];
        }

        var (left, right) = (Math.Min(line.X1, line.X2), Math.Max(line.X1, line.X2));

        var (low, high) = (0, hops.Length);

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (hops[middle].Y < line.Y1 - Tolerance)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        while (low < hops.Length && hops[low].Y <= line.Y1 + Tolerance && hops[low].Left < left)
        {
            low++;
        }

        var end = low;

        while (end < hops.Length && hops[end].Y <= line.Y1 + Tolerance && hops[end].Right <= right)
        {
            end++;
        }

        return hops.AsSpan(low, end - low);
    }
}
