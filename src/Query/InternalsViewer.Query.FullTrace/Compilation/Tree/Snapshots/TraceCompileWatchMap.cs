using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;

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

    private ILookup<long, TraceCompileSnapshotNode> Children => field ??= nodes.ToLookup(n => n.Parent);

    private ILookup<long?, TraceCompileSnapshotNode> ContainerMembers => field ??= nodes.ToLookup(n => n.Container);

    private Dictionary<long, List<TraceCompileWatch>> References { get; } = [];

    public List<TraceCompileWatchChain> GetWatchChains(TraceCompileBreakpoint breakpoint)
    {
        var owners = Paths[(breakpoint.ObjectPath, breakpoint.ObjectIndex)].DistinctBy(n => n.Key);

        if (breakpoint.BreakpointType == TraceCompileBreakpointType.Object)
        {
            return [.. owners.SelectMany(GetObjectChains)];
        }

        if (breakpoint.BreakpointType == TraceCompileBreakpointType.Container)
        {
            return [.. owners.SelectMany(GetContainerChains)];
        }

        return [.. owners.Select(n => GetWatchChain(n, breakpoint.Field, breakpoint.Index)).OfType<TraceCompileWatchChain>()];
    }

    public List<TraceCompileWatch> GetWatches(TraceCompileSnapshotNode owner, string field, int index)
        => GetWatchChain(owner, field, index)?.Watches ?? [];

    private TraceCompileWatchChain? GetWatchChain(TraceCompileSnapshotNode owner, string field, int index)
    {
        if (owner.FrameWatch is { } frame && index < 0)
        {
            return GetFrameChain(owner, frame, field);
        }

        if (GetValueWatches(owner, field, index) is { Count: > 0 } watches)
        {
            return new TraceCompileWatchChain(watches, [], watches[0].Length);
        }

        return owner.Address == 0 && index < 0 ? GetEmptyChain(owner, field) : null;
    }

    private IEnumerable<TraceCompileWatchChain> GetContainerChains(TraceCompileSnapshotNode root)
        => GetObjectChains(root).Concat(ContainerMembers[root.Key].Where(n => n.Key != root.Key && !n.IsEmbedded)
                                                                  .DistinctBy(n => n.Key)
                                                                  .SelectMany(GetObjectChains));

    private IEnumerable<TraceCompileWatchChain> GetObjectChains(TraceCompileSnapshotNode node)
    {
        foreach (var (field, index) in GetValues(node))
        {
            if (GetWatchChain(node, field, index) is { } chain)
            {
                yield return chain;
            }
        }

        foreach (var member in Children[node.Key].Where(c => c.IsEmbedded && c.Key != node.Key).DistinctBy(c => c.Key))
        {
            foreach (var chain in GetObjectChains(member))
            {
                yield return chain;
            }
        }
    }

    private IEnumerable<(string Field, int Index)> GetValues(TraceCompileSnapshotNode node)
        => node.Properties.Concat(node.Cells)
                          .Select(p => (p.Name, p.Index))
                          .Concat(Children[node.Key].Where(c => c.Key != node.Key && c.Field is not null && (c.IsEmbedded || c.Index < 0))
                                                    .Select(c => (c.Field!, c.Index)))
                          .Concat(node.LinkFields.Where(l => !node.LinkIndexes.ContainsKey(l.Key)).Select(l => (l.Value, -1)))
                          .Concat(node.EmptyFields.Select(f => (f, -1)))
                          .Distinct();

    private TraceCompileWatchChain GetFrameChain(TraceCompileSnapshotNode owner, TraceCompileFrameWatch frame, string field)
    {
        var watches = GetValueWatches(owner, field, -1);

        return owner.FieldOffsets.TryGetValue(field, out var offset) && owner.FieldLengths.TryGetValue(field, out var length)
            ? new TraceCompileWatchChain(watches, [], length) { Frame = frame with { Offset = offset, Length = length } }
            : new TraceCompileWatchChain(watches, [], watches.Count > 0 ? watches[0].Length : 0) { Frame = frame };
    }

    private TraceCompileWatchChain? GetEmptyChain(TraceCompileSnapshotNode owner, string field)
    {
        if (!owner.FieldOffsets.TryGetValue(field, out var offset) || !owner.FieldLengths.TryGetValue(field, out var length))
        {
            return null;
        }

        var offsets = new List<long> { offset };

        var node = owner;

        while (node.Field is { } pointerField && Nodes.TryGetValue(node.Parent, out var parent))
        {
            if (parent.Address != 0)
            {
                return parent.GetFieldWatch(pointerField) is { Length: PointerSize } pointer
                    ? new TraceCompileWatchChain([pointer, .. GetReferenceWatches(parent, [])], [.. offsets], length)
                    : null;
            }

            if (!parent.FieldOffsets.TryGetValue(pointerField, out var parentOffset))
            {
                return null;
            }

            offsets.Insert(0, parentOffset);

            node = parent;
        }

        return null;
    }

    private List<TraceCompileWatch> GetValueWatches(TraceCompileSnapshotNode owner, string field, int index)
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

            if (pointer is not { } reference)
            {
                longest = above;

                break;
            }

            List<TraceCompileWatch> chain = [reference, .. above];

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
    {
        if (node.Address == 0)
        {
            return node.Watch is { } watch && owner.Watch is { } ownerWatch && watch.Block == ownerWatch.Block;
        }

        return (owner.FieldOffsets.TryGetValue(field, out var offset) && node.Address == owner.Address + (ulong)offset)
               || (owner is { Address: > 0, ObjectSize: > 0 }
                   && node.Address >= owner.Address
                   && node.Address - owner.Address < (ulong)owner.ObjectSize);
    }

    private ILookup<long, (TraceCompileSnapshotNode Owner, string Field, bool IsElement)> GetLinkers()
        => Nodes.Values.SelectMany(n => n.LinkFields.Select(l => (Target: l.Key,
                                                                  Link: (Owner: n, Field: l.Value, IsElement: n.LinkIndexes.ContainsKey(l.Key)))))
                       .ToLookup(l => l.Target, l => l.Link);
}
