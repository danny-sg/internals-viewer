using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

internal static class ExecutionTraceOutput
{
    public static List<TraceCompileSnapshotNode> Apply(List<TraceCompileSnapshotNode> snapshots, bool isVisible)
    {
        var detached = snapshots.Where(n => n.IsDetached).Select(n => n.Key).ToHashSet();

        if (detached.Count == 0)
        {
            return snapshots;
        }

        var subtree = GetSubtree(snapshots, detached);

        return isVisible ? Raise(snapshots, detached, subtree) : Remove(snapshots, subtree);
    }

    private static HashSet<long> GetSubtree(List<TraceCompileSnapshotNode> snapshots, HashSet<long> roots)
    {
        var children = snapshots.ToLookup(n => n.Parent, n => n.Key);

        var subtree = new HashSet<long>(roots);

        var pending = new Stack<long>(roots);

        while (pending.TryPop(out var key))
        {
            foreach (var child in children[key])
            {
                if (subtree.Add(child))
                {
                    pending.Push(child);
                }
            }
        }

        return subtree;
    }

    private static List<TraceCompileSnapshotNode> Raise(List<TraceCompileSnapshotNode> snapshots,
                                                        HashSet<long> detached,
                                                        HashSet<long> subtree)
    {
        var senders = snapshots.Where(n => detached.Contains(n.Key) && n.Parent != TraceCompileSnapshotNode.NoParent)
                               .ToLookup(n => n.Parent, n => n.Key);

        return [.. snapshots.Select(n => detached.Contains(n.Key) ? ToBand(n, subtree)
                                         : subtree.Contains(n.Key) ? ToInside(n, subtree)
                                         : senders.Contains(n.Key) ? n with { Links = [.. n.Links.Union(senders[n.Key])] }
                                         : n)];
    }

    private static TraceCompileSnapshotNode ToBand(TraceCompileSnapshotNode snapshot, HashSet<long> subtree)
        => ToInside(snapshot, subtree) with
        {
            Parent = TraceCompileSnapshotNode.NoParent,
            Field = null,
            Index = -1,
            Offset = -1,
            IsOwned = false,
            IsInput = false,
            IsRight = false,
            IsFromHeader = false,
            IsObjectLink = false
        };

    private static TraceCompileSnapshotNode ToInside(TraceCompileSnapshotNode snapshot, HashSet<long> subtree)
    {
        var isPanelInside = snapshot.PanelRoot is { } panel && subtree.Contains(panel);

        return snapshot with
        {
            Container = snapshot.Container is { } container && subtree.Contains(container) ? container : null,
            Panel = isPanelInside ? snapshot.Panel : null,
            PanelRoot = isPanelInside ? snapshot.PanelRoot : null
        };
    }

    private static List<TraceCompileSnapshotNode> Remove(List<TraceCompileSnapshotNode> snapshots, HashSet<long> subtree)
        => [.. snapshots.Where(n => !subtree.Contains(n.Key))
                        .Select(n => n with
                        {
                            Links = [.. n.Links.Where(t => !subtree.Contains(t))],
                            Fills = [.. n.Fills.Where(t => !subtree.Contains(t))],
                            IdleFills = [.. n.IdleFills.Where(t => !subtree.Contains(t))]
                        })];
}
