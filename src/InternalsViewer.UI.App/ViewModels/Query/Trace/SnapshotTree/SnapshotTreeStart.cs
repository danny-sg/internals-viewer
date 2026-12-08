using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

internal static class SnapshotTreeStart
{
    public static List<TraceCompileSnapshotNode> Apply(List<TraceCompileSnapshotNode> snapshots, long start)
    {
        if (snapshots.TrueForAll(n => n.Key != start))
        {
            return snapshots;
        }

        var kept = GetSubtree(snapshots, [start]);

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => Keep(n, [start], kept))];
    }

    public static List<TraceCompileSnapshotNode> Apply(List<TraceCompileSnapshotNode> snapshots, SnapshotTreeTab tab)
    {
        var roots = snapshots.Select(n => n.Key).Where(tab.Roots.Contains).ToHashSet();

        var kept = GetSubtree(snapshots, roots, tab.IsContainer);

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => Keep(n, roots, kept) with { IsCollapsed = false })];
    }

    public static List<TraceCompileSnapshotNode> Close(List<TraceCompileSnapshotNode> snapshots, HashSet<long> roots)
    {
        var moved = GetSubtree(snapshots, roots);

        moved.ExceptWith(roots);

        var kept = snapshots.Select(n => n.Key).Where(k => !moved.Contains(k)).ToHashSet();

        return [.. snapshots.Where(n => kept.Contains(n.Key)).Select(n => roots.Contains(n.Key) ? Empty(Trim(n, kept)) : Trim(n, kept))];
    }

    public static HashSet<long> GetSubtree(List<TraceCompileSnapshotNode> snapshots, HashSet<long> starts, bool isContainer = false)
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

    public static TraceCompileSnapshotNode MoveTo(TraceCompileSnapshotNode snapshot, long parent)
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

    private static TraceCompileSnapshotNode Keep(TraceCompileSnapshotNode snapshot, HashSet<long> starts, HashSet<long> kept)
    {
        var trimmed = Trim(snapshot, kept);

        if (!starts.Contains(snapshot.Key))
        {
            return trimmed;
        }

        return MoveTo(trimmed, TraceCompileSnapshotNode.NoParent) with
        {
            Type = snapshot.IsEmbedded ? TraceCompileNodeType.LinkedObject : snapshot.Type,
            IsNested = false,
            IsCollapsed = false,
            IsFromHeader = false,
            IsObjectLink = false
        };
    }

    private static TraceCompileSnapshotNode Trim(TraceCompileSnapshotNode snapshot, HashSet<long> kept)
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

    private static TraceCompileSnapshotNode Empty(TraceCompileSnapshotNode snapshot)
        => snapshot with { Properties = [], Links = [], EmptyFields = [] };
}
