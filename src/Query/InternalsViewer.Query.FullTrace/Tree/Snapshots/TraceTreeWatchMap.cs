using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed class TraceTreeWatchMap(List<TraceTreeSnapshotNode> nodes)
{
    private const int PointerSize = sizeof(ulong);

    private Dictionary<long, TraceTreeSnapshotNode> Nodes => field ??= nodes.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

    private ILookup<long, (TraceTreeSnapshotNode Owner, string Field, bool IsElement)> Linkers => field ??= GetLinkers();

    private ILookup<(long Parent, string? Field, int Index), TraceTreeSnapshotNode> Members
        => field ??= nodes.ToLookup(n => (n.Parent, n.Field, n.Index));

    private ILookup<(long PathRoot, string ObjectPath, int Index), TraceTreeSnapshotNode> Paths
        => field ??= nodes.ToLookup(n => (n.PathRoot, n.ObjectPath, n.Index));

    private ILookup<long, TraceTreeSnapshotNode> Children => field ??= nodes.ToLookup(n => n.Parent);

    private ILookup<long?, TraceTreeSnapshotNode> ContainerMembers => field ??= nodes.ToLookup(n => n.Container);

    private Dictionary<long, List<TraceTreeWatch>> References { get; } = [];

    public List<TraceTreeWatchChain> GetWatchChains(TraceTreeBreakpoint breakpoint) => [.. FindWatchChains(breakpoint)];

    public bool IsWatchable(TraceTreeBreakpoint breakpoint) => FindWatchChains(breakpoint).Any();

    public List<TraceTreeWatch> GetWatches(TraceTreeSnapshotNode owner, string field, int index)
        => GetWatchChain(owner, field, index)?.Watches ?? [];

    public static TraceTreeFrameWatch? GetPropertyFrame(TraceTreeSnapshotNode owner, string field, int index)
    {
        if (index >= 0)
        {
            return null;
        }

        if (field == TraceTreeFields.CurrentCallReturnField)
        {
            return owner.CurrentCallWatch;
        }

        foreach (var property in owner.Properties)
        {
            if (property.FrameWatch is { } watch && property.Name == field)
            {
                return watch;
            }
        }

        return null;
    }

    public static TraceTreeRecordWatch? GetPropertyRecord(TraceTreeSnapshotNode owner, string field, int index)
    {
        if (index >= 0)
        {
            return null;
        }

        foreach (var property in owner.Properties)
        {
            if (property.RecordWatch is { } watch && property.Name == field)
            {
                return watch;
            }
        }

        return null;
    }

    private IEnumerable<TraceTreeWatchChain> FindWatchChains(TraceTreeBreakpoint breakpoint)
    {
        var owners = Paths[(breakpoint.PathRoot, breakpoint.ObjectPath, breakpoint.ObjectIndex)].DistinctBy(n => n.Key);

        return breakpoint.BreakpointType switch
        {
            TraceTreeBreakpointType.Object => owners.SelectMany(GetObjectChains),
            TraceTreeBreakpointType.Container => owners.SelectMany(GetContainerChains),
            _ => owners.Select(n => GetWatchChain(n, breakpoint.Field, breakpoint.Index)).OfType<TraceTreeWatchChain>()
        };
    }

    private TraceTreeWatchChain? GetWatchChain(TraceTreeSnapshotNode owner, string field, int index)
    {
        if (GetPropertyFrame(owner, field, index) is { } probe)
        {
            return new TraceTreeWatchChain([], [], 0) { Frame = probe };
        }

        if (owner.FrameWatch is { } frame && index < 0)
        {
            return GetFrameChain(owner, frame, field);
        }

        if (GetPropertyRecord(owner, field, index) is { } record)
        {
            return owner.GetFieldWatch(record.Pointer.Name) is { } pointer
                ? new TraceTreeWatchChain([pointer, .. GetReferenceWatches(owner)], [], pointer.Length) { Record = record }
                : null;
        }

        if (GetValueWatches(owner, field, index) is { Count: > 0 } watches)
        {
            return new TraceTreeWatchChain(watches, [], watches[0].Length);
        }

        return owner.Address == 0 && index < 0 ? GetEmptyChain(owner, field) : null;
    }

    private IEnumerable<TraceTreeWatchChain> GetContainerChains(TraceTreeSnapshotNode root)
        => GetObjectChains(root).Concat(ContainerMembers[root.Key].Where(n => n.Key != root.Key && !n.IsEmbedded)
                                                                  .DistinctBy(n => n.Key)
                                                                  .SelectMany(GetObjectChains));

    private IEnumerable<TraceTreeWatchChain> GetObjectChains(TraceTreeSnapshotNode node)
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

    private IEnumerable<(string Field, int Index)> GetValues(TraceTreeSnapshotNode node)
        => node.Properties.Concat(node.Cells)
                          .Select(p => (p.Name, p.Index))
                          .Concat(Children[node.Key].Where(c => c.Key != node.Key && c.Field is not null && (c.IsEmbedded || c.Index < 0))
                                                    .Select(c => (c.Field!, c.Index)))
                          .Concat(node.LinkFields.Where(l => !node.LinkIndexes.ContainsKey(l.Key)).Select(l => (l.Value, -1)))
                          .Concat(node.EmptyFields.Select(f => (f, -1)))
                          .Distinct();

    private TraceTreeWatchChain GetFrameChain(TraceTreeSnapshotNode owner, TraceTreeFrameWatch called, string field)
    {
        var frame = called.Function is null
            ? called
            : called with
            {
                CallPoint = field == called.ReturnField ? TraceTreeCallPoint.Return : TraceTreeCallPoint.Start,
                ParameterField = field
            };

        var watches = GetValueWatches(owner, field, -1);

        return owner.FieldOffsets.TryGetValue(field, out var offset) && owner.FieldLengths.TryGetValue(field, out var length)
            ? new TraceTreeWatchChain(watches, [], length) { Frame = frame with { Offset = offset, Length = length } }
            : new TraceTreeWatchChain(watches, [], watches.Count > 0 ? watches[0].Length : 0) { Frame = frame };
    }

    private TraceTreeWatchChain? GetEmptyChain(TraceTreeSnapshotNode owner, string field)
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
                    ? new TraceTreeWatchChain([pointer, .. GetReferenceWatches(parent)], [.. offsets], length)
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

    private List<TraceTreeWatch> GetValueWatches(TraceTreeSnapshotNode owner, string field, int index)
    {
        if ((GetPropertyWatch(owner, field, index) ?? (index < 0 ? owner.GetFieldWatch(field) : null)) is { Length: > 0 } value)
        {
            return [value, .. GetReferenceWatches(owner)];
        }

        var members = Members[(owner.Key, field, index)].ToList();

        if (members.Find(m => m.Watch is { Length: > 0 }) is { Watch: { } watch } member)
        {
            return [watch, .. GetReferenceWatches(member)];
        }

        return members.Select(GetReferenceWatches).FirstOrDefault(w => w.Count > 0) ?? [];
    }

    private static TraceTreeWatch? GetPropertyWatch(TraceTreeSnapshotNode owner, string field, int index)
        => GetPropertyWatch(owner.Properties, field, index) ?? GetPropertyWatch(owner.Cells, field, index);

    private static TraceTreeWatch? GetPropertyWatch(List<TraceTreeProperty> properties, string field, int index)
    {
        foreach (var property in properties)
        {
            if (property.Index == index && property.Watch is { } watch && property.Name == field)
            {
                return watch;
            }
        }

        return null;
    }

    private List<TraceTreeWatch> GetReferenceWatches(TraceTreeSnapshotNode node)
        => References.TryGetValue(node.Key, out var known) ? known : GetReferenceWatches(node, []);

    private List<TraceTreeWatch> GetReferenceWatches(TraceTreeSnapshotNode node, HashSet<long> visiting)
    {
        if (References.TryGetValue(node.Key, out var known))
        {
            return known;
        }

        if (!visiting.Add(node.Key))
        {
            return [];
        }

        List<TraceTreeWatch>? longest = null;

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

            List<TraceTreeWatch> chain = [reference, .. above];

            if (longest is null || chain.Count > longest.Count)
            {
                longest = chain;
            }
        }

        visiting.Remove(node.Key);

        return References[node.Key] = longest ?? [];
    }

    private IEnumerable<(TraceTreeSnapshotNode Owner, string Field, bool IsElement)> GetOwners(TraceTreeSnapshotNode node)
    {
        if (node.Parent != TraceTreeSnapshotNode.NoParent && node.Field is { } field && Nodes.TryGetValue(node.Parent, out var parent))
        {
            yield return (parent, field, node.Index >= 0);
        }

        foreach (var linker in Linkers[node.Key])
        {
            yield return linker;
        }
    }

    private static bool IsLink(TraceTreeSnapshotNode node,
                               TraceTreeSnapshotNode owner,
                               string field,
                               bool isElement,
                               out TraceTreeWatch? pointer)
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

    private static bool IsInside(TraceTreeSnapshotNode node, TraceTreeSnapshotNode owner, string field)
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

    private ILookup<long, (TraceTreeSnapshotNode Owner, string Field, bool IsElement)> GetLinkers()
        => Nodes.Values.SelectMany(n => n.LinkFields.Select(l => (Target: l.Key,
                                                                  Link: (Owner: n, Field: l.Value, IsElement: n.LinkIndexes.ContainsKey(l.Key)))))
                       .ToLookup(l => l.Target, l => l.Link);
}
