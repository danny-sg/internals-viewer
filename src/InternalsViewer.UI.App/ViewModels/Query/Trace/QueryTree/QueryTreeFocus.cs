using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeFocus
{
    private const long NoParent = -1;

    public static List<TraceCompileSnapshotNode> Apply(List<TraceCompileSnapshotNode> snapshots, long start)
    {
        var byKey = snapshots.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

        if (!byKey.ContainsKey(start))
        {
            return snapshots;
        }

        var lineage = new QueryTreeLineage(snapshots.Where(n => n.Sources.Count > 0)
                                                    .DistinctBy(n => n.Key)
                                                    .ToDictionary(n => n.Key, n => n.Sources),
                                           snapshots.Where(n => n.Via.Count > 0)
                                                    .DistinctBy(n => n.Key)
                                                    .ToDictionary(n => n.Key, n => n.Via))
        {
            Fed = [.. snapshots.Where(n => n.IsFed).Select(n => n.Key)]
        };

        var route = lineage.GetRoute(start).Where(byKey.ContainsKey).ToList();

        long GetNode(long key)
        {
            var snapshot = byKey[key];

            while (IsEmbedded(snapshot) && byKey.TryGetValue(snapshot.Parent, out var parent))
            {
                snapshot = parent;
            }

            return snapshot.Key;
        }

        var nodes = route.Select(GetNode).ToHashSet();

        var linked = new List<long>();

        foreach (var node in nodes.ToList())
        {
            if (byKey.TryGetValue(byKey[node].Parent, out var parent))
            {
                nodes.Add(GetNode(parent.Key));

                linked.Add(parent.Key);
            }
        }

        foreach (var node in nodes.ToList())
        {
            if (byKey[node].Container is { } container && byKey.ContainsKey(container))
            {
                nodes.Add(container);
            }

            if (byKey[node].PanelRoot is { } panel && byKey.ContainsKey(panel))
            {
                nodes.Add(panel);
            }
        }

        var kept = new HashSet<long>(nodes);

        foreach (var key in route.Concat(linked))
        {
            var snapshot = byKey[key];

            while (IsEmbedded(snapshot) && kept.Add(snapshot.Key) && byKey.TryGetValue(snapshot.Parent, out var parent))
            {
                snapshot = parent;
            }
        }

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => Focus(n, kept, byKey))];
    }

    private static TraceCompileSnapshotNode Focus(TraceCompileSnapshotNode snapshot,
                                                  HashSet<long> kept,
                                                  Dictionary<long, TraceCompileSnapshotNode> byKey)
    {
        var focused = snapshot with
        {
            Properties = [.. snapshot.Properties.Where(p => p.IsData)],
            Links = [.. snapshot.Links.Where(kept.Contains)],
            Fills = [.. snapshot.Fills.Where(kept.Contains)]
        };

        if (snapshot.Parent == NoParent || kept.Contains(snapshot.Parent))
        {
            return focused;
        }

        return focused with
        {
            Parent = GetKeptAncestor(snapshot, kept, byKey),
            Field = null,
            Index = -1,
            Offset = -1,
            IsOwned = false,
            IsInput = false,
            IsRight = false,
            IsCollapsed = false
        };
    }

    private static long GetKeptAncestor(TraceCompileSnapshotNode snapshot,
                                        HashSet<long> kept,
                                        Dictionary<long, TraceCompileSnapshotNode> byKey)
    {
        for (var parent = snapshot.Parent; byKey.TryGetValue(parent, out var found); parent = found.Parent)
        {
            if (kept.Contains(parent))
            {
                return parent;
            }
        }

        return NoParent;
    }

    private static bool IsEmbedded(TraceCompileSnapshotNode snapshot) => snapshot.Type == TraceCompileNodeType.EmbeddedObject;
}
