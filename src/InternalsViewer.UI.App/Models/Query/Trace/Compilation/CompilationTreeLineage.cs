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

    public HashSet<(long, long)> GetBoxPairs(IReadOnlyList<CompilationTreeBox> boxes)
    {
        var pairs = new HashSet<(long, long)>();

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
                    pairs.Add((target, from));

                    pairs.Add((from, target));
                }
            }
        }

        return pairs;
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
