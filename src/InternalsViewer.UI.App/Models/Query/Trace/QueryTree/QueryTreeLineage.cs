using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeLineage(IReadOnlyDictionary<long, IReadOnlyList<long>> Sources,
                                      IReadOnlyDictionary<long, IReadOnlyList<long>> Via)
{
    public static QueryTreeLineage Empty { get; } = new(new Dictionary<long, IReadOnlyList<long>>(),
                                                        new Dictionary<long, IReadOnlyList<long>>());

    public IReadOnlySet<long> Flowing { get; init; } = new HashSet<long>();

    public List<long> Updated { get; init; } = [];

    public HashSet<long> GetRoute(long start)
    {
        var uses = Sources.SelectMany(s => s.Value.Select(v => (Source: v, Node: s.Key))).ToLookup(p => p.Source, p => p.Node);

        var route = new HashSet<long> { start };

        Walk(start, n => Sources.GetValueOrDefault(n) ?? [], route);

        Walk(start, n => uses[n], route);

        foreach (var node in route.ToList())
        {
            if (Via.TryGetValue(node, out var via))
            {
                route.UnionWith(via);
            }
        }

        return route;
    }

    public HashSet<long> GetVia(IReadOnlySet<long> route)
        => [.. route.Where(Via.ContainsKey).SelectMany(n => Via[n])];

    public HashSet<long> GetSourced(IReadOnlySet<long> route, IReadOnlyList<QueryTreeNode> nodes)
    {
        var held = new HashSet<long>();

        foreach (var node in nodes)
        {
            if (node.IsHeld && route.Contains(node.Id))
            {
                held.Add(node.Id);
            }

            foreach (var row in node.Rows)
            {
                if (row is { IsHeld: true, Node: { } rowNode } && route.Contains(rowNode))
                {
                    held.Add(rowNode);
                }
            }
        }

        var sourced = new HashSet<long>();

        foreach (var node in held)
        {
            var ancestors = new HashSet<long>();

            Walk(node, n => Sources.GetValueOrDefault(n) ?? [], ancestors);

            if (!ancestors.Overlaps(held))
            {
                sourced.UnionWith(ancestors.Where(route.Contains));
            }
        }

        return sourced;
    }

    public HashSet<(long From, long To)> GetNodeFlows(IReadOnlyList<QueryTreeNode> nodes) => GetNodeFlows(nodes, false);

    public HashSet<(long From, long To)> GetFlowingNodeFlows(IReadOnlyList<QueryTreeNode> nodes) => GetNodeFlows(nodes, true);

    private HashSet<(long From, long To)> GetNodeFlows(IReadOnlyList<QueryTreeNode> nodes, bool isFlowingOnly)
    {
        var flows = new HashSet<(long From, long To)>();

        var owners = nodes.ToDictionary(n => n.Id, n => n.Id);

        foreach (var node in nodes)
        {
            foreach (var row in node.Rows)
            {
                if (row.Node is { } rowNode)
                {
                    owners.TryAdd(rowNode, node.Id);
                }
            }
        }

        foreach (var (node, sources) in Sources.Concat(Via))
        {
            if (isFlowingOnly && !Flowing.Contains(node))
            {
                continue;
            }

            foreach (var source in sources)
            {
                if (owners.TryGetValue(node, out var target) && owners.TryGetValue(source, out var from) && target != from)
                {
                    flows.Add((from, target));
                }
            }
        }

        return flows;
    }

    private static void Walk(long start, Func<long, IEnumerable<long>> next, HashSet<long> route)
    {
        var seen = new HashSet<long> { start };

        var pending = new Stack<long>();

        pending.Push(start);

        while (pending.TryPop(out var node))
        {
            foreach (var other in next(node))
            {
                if (seen.Add(other))
                {
                    route.Add(other);

                    pending.Push(other);
                }
            }
        }
    }
}
