using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeLineage(IReadOnlyDictionary<long, IReadOnlyList<long>> Sources,
                                      IReadOnlyDictionary<long, IReadOnlyList<long>> Via)
{
    public static QueryTreeLineage Empty { get; } = new(new Dictionary<long, IReadOnlyList<long>>(),
                                                        new Dictionary<long, IReadOnlyList<long>>());

    public List<long> Updated { get; init; } = [];

    public HashSet<long> Fed { get; init; } = [];

    public HashSet<(long From, long To)> IdleLinks { get; init; } = [];

    public HashSet<long> IdleNodes { get; init; } = [];

    public static QueryTreeLineage Create(IReadOnlyList<TraceCompileSnapshotNode> snapshots)
        => new(snapshots.Where(n => n.Sources.Count > 0).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Sources),
               snapshots.Where(n => n.Via.Count > 0).DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Via))
        {
            Updated = [.. snapshots.Where(n => n.IsUpdated).Select(n => n.Key).Distinct()],
            Fed = [.. snapshots.Where(n => n.IsFed).Select(n => n.Key)],
            IdleLinks = [.. snapshots.SelectMany(n => n.IdleFills.Select(t => (n.Key, t)))],
            IdleNodes = [.. snapshots.Where(n => n.IdleRoot is not null).Select(n => n.Key)]
        };

    public bool IsIdle(QueryTreeConnection connection)
        => IdleNodes.Contains(connection.Source)
           || IdleNodes.Contains(connection.Target)
           || (connection.From is { } from && IdleNodes.Contains(from))
           || (connection.To is { } to && IdleNodes.Contains(to))
           || (connection is { From: { } start, To: { } end } && IdleLinks.Contains((start, end)));

    public HashSet<long> GetRoute(long start) => GetRoute([start]);

    public HashSet<long> GetRoute(IEnumerable<long> starts)
    {
        var uses = Sources.SelectMany(s => s.Value.Select(v => (Source: v, Node: s.Key))).ToLookup(p => p.Source, p => p.Node);

        var route = new HashSet<long>();

        foreach (var start in starts)
        {
            route.Add(start);

            Walk(start, n => Sources.GetValueOrDefault(n) ?? [], route);

            Walk(start, n => n != start && Fed.Contains(n) ? [] : uses[n], route);
        }

        foreach (var node in route.ToList())
        {
            if (Via.TryGetValue(node, out var via))
            {
                route.UnionWith(via);
            }
        }

        return route;
    }

    public HashSet<long> GetFeeding(IEnumerable<long> starts)
    {
        var direct = new HashSet<long>();

        foreach (var start in starts)
        {
            direct.Add(start);

            Walk(start, n => Fed.Contains(n) ? [] : Sources.GetValueOrDefault(n) ?? [], direct);
        }

        var feeding = new HashSet<long>();

        foreach (var fed in direct.Where(Fed.Contains))
        {
            Walk(fed, n => Sources.GetValueOrDefault(n) ?? [], feeding);
        }

        feeding.ExceptWith(direct);

        foreach (var node in feeding.ToList())
        {
            if (Via.TryGetValue(node, out var via))
            {
                feeding.UnionWith(via);
            }
        }

        feeding.ExceptWith(direct);

        return feeding;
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

            Walk(node, n => Fed.Contains(n) ? [] : Sources.GetValueOrDefault(n) ?? [], ancestors);

            if (!ancestors.Overlaps(held))
            {
                sourced.UnionWith(ancestors.Where(route.Contains));
            }
        }

        return sourced;
    }

    public HashSet<(long From, long To)> GetNodeFlows(IReadOnlyList<QueryTreeNode> nodes)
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
