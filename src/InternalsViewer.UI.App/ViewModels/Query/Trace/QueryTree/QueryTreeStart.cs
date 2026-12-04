using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal static class QueryTreeStart
{
    private const long NoParent = -1;

    public static List<TraceCompileSnapshotNode> Apply(List<TraceCompileSnapshotNode> snapshots, long start)
    {
        if (snapshots.TrueForAll(n => n.Key != start))
        {
            return snapshots;
        }

        var children = snapshots.ToLookup(n => n.Parent, n => n.Key);

        var kept = new HashSet<long> { start };

        var pending = new Stack<long>([start]);

        while (pending.TryPop(out var key))
        {
            foreach (var child in children[key])
            {
                if (kept.Add(child))
                {
                    pending.Push(child);
                }
            }
        }

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => Keep(n, start, kept))];
    }

    private static TraceCompileSnapshotNode Keep(TraceCompileSnapshotNode snapshot, long start, HashSet<long> kept)
    {
        var isPanelKept = snapshot.PanelRoot is not { } panel || kept.Contains(panel);

        var trimmed = snapshot with
        {
            Links = [.. snapshot.Links.Where(kept.Contains)],
            Fills = [.. snapshot.Fills.Where(kept.Contains)],
            Container = snapshot.Container is { } container && !kept.Contains(container) ? null : snapshot.Container,
            Panel = isPanelKept ? snapshot.Panel : null,
            PanelRoot = isPanelKept ? snapshot.PanelRoot : null
        };

        if (snapshot.Key != start)
        {
            return trimmed;
        }

        return trimmed with
        {
            Parent = NoParent,
            Field = null,
            Index = -1,
            Offset = -1,
            IsOwned = false,
            IsInput = false,
            IsRight = false,
            IsCollapsed = false,
            IsFromHeader = false,
            IsObjectLink = false
        };
    }
}
