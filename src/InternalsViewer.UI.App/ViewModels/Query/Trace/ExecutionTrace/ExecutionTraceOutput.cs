using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

internal static class ExecutionTraceOutput
{
    public static List<TraceTreeSnapshotNode> Apply(List<TraceTreeSnapshotNode> snapshots, bool isVisible)
    {
        var detached = snapshots.Where(n => n.IsDetached).Select(n => n.Key).ToHashSet();

        if (detached.Count == 0)
        {
            return snapshots;
        }

        var subtree = SnapshotTreeStart.GetSubtree(snapshots, detached);

        return isVisible ? Raise(snapshots, detached, subtree) : Remove(snapshots, subtree);
    }

    private static List<TraceTreeSnapshotNode> Raise(List<TraceTreeSnapshotNode> snapshots,
                                                     HashSet<long> detached,
                                                     HashSet<long> subtree)
    {
        var senders = snapshots.Where(n => detached.Contains(n.Key) && n.Parent != TraceTreeSnapshotNode.NoParent)
                               .ToLookup(n => n.Parent, n => n.Key);

        return [.. snapshots.Select(n => detached.Contains(n.Key) ? ToBand(n, subtree)
                                         : subtree.Contains(n.Key) ? ToInside(n, subtree)
                                         : senders.Contains(n.Key) ? n with { Links = [.. n.Links.Union(senders[n.Key])] }
                                         : n)];
    }

    private static TraceTreeSnapshotNode ToBand(TraceTreeSnapshotNode snapshot, HashSet<long> subtree)
        => SnapshotTreeStart.MoveTo(ToInside(snapshot, subtree), TraceTreeSnapshotNode.NoParent) with
        {
            IsFromHeader = false,
            IsObjectLink = false
        };

    private static TraceTreeSnapshotNode ToInside(TraceTreeSnapshotNode snapshot, HashSet<long> subtree)
    {
        var isPanelInside = snapshot.PanelRoot is { } panel && subtree.Contains(panel);

        return snapshot with
        {
            Container = snapshot.Container is { } container && subtree.Contains(container) ? container : null,
            Panel = isPanelInside ? snapshot.Panel : null,
            PanelRoot = isPanelInside ? snapshot.PanelRoot : null
        };
    }

    private static List<TraceTreeSnapshotNode> Remove(List<TraceTreeSnapshotNode> snapshots, HashSet<long> subtree)
        => [.. snapshots.Where(n => !subtree.Contains(n.Key))
                        .Select(n => n with
                        {
                            Links = [.. n.Links.Where(t => !subtree.Contains(t))],
                            Fills = [.. n.Fills.Where(t => !subtree.Contains(t))],
                            IdleFills = [.. n.IdleFills.Where(t => !subtree.Contains(t))]
                        })];
}
