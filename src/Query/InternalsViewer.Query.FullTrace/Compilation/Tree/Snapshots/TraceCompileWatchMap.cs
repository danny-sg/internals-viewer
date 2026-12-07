namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public sealed class TraceCompileWatchMap(List<TraceCompileSnapshotNode> nodes)
{
    private const int PointerSize = sizeof(ulong);

    private Dictionary<long, TraceCompileSnapshotNode> Nodes => field ??= nodes.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

    private ILookup<long, (TraceCompileSnapshotNode Owner, string Field, bool IsElement)> Linkers => field ??= GetLinkers();

    private ILookup<(long Parent, string? Field, int Index), TraceCompileSnapshotNode> Members
        => field ??= nodes.ToLookup(n => (n.Parent, n.Field, n.Index));

    private ILookup<(string ObjectPath, int Index), TraceCompileSnapshotNode> Paths
        => field ??= nodes.ToLookup(n => (n.ObjectPath, n.Index));

    private Dictionary<long, List<TraceCompileWatch>> References { get; } = [];

    public List<List<TraceCompileWatch>> GetWatchChains(TraceCompileBreakpoint breakpoint)
        => [.. Paths[(breakpoint.ObjectPath, breakpoint.ObjectIndex)].DistinctBy(n => n.Key)
                                                                     .Select(n => GetWatches(n, breakpoint.Field, breakpoint.Index))
                                                                     .Where(w => w.Count > 0)];

    public List<TraceCompileWatch> GetWatches(TraceCompileSnapshotNode owner, string field, int index)
    {
        if ((GetPropertyWatch(owner, field, index) ?? (index < 0 ? owner.GetFieldWatch(field) : null)) is { Length: > 0 } value)
        {
            return [value, .. GetReferenceWatches(owner, [])];
        }

        var members = Members[(owner.Key, field, index)].ToList();

        if (members.Find(m => m.Watch is { Length: > 0 }) is { Watch: { } watch } member)
        {
            return [watch, .. GetReferenceWatches(member, [])];
        }

        return members.Select(m => GetReferenceWatches(m, [])).FirstOrDefault(w => w.Count > 0) ?? [];
    }

    private static TraceCompileWatch? GetPropertyWatch(TraceCompileSnapshotNode owner, string field, int index)
        => owner.Properties.Concat(owner.Cells).FirstOrDefault(p => p.Name == field && p.Index == index && p.Watch is not null)?.Watch;

    private List<TraceCompileWatch> GetReferenceWatches(TraceCompileSnapshotNode node, HashSet<long> visiting)
    {
        if (References.TryGetValue(node.Key, out var known))
        {
            return known;
        }

        if (!visiting.Add(node.Key))
        {
            return [];
        }

        List<TraceCompileWatch>? longest = null;

        foreach (var (owner, field, isElement) in GetOwners(node))
        {
            if (!IsLink(node, owner, field, isElement, out var pointer))
            {
                continue;
            }

            var above = GetReferenceWatches(owner, visiting);

            List<TraceCompileWatch> chain = pointer is { } reference ? [reference, .. above] : above;

            if (longest is null || chain.Count > longest.Count)
            {
                longest = chain;
            }
        }

        visiting.Remove(node.Key);

        return References[node.Key] = longest ?? [];
    }

    private IEnumerable<(TraceCompileSnapshotNode Owner, string Field, bool IsElement)> GetOwners(TraceCompileSnapshotNode node)
    {
        if (node.Parent != TraceCompileSnapshotNode.NoParent && node.Field is { } field && Nodes.TryGetValue(node.Parent, out var parent))
        {
            yield return (parent, field, node.Index >= 0);
        }

        foreach (var linker in Linkers[node.Key])
        {
            yield return linker;
        }
    }

    private static bool IsLink(TraceCompileSnapshotNode node,
                               TraceCompileSnapshotNode owner,
                               string field,
                               bool isElement,
                               out TraceCompileWatch? pointer)
    {
        pointer = null;

        if (IsInside(node, owner, field))
        {
            return true;
        }

        if (isElement || owner.GetFieldWatch(field) is not { Length: PointerSize } watch)
        {
            return false;
        }

        pointer = watch;

        return true;
    }

    private static bool IsInside(TraceCompileSnapshotNode node, TraceCompileSnapshotNode owner, string field)
        => node.Address != 0
           && ((owner.FieldOffsets.TryGetValue(field, out var offset) && node.Address == owner.Address + (ulong)offset)
               || (owner is { Address: > 0, ObjectSize: > 0 }
                   && node.Address >= owner.Address
                   && node.Address - owner.Address < (ulong)owner.ObjectSize));

    private ILookup<long, (TraceCompileSnapshotNode Owner, string Field, bool IsElement)> GetLinkers()
        => Nodes.Values.SelectMany(n => n.LinkFields.Select(l => (Target: l.Key,
                                                                  Link: (Owner: n, Field: l.Value, IsElement: n.LinkIndexes.ContainsKey(l.Key)))))
                       .ToLookup(l => l.Target, l => l.Link);
}
