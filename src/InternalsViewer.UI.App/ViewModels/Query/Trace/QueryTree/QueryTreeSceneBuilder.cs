using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeGeometry;
using static InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree.QueryTreeLayout;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeSceneBuilder(List<QueryTreeNode> nodes)
{
    private const int MaximumHopRun = 1;

    private const double JunctionClearance = 4;

    public List<QueryTreeNode> Nodes { get; } = nodes;

    public List<QueryTreeLine> Lines { get; } = [];

    public List<QueryTreeConnection> Connections { get; } = [];

    public List<QueryTreeLabel> Labels { get; } = [];

    public Dictionary<long, QueryTreeContainer> Containers { get; } = [];

    public List<(long Left, long Right)> Splits { get; init; } = [];

    public void Clear()
    {
        Lines.Clear();

        Labels.Clear();

        Connections.Clear();
    }

    public void SetContainers(bool isFinal = false)
    {
        Containers.Clear();

        foreach (var members in Nodes.Where(n => n.Container is not null).GroupBy(n => n.Container!.Value))
        {
            Containers[members.Key] = CreateContainer(members, false);
        }

        foreach (var members in Nodes.Where(n => n.Panel is not null).GroupBy(n => n.Panel!.Value))
        {
            Containers.TryAdd(members.Key, CreateContainer(members, true));
        }

        foreach (var (left, right) in Splits)
        {
            JoinSplit(left, right);
        }

        if (isFinal && Containers.Count > 0)
        {
            ClearJunctions();
        }
    }

    public QueryTreeArea GetBounds(List<QueryTreeNode> members)
    {
        var ids = members.Select(n => n.Id).ToHashSet();

        var lines = Connections.Where(c => ids.Contains(c.Source) && ids.Contains(c.Target)).SelectMany(c => c.Lines).ToList();

        var xs = members.SelectMany(n => new[] { n.X, n.X + n.Width }).Concat(lines.SelectMany(l => new[] { l.X1, l.X2 })).ToList();

        var ys = members.SelectMany(n => new[] { n.Y, n.Y + n.Height }).Concat(lines.SelectMany(l => new[] { l.Y1, l.Y2 })).ToList();

        return new(xs.Min() - PanelPadding, ys.Min() - PanelPadding, xs.Max() + PanelPadding, ys.Max() + PanelPadding);
    }

    public QueryTreeScene Build(double width,
                                double height,
                                int focus,
                                QueryTreeLineage lineage,
                                HashSet<QueryTreeConnection> links,
                                List<QueryTreeEdge> branches,
                                List<QueryTreeEdge> nodeLinks,
                                double pinnedBandHeight = 0)
    {
        var right = Lines.Select(l => Math.Max(l.X1, l.X2))
                         .Concat(Nodes.Select(n => n.X + n.Width))
                         .DefaultIfEmpty(0)
                         .Max() + Margin;

        var bottom = Lines.Select(l => Math.Max(l.Y1, l.Y2)).DefaultIfEmpty(0).Max() + Margin;

        foreach (var container in Containers.Values)
        {
            right = Math.Max(right, container.X + container.Width + Margin);
            bottom = Math.Max(bottom, container.Y + container.Height + Margin);
        }

        return new QueryTreeScene(Nodes,
                                  Lines,
                                  Connections,
                                  GetHops(links),
                                  Math.Max(width, right),
                                  Math.Max(height, bottom),
                                  focus)
        {
            Containers = [.. Containers.Values],
            Labels = [.. Labels],
            Lineage = lineage,
            Branches = branches,
            Links = nodeLinks,
            PinnedBandHeight = pinnedBandHeight
        };
    }

    private QueryTreeContainer CreateContainer(IGrouping<long, QueryTreeNode> members, bool isPanel)
    {
        var (left, top, right, bottom) = GetBounds([.. members]);

        var header = members.FirstOrDefault(n => n.Operator is not null);

        var root = members.FirstOrDefault(n => n.Id == members.Key);

        return new QueryTreeContainer(members.Key,
                                      left,
                                      top,
                                      right - left,
                                      bottom - top,
                                      header?.Operator,
                                      header?.OperatorIcon,
                                      root?.ExpandAll,
                                      root?.CollapseAll,
                                      root?.ToggleContainer,
                                      root?.IsContainerCollapsed == true,
                                      isPanel,
                                      isPanel ? null : root?.ContainerColour,
                                      root?.OpenContainerTab,
                                      root?.IsContainerInTab == true,
                                      isPanel ? null : root?.ContainerBadge,
                                      isPanel ? null : root?.ContainerWatch);
    }

    private void JoinSplit(long left, long right)
    {
        if (!Containers.TryGetValue(left, out var first) || !Containers.TryGetValue(right, out var second))
        {
            return;
        }

        var top = Math.Min(first.Y, second.Y);

        var bottom = Math.Max(first.Y + first.Height, second.Y + second.Height);

        var seam = first.X + first.Width;

        var start = Math.Min(second.X, seam);

        var end = second.X + second.Width;

        Containers[left] = first with { Y = top, Height = bottom - top, HeaderWidth = end - first.X };

        Containers[right] = second with
        {
            X = start,
            Y = top,
            Width = end - start,
            Height = bottom - top,
            IsSubHeader = first.Operator is not null
        };
    }

    private void ClearJunctions()
    {
        var horizontal = Lines.Where(l => IsHorizontal(l) && GetLength(l) > Tolerance).ToLookup(l => l.Y1);

        var vertical = Lines.Where(l => !IsHorizontal(l) && GetLength(l) > Tolerance).ToLookup(l => l.X1);

        var zones = new HashSet<QueryTreeArea>();

        foreach (var line in Lines.Where(l => GetLength(l) > Tolerance))
        {
            AddJunction(line.X1, line.Y1, IsHorizontal(line));
            AddJunction(line.X2, line.Y2, IsHorizontal(line));
        }

        var keys = Containers.Keys.ToArray();

        bool changed;

        do
        {
            changed = false;

            foreach (var key in keys)
            {
                var container = Containers[key];

                var bounds = QueryTreeGeometry.GetBounds(container);

                var area = bounds;

                foreach (var zone in zones)
                {
                    if (area.Intersects(zone))
                    {
                        area = new(Math.Min(area.Left, zone.Left), Math.Min(area.Top, zone.Top),
                                   Math.Max(area.Right, zone.Right), Math.Max(area.Bottom, zone.Bottom));
                    }
                }

                if (area != bounds)
                {
                    Containers[key] = container with { X = area.Left, Y = area.Top, Width = area.Right - area.Left, Height = area.Bottom - area.Top };
                    changed = true;
                }
            }

            if (changed)
            {
                foreach (var (left, right) in Splits)
                {
                    JoinSplit(left, right);
                }
            }
        } while (changed);

        void AddJunction(double x, double y, bool isHorizontal)
        {
            var touches = isHorizontal ? vertical[x].Any(l => y >= Math.Min(l.Y1, l.Y2) && y <= Math.Max(l.Y1, l.Y2))
                                       : horizontal[y].Any(l => x >= Math.Min(l.X1, l.X2) && x <= Math.Max(l.X1, l.X2));

            if (touches)
            {
                zones.Add(new(x - JunctionClearance, y - JunctionClearance, x + JunctionClearance, y + JunctionClearance));
            }
        }
    }

    private static (long X, long Y) GetPoint(double x, double y) => ((long)Math.Round(x * 2), (long)Math.Round(y * 2));

    private static bool IsShared(QueryTreeConnection first, QueryTreeConnection second, HashSet<QueryTreeConnection> links)
        => first.IsSameTarget(second)
           || (first.Source == second.Source && first.Row == second.Row && !links.Contains(first) && !links.Contains(second));

    private QueryTreeHop[] GetHops(HashSet<QueryTreeConnection> links)
    {
        var horizontal = new List<(QueryTreeLine Line, QueryTreeConnection Connection)>();

        var vertical = new List<(QueryTreeLine Line, QueryTreeConnection Connection)>();

        foreach (var connection in Connections)
        {
            foreach (var line in connection.Lines)
            {
                (IsHorizontal(line) ? horizontal : vertical).Add((line, connection));
            }
        }

        var junctions = Connections.SelectMany(c => c.Lines)
                                   .SelectMany(l => new[] { GetPoint(l.X1, l.Y1), GetPoint(l.X2, l.Y2) })
                                   .ToHashSet();

        var crossings = new HashSet<(double X, double Y)>();

        foreach (var (line, connection) in horizontal)
        {
            var (left, right) = GetSpan(line.X1, line.X2);

            foreach (var (across, other) in vertical)
            {
                var (top, bottom) = GetSpan(across.Y1, across.Y2);

                var isCrossing = across.X1 > left + QueryTreeHop.Radius
                                 && across.X1 < right - QueryTreeHop.Radius
                                 && line.Y1 > top + Tolerance
                                 && line.Y1 < bottom - Tolerance;

                if (isCrossing && !IsShared(connection, other, links) && !junctions.Contains(GetPoint(across.X1, line.Y1)))
                {
                    crossings.Add((across.X1, line.Y1));
                }
            }
        }

        var ends = Connections.SelectMany(c => c.Lines)
                              .SelectMany(l => new[] { (X: l.X1, Y: l.Y1), (X: l.X2, Y: l.Y2) })
                              .ToLookup(e => GetPoint(e.X, e.Y).Y, e => e.X);

        return GetRuns([.. crossings.OrderBy(c => c.Y).ThenBy(c => c.X)], ends);
    }

    private static QueryTreeHop[] GetRuns(List<(double X, double Y)> crossings, ILookup<long, double> ends)
    {
        var hops = new List<QueryTreeHop>();

        var start = 0;

        while (start < crossings.Count)
        {
            var end = start + 1;

            while (end < crossings.Count && IsInRun(crossings[end - 1], crossings[end], end - start > MaximumHopRun, ends))
            {
                end++;
            }

            if (end - start > MaximumHopRun)
            {
                hops.Add(GetStep(crossings[start], crossings[end - 1], end - start, ends));
            }
            else
            {
                for (var index = start; index < end; index++)
                {
                    var (x, y) = crossings[index];

                    hops.Add(new QueryTreeHop(x - QueryTreeHop.Radius, x + QueryTreeHop.Radius, y));
                }
            }

            start = end;
        }

        return [.. hops];
    }

    private static QueryTreeHop GetStep((double X, double Y) first,
                                        (double X, double Y) last,
                                        int crossingCount,
                                        ILookup<long, double> ends)
    {
        var (left, right) = (first.X - QueryTreeHop.Lead, last.X + QueryTreeHop.Lead);

        foreach (var x in ends[GetPoint(first.X, first.Y).Y])
        {
            if (x < first.X)
            {
                left = Math.Max(left, x);
            }
            else if (x > last.X)
            {
                right = Math.Min(right, x);
            }
        }

        return new QueryTreeHop(left, right, first.Y, crossingCount);
    }

    private static bool IsInRun((double X, double Y) previous, (double X, double Y) next, bool isStep, ILookup<long, double> ends)
    {
        var reach = isStep ? QueryTreeHop.Lead + 2 * QueryTreeHop.Radius : LinkGap;

        if (Math.Abs(previous.Y - next.Y) >= Tolerance || next.X - previous.X > reach + Tolerance)
        {
            return false;
        }

        return !ends[GetPoint(previous.X, previous.Y).Y].Any(x => x > previous.X && x < next.X);
    }
}
