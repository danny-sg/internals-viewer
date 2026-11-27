using System;
using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.Models.Query.Trace.Compilation;

public sealed record CompilationTreeLineage(IReadOnlyDictionary<long, IReadOnlyList<long>> Sources,
                                            IReadOnlyDictionary<long, IReadOnlyList<long>> Via)
{
    public static CompilationTreeLineage Empty { get; } = new(new Dictionary<long, IReadOnlyList<long>>(),
                                                              new Dictionary<long, IReadOnlyList<long>>());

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

    public HashSet<long> GetSourced(IReadOnlySet<long> route, IReadOnlyList<CompilationTreeBox> boxes)
    {
        var held = new HashSet<long>();

        foreach (var box in boxes)
        {
            if (box.IsHeld && route.Contains(box.Node))
            {
                held.Add(box.Node);
            }

            foreach (var row in box.Rows)
            {
                if (row is { IsHeld: true, Node: { } node } && route.Contains(node))
                {
                    held.Add(node);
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

    public HashSet<(long From, long To)> GetBoxFlows(IReadOnlyList<CompilationTreeBox> boxes)
    {
        var flows = new HashSet<(long From, long To)>();

        var owners = boxes.ToDictionary(b => b.Node, b => b.Node);

        foreach (var box in boxes)
        {
            foreach (var row in box.Rows)
            {
                if (row.Node is { } node)
                {
                    owners.TryAdd(node, box.Node);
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

        var pending = new Stack<long>([start]);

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
