using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal static class CompilationTreeFocus
{
    private const long NoParent = -1;

    public static IReadOnlyList<TraceCompileSnapshotNode> Apply(IReadOnlyList<TraceCompileSnapshotNode> nodes, long start)
    {
        var byKey = nodes.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

        if (!byKey.ContainsKey(start))
        {
            return nodes;
        }

        var lineage = new CompilationTreeLineage(nodes.Where(n => n.Sources.Count > 0)
                                                      .DistinctBy(n => n.Key)
                                                      .ToDictionary(n => n.Key, n => n.Sources),
                                                 nodes.Where(n => n.Via.Count > 0)
                                                      .DistinctBy(n => n.Key)
                                                      .ToDictionary(n => n.Key, n => n.Via));

        var route = lineage.GetRoute(start).Where(byKey.ContainsKey).ToList();

        long GetBox(long key)
        {
            var node = byKey[key];

            while (IsEmbedded(node) && byKey.TryGetValue(node.Parent, out var parent))
            {
                node = parent;
            }

            return node.Key;
        }

        var boxes = route.Select(GetBox).ToHashSet();

        var linked = new List<long>();

        foreach (var box in boxes.ToList())
        {
            if (byKey.TryGetValue(byKey[box].Parent, out var parent))
            {
                boxes.Add(GetBox(parent.Key));

                linked.Add(parent.Key);
            }
        }

        foreach (var box in boxes.ToList())
        {
            if (byKey[box].Container is { } container && byKey.ContainsKey(container))
            {
                boxes.Add(container);
            }

            if (byKey[box].PanelRoot is { } panel && byKey.ContainsKey(panel))
            {
                boxes.Add(panel);
            }
        }

        var kept = new HashSet<long>(boxes);

        foreach (var key in route.Concat(linked))
        {
            var node = byKey[key];

            while (IsEmbedded(node) && kept.Add(node.Key) && byKey.TryGetValue(node.Parent, out var parent))
            {
                node = parent;
            }
        }

        return [.. nodes.Where(n => kept.Contains(n.Key)).Select(n => Focus(n, kept, byKey))];
    }

    private static TraceCompileSnapshotNode Focus(TraceCompileSnapshotNode node,
                                                  HashSet<long> kept,
                                                  Dictionary<long, TraceCompileSnapshotNode> byKey)
    {
        var focused = node with
        {
            Properties = [.. node.Properties.Where(p => p.IsData)],
            Links = [.. node.Links.Where(kept.Contains)],
            Fills = [.. node.Fills.Where(kept.Contains)]
        };

        if (node.Parent == NoParent || kept.Contains(node.Parent))
        {
            return focused;
        }

        return focused with
        {
            Parent = GetKeptAncestor(node, kept, byKey),
            Field = null,
            Index = -1,
            Offset = -1,
            IsOwned = false,
            IsInput = false,
            IsWrapped = false,
            IsCollapsed = false
        };
    }

    private static long GetKeptAncestor(TraceCompileSnapshotNode node,
                                        HashSet<long> kept,
                                        Dictionary<long, TraceCompileSnapshotNode> byKey)
    {
        for (var parent = node.Parent; byKey.TryGetValue(parent, out var found); parent = found.Parent)
        {
            if (kept.Contains(parent))
            {
                return parent;
            }
        }

        return NoParent;
    }

    private static bool IsEmbedded(TraceCompileSnapshotNode node) => node.Type == TraceCompileNodeType.EmbeddedObject;
}
