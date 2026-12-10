using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

internal static class SnapshotTreeStart
{
    public static List<TraceTreeSnapshotNode> Apply(List<TraceTreeSnapshotNode> snapshots, long start)
    {
        if (snapshots.TrueForAll(n => n.Key != start))
        {
            return snapshots;
        }

        var kept = GetSubtree(snapshots, [start]);

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => Keep(n, [start], kept))];
    }

    public static List<TraceTreeSnapshotNode> Apply(List<TraceTreeSnapshotNode> snapshots, SnapshotTreeTab tab)
    {
        var roots = snapshots.Select(n => n.Key).Where(tab.Roots.Contains).ToHashSet();

        var kept = GetSubtree(snapshots, roots, tab.IsContainer);

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => Keep(n, roots, kept) with { IsCollapsed = false })];
    }

    public static List<TraceTreeSnapshotNode> Close(List<TraceTreeSnapshotNode> snapshots, HashSet<long> roots)
    {
        var moved = GetSubtree(snapshots, roots);

        moved.ExceptWith(roots);

        var kept = snapshots.Select(n => n.Key).Where(k => !moved.Contains(k)).ToHashSet();

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => roots.Contains(n.Key) ? Empty(Trim(n, kept)) : Trim(n, kept))];
    }

    public static HashSet<long> GetSubtree(List<TraceTreeSnapshotNode> snapshots, HashSet<long> starts, bool isContainer = false)
    {
        var children = snapshots.ToLookup(n => n.Parent);

        var kept = new HashSet<long>(starts);

        var pending = new Stack<long>(starts);

        while (pending.TryPop(out var key))
        {
            foreach (var child in children[key])
            {
                if (!(isContainer && SnapshotTreeViewModel.IsContainerRoot(child)) && kept.Add(child.Key))
                {
                    pending.Push(child.Key);
                }
            }
        }

        return kept;
    }

    public static TraceTreeSnapshotNode MoveTo(TraceTreeSnapshotNode snapshot, long parent)
        => snapshot with
        {
            Parent = parent,
            Field = null,
            Index = -1,
            Offset = -1,
            IsOwned = false,
            IsInput = false,
            IsRight = false
        };

    private static TraceTreeSnapshotNode Keep(TraceTreeSnapshotNode snapshot, HashSet<long> starts, HashSet<long> kept)
    {
        var trimmed = Trim(snapshot, kept);

        if (!starts.Contains(snapshot.Key))
        {
            return trimmed;
        }

        return MoveTo(trimmed, TraceTreeSnapshotNode.NoParent) with
        {
            Type = snapshot.IsEmbedded ? TraceTreeNodeType.LinkedObject : snapshot.Type,
            IsNested = false,
            IsCollapsed = false,
            IsFromHeader = false,
            IsObjectLink = false
        };
    }

    private static TraceTreeSnapshotNode Trim(TraceTreeSnapshotNode snapshot, HashSet<long> kept)
    {
        var isPanelKept = snapshot.PanelRoot is not { } panel || kept.Contains(panel);

        return snapshot with
        {
            Links = [.. snapshot.Links.Where(kept.Contains)],
            Fills = [.. snapshot.Fills.Where(kept.Contains)],
            Container = snapshot.Container is { } container && !kept.Contains(container) ? null : snapshot.Container,
            Panel = isPanelKept ? snapshot.Panel : null,
            PanelRoot = isPanelKept ? snapshot.PanelRoot : null
        };
    }

    private static TraceTreeSnapshotNode Empty(TraceTreeSnapshotNode snapshot)
        => snapshot with { Properties = [], Links = [], EmptyFields = [] };
}
