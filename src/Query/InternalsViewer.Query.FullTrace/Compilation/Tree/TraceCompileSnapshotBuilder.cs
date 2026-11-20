using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

internal sealed class TraceCompileSnapshotBuilder(TraceCompileTree tree, TracePosition at)
{
    private const int MaximumElements = 64;

    private const int PointerSize = sizeof(ulong);

    private const int GroupIdSize = sizeof(int);

    private const int MaximumLinkDepth = 3;

    private const int NamingOrder = 0x10_0000;

    private const ulong LinkMultiplier = 0x9E37_79B9_7F4A_7C15;

    private const ulong LinkAddressMultiplier = 0xC2B2_AE3D_27D4_EB4F;

    private const long NoParent = -1;

    private const ulong MinimumAddress = 0x10000;

    private const ulong MaximumAddress = 0x7FFF_FFFF_FFFF;

    private const string NameKey = "Name";

    private const string GroupIdKey = "Group Id";

    private const string ChildGroupsKey = "Child Groups";

    private const string IndexKey = "Index";

    private const string FieldKey = "Field";

    private const string OffsetKey = "Offset";

    private const string SlotKey = "Slot";

    private const string ValueKey = "Value";

    private const string ValueTypeKey = "Value Type";

    private const string ListSeparator = ", ";

    private MemoryHistoryReader Memory { get; } = new(tree.Store, at);

    private EngineLayout Layout => tree.Store.Layout;

    private TraceCompileDefinition Definition => tree.Definition;

    private Dictionary<ulong, TraceCompileTreeObject> Known { get; } = [];

    private Dictionary<long, Item> Items { get; } = [];

    private List<Edge> Edges { get; } = [];

    private Queue<(ulong Address, TraceCompileNodeType Type, string ClassName)> Pending { get; } = new();

    public TraceCompileSnapshot Build()
    {
        foreach (var item in tree.Objects.Where(o => o.FromPosition <= at))
        {
            Known[item.Address] = item;
        }

        var live = tree.Objects.Where(o => o.IsLive(at)).ToList();

        foreach (var item in live.Where(o => o.Type is not (TraceCompileNodeType.Memo
                                                             or TraceCompileNodeType.Group
                                                             or TraceCompileNodeType.BoundValue)))
        {
            Pending.Enqueue((item.Address, item.Type, item.ClassName));
        }

        AddPending();

        AddMemo(live);

        AddValues(live.Where(o => o.Type == TraceCompileNodeType.BoundValue));

        AddPending();

        Link();

        ResolveValues();

        var unit = tree.GetUnit(at);

        AttachRoots(unit);

        return new TraceCompileSnapshot(at, unit, Order());
    }

    private void AddPending()
    {
        while (Pending.TryDequeue(out var next))
        {
            if (!Items.ContainsKey((long)next.Address))
            {
                AddNode(next.Address, next.Type, next.ClassName);
            }
        }
    }

    private Item AddNode(ulong address, TraceCompileNodeType type, string className, Func<MemoryField, bool>? isSkipped = null)
    {
        var naming = Definition.GetNamingField(type) is { } name && FindField(className, name) is { } field
            ? ReadPointer(address + (ulong)field.Offset)
            : 0;

        var namedClass = naming == 0 ? className : GetClassName(naming, className);

        var item = Add(address, type, namedClass, className);

        Describe(item, naming == 0 ? address : naming, namedClass);

        AddLinks(item, address, className, 0, 0, isSkipped);

        if (naming != 0)
        {
            AddLinks(item, naming, namedClass, 0, NamingOrder, isSkipped);
        }

        return item;
    }

    private void AddMemo(List<TraceCompileTreeObject> live)
    {
        var memos = tree.Objects.Where(o => o.Type == TraceCompileNodeType.Memo && o.FromPosition <= at).ToList();

        var groups = new Dictionary<(ulong Memo, int Id), ulong>();

        var memoOfGroup = new Dictionary<int, TraceCompileTreeObject>();

        foreach (var group in tree.Objects.Where(o => o.Type == TraceCompileNodeType.Group && o.FromPosition <= at))
        {
            var id = ReadInt(group.Address + (ulong)Layout.OptimizerGroup.GroupIdField.Offset);

            var memo = id > 0 && memoOfGroup.TryGetValue(id - 1, out var previous)
                ? previous
                : memos.FindLast(m => m.FromPosition <= group.FromPosition);

            if (memo is null)
            {
                continue;
            }

            memoOfGroup[id] = memo;

            groups[(memo.Address, id)] = group.Address;

            if (!group.IsLive(at))
            {
                continue;
            }

            Add(group.Address, TraceCompileNodeType.Group, group.ClassName, group.ClassName).GroupId = id;

            if (!Items.ContainsKey((long)memo.Address))
            {
                Add(memo.Address, TraceCompileNodeType.Memo, memo.ClassName, memo.ClassName);
            }

            Edges.Add(new Edge((long)memo.Address, (long)group.Address, id));
        }

        var layout = Layout.GroupExpression;

        foreach (var expression in live.Where(o => o.Type == TraceCompileNodeType.GroupExpression))
        {
            if (!Items.TryGetValue((long)expression.Address, out var item))
            {
                continue;
            }

            var id = ReadInt(expression.Address + (ulong)layout.GroupIdField.Offset);

            var count = ReadInt(expression.Address + (ulong)layout.ChildCountField.Offset);

            var children = ReadPointer(expression.Address + (ulong)layout.ChildGroupsField.Offset);

            item.GroupId = id;

            item.ChildGroups = children == 0
                ? []
                : [.. Enumerable.Range(0, Math.Clamp(count, 0, MaximumElements))
                                .Select(i => ReadInt(children + (ulong)(i * GroupIdSize + layout.ChildGroupField.Offset)))];

            if (memoOfGroup.TryGetValue(id, out var memo) && groups.TryGetValue((memo.Address, id), out var group))
            {
                Edges.Add(new Edge((long)group, (long)expression.Address, Items.Count));
            }
        }
    }

    private void AddValues(IEnumerable<TraceCompileTreeObject> values)
    {
        var binding = Definition.Binding;

        bool IsReference(MemoryField field) => field.Target is { } target && Layout.IsA(target, binding.ReferenceClass);

        foreach (var value in values)
        {
            AddNode(value.Address, TraceCompileNodeType.BoundValue, value.ClassName, IsReference);

            var reference = tree.GetReference(value.Address) is > 0 and var created
                ? created
                : Layout.GetFields(value.ClassName).Find(IsReference) is { } field
                    ? ReadPointer(value.Address + (ulong)field.Offset)
                    : 0;

            if (reference == 0)
            {
                continue;
            }

            var key = GetLinkKey(NoParent, 0, reference);

            if (!Items.ContainsKey(key))
            {
                var className = GetClassName(reference, binding.ReferenceClass);

                var owner = new Item(key, TraceCompileNodeType.LinkedObject, className, className, reference, GetAllocated(reference), null);

                Items[key] = owner;

                Describe(owner, reference, className);

                AddLinks(owner, reference, Layout.IsA(className, binding.ReferenceClass) ? className : binding.ReferenceClass, 1, 0);
            }

            Edges.Add(new Edge(key, (long)value.Address, 0) { Field = binding.Field });
        }
    }

    private void AddLinks(Item item, ulong address, string className, int depth, int order, Func<MemoryField, bool>? isSkipped = null)
    {
        if (address == 0)
        {
            return;
        }

        foreach (var field in GetLinkFields(className))
        {
            if (isSkipped?.Invoke(field) == true)
            {
                continue;
            }

            if (field.IsText)
            {
                item.Value ??= WideTextReader.Read(Memory, ReadPointer(address + (ulong)field.Offset));
            }
            else if (field is { Target: not null, IsArray: true })
            {
                foreach (var (index, element) in ReadArray(address, className, field))
                {
                    Follow(item, field, element, index, depth, order);
                }
            }
            else if (field.Target is not null && ReadPointer(address + (ulong)field.Offset) is > 0 and var target)
            {
                Follow(item, field, target, -1, depth, order);
            }
        }
    }

    private void Follow(Item owner, MemoryField field, ulong address, int index, int depth, int order)
    {
        var className = GetObjectClass(address);

        var edgeOrder = order + field.Offset * MaximumElements + Math.Max(index, 0);

        var nodeType = Definition.GetNodeType(className ?? field.Target) is { } found
                       and not (TraceCompileNodeType.Memo or TraceCompileNodeType.Group)
            ? found
            : (TraceCompileNodeType?)null;

        if (nodeType is { } type && IsOwned(owner, type))
        {
            Edges.Add(new Edge(owner.Key, (long)address, edgeOrder) { Index = index, Field = field.Name, Offset = field.Offset });

            Pending.Enqueue((address, type, className ?? field.Target!));

            return;
        }

        if (className is null || depth >= MaximumLinkDepth)
        {
            return;
        }

        var key = GetLinkKey(owner.Key, field.Offset * MaximumElements + Math.Max(index, 0), address);

        if (Items.ContainsKey(key))
        {
            return;
        }

        Edges.Add(new Edge(owner.Key, key, edgeOrder) { Index = index, Field = field.Name, Offset = field.Offset });

        var linked = new Item(key, TraceCompileNodeType.LinkedObject, className, className, address, GetAllocated(address), null)
        {
            Level = owner.Level
        };

        Items[key] = linked;

        var layoutClass = Layout.IsA(className, field.Target!) ? className : field.Target!;

        Describe(linked, address, layoutClass);

        if (nodeType is null)
        {
            AddLinks(linked, address, layoutClass, depth + 1, 0);
        }
    }

    private bool IsOwned(Item owner, TraceCompileNodeType type)
        => owner.Type != TraceCompileNodeType.LinkedObject || Definition.GetLevel(type) > owner.Level;

    private IEnumerable<(int Index, ulong Element)> ReadArray(ulong owner, string className, MemoryField field)
    {
        var array = ReadPointer(owner + (ulong)field.Offset);

        if (array == 0)
        {
            yield break;
        }

        var isCounted = field.CountField is { } countName && FindField(className, countName) is not null;

        var count = isCounted
            ? Math.Clamp(ReadInt(owner + (ulong)FindField(className, field.CountField!)!.Offset), 0, MaximumElements)
            : GetCapacity(array);

        for (var index = 0; index < count; index++)
        {
            var element = ReadPointer(array + (ulong)(index * PointerSize));

            if (element == 0 || (!isCounted && !IsElement(element, field.Target!)))
            {
                if (isCounted)
                {
                    continue;
                }

                yield break;
            }

            yield return (index, element);
        }
    }

    private int GetCapacity(ulong array)
        => tree.Store.GetBlock(array, at) is >= 0 and var block
           && tree.Store.Blocks[block] is { IsStack: false } found
           && found.Address == array
            ? Math.Min(found.Size / PointerSize, MaximumElements)
            : MaximumElements;

    private bool IsElement(ulong address, string target)
        => GetObjectClass(address) is { } className
           && (Layout.IsA(className, target)
               || Definition.GetNodeType(className) is { } type && type == Definition.GetNodeType(target));

    private IEnumerable<MemoryField> GetLinkFields(string className)
    {
        var names = new HashSet<string>();

        var offsets = new HashSet<int>();

        foreach (var structure in Layout.GetClassNames(className).Select(Layout.GetStructure))
        {
            foreach (var field in structure.Fields.Where(f => !names.Contains(f.Name) && !offsets.Contains(f.Offset)).ToList())
            {
                names.Add(field.Name);

                offsets.Add(field.Offset);

                yield return field;
            }
        }
    }

    private void Describe(Item item, ulong address, string className)
    {
        var classes = GetRuleClasses(className);

        if (Definition.GetTypeFields(classes) is not { } names
            || FindField(className, names.Type) is not { } typeField
            || !Memory.TryRead(address + (ulong)typeField.Offset, out ulong header))
        {
            return;
        }

        var details = FindField(className, names.Details) is { } detailsField
                      && Memory.TryRead(address + (ulong)detailsField.Offset, out ulong found)
            ? found
            : 0;

        var type = SqlTypeInfo.Create(header, details);

        item.ValueType = type.ToString();

        if (Definition.GetVariantField(classes) is { } variantName
            && FindField(className, variantName) is { } variant
            && SqlTypeHelpers.TryGetSqlType(type.TypeId, out var sqlType)
            && VariantLocator.Read(Memory, -1, address + (ulong)variant.Offset) is { } locator)
        {
            item.Value ??= PlanOutputValueReader.ReadVariant(Memory, new VariantLocator(locator), sqlType);
        }
    }

    private void ResolveValues()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge is not null).ToLookup(i => i.Parent);

        string? Resolve(Item item, int depth)
        {
            if (item.Value is not null || depth > MaximumLinkDepth)
            {
                return item.Value;
            }

            if (Definition.GetValueField(GetRuleClasses(item.Name)) is { } field
                && children[item.Key].FirstOrDefault(c => c.Edge!.Field == field) is { } child)
            {
                item.Value = Resolve(child, depth + 1);
            }

            return item.Value;
        }

        foreach (var item in Items.Values)
        {
            Resolve(item, 0);
        }
    }

    private void Link()
    {
        foreach (var edge in Edges)
        {
            if (!Items.TryGetValue(edge.Child, out var child)
                || !Items.TryGetValue(edge.Parent, out var parent)
                || edge.Parent == edge.Child
                || (child.Edge is not null && !IsPreferred(parent, Items[child.Parent]))
                || IsAncestor(edge.Child, edge.Parent))
            {
                continue;
            }

            child.Parent = edge.Parent;

            child.Edge = edge;
        }
    }

    private void AttachRoots(int unit)
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        var activity = new Dictionary<long, TracePosition>();

        TracePosition GetActivity(Item item)
        {
            if (activity.TryGetValue(item.Key, out var found))
            {
                return found;
            }

            found = item.Object?.GetLastWrite(at) ?? default;

            foreach (var child in children[item.Key])
            {
                if (GetActivity(child) is var latest && latest > found && latest.IsKnown)
                {
                    found = latest;
                }
            }

            activity[item.Key] = found;

            return found;
        }

        var stages = new HashSet<int>();

        foreach (var item in Items.Values.Where(i => i.Parent == NoParent).ToList())
        {
            var stage = tree.GetLatestStage(GetActivity(item));

            if (stage < 0 || unit < 0)
            {
                continue;
            }

            item.Parent = tree.IsInUnit(stage, unit) ? stage : unit;

            stages.Add((int)item.Parent);
        }

        if (unit < 0)
        {
            return;
        }

        stages.Add(unit);

        for (var index = 0; index < tree.Stages.Count; index++)
        {
            var span = tree.Stages[index].Span;

            if (span.From.Position <= at && at < span.To.Position && tree.IsInUnit(index, unit))
            {
                stages.Add(index);
            }
        }

        foreach (var stage in stages.ToList())
        {
            for (var parent = tree.GetStageParent(stage); stage != unit && parent >= 0; parent = tree.GetStageParent(parent))
            {
                stages.Add(parent);

                if (parent == unit)
                {
                    break;
                }
            }
        }

        foreach (var stage in stages)
        {
            var span = tree.Stages[stage].Span;

            var name = tree.Stages[stage].Name;

            Items[stage] = new Item(stage, TraceCompileNodeType.Stage, name, name, 0, span.From.Position, null)
            {
                Parent = stage == unit ? NoParent : tree.GetStageParent(stage)
            };
        }
    }

    private List<TraceCompileSnapshotNode> Order()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        var nodes = new List<TraceCompileSnapshotNode>();

        void Visit(Item item)
        {
            string? GetKey(string key) => GetText(item, key);

            nodes.Add(new TraceCompileSnapshotNode(item.Key, item.Parent, item.Type, item.Name, item.Address, item.FromPosition)
            {
                Stage = item.Type == TraceCompileNodeType.Stage ? (int)item.Key : -1,
                Index = item.Edge?.Index ?? -1,
                Field = item.Edge?.Field,
                Offset = item.Edge?.Offset ?? -1,
                GroupId = item.GroupId,
                ChildGroups = item.ChildGroups,
                ValueType = item.ValueType,
                Value = item.Value,
                ObjectClass = item.ObjectClass,
                Title = Definition.GetTitle(item.Type, GetKey),
                Detail = Definition.GetDetail(item.Type, GetKey)
            });

            var ordered = item.Type == TraceCompileNodeType.Stage
                ? children[item.Key].OrderBy(c => c.FromPosition)
                : children[item.Key].OrderBy(c => c.Edge?.Order ?? int.MaxValue).ThenBy(c => c.FromPosition);

            foreach (var child in ordered)
            {
                Visit(child);
            }
        }

        var roots = Items.Values.Where(i => i.Parent == NoParent)
                                .OrderBy(i => i.Type == TraceCompileNodeType.Stage ? i.Key : long.MaxValue)
                                .ToList();

        foreach (var root in roots)
        {
            Visit(root);
        }

        return nodes;
    }

    private static string? GetText(Item item, string key) => key switch
    {
        NameKey => item.Name,
        GroupIdKey => item.GroupId >= 0 ? $"{item.GroupId}" : null,
        ChildGroupsKey => item.ChildGroups.Count > 0 ? string.Join(ListSeparator, item.ChildGroups) : null,
        IndexKey => item.Edge is { Index: >= 0 } edge ? $"{edge.Index}" : null,
        FieldKey => item.Edge?.Field,
        OffsetKey => item.Edge is { Offset: >= 0 } edge ? $"+0x{edge.Offset:X}" : null,
        SlotKey => item.Edge is { Offset: >= 0 } edge
            ? (edge.Field ?? $"+0x{edge.Offset:X}") + (edge.Index >= 0 ? $"[{edge.Index}]" : string.Empty)
            : null,
        ValueKey => item.Value,
        ValueTypeKey => item.ValueType,
        _ => null
    };

    private Item Add(ulong address, TraceCompileNodeType type, string name, string objectClass)
    {
        var item = Known.GetValueOrDefault(address);

        var added = new Item((long)address, type, name, objectClass, address, item?.FromPosition ?? TracePosition.Unknown, item)
        {
            Level = Definition.GetLevel(type)
        };

        Items[(long)address] = added;

        return added;
    }

    private List<string> GetRuleClasses(string className) => [className, .. Layout.GetClassNames(className).Where(c => c != className)];

    private MemoryField? FindField(string className, string name) => Layout.GetFields(className).Find(f => f.Name == name);

    private static long GetLinkKey(long owner, int offset, ulong address)
    {
        var key = unchecked((long)(((ulong)owner * LinkMultiplier) ^ (address * LinkAddressMultiplier) ^ (ulong)offset) | long.MinValue);

        return key == NoParent ? key - 1 : key;
    }

    private TracePosition GetAllocated(ulong address)
        => tree.Store.GetBlock(address, at) is >= 0 and var block && tree.Store.Blocks[block].Address == address
            ? tree.Store.Blocks[block].FromPosition
            : TracePosition.Unknown;

    private bool IsAncestor(long node, long of)
    {
        var steps = 0;

        for (var current = of;
             current != NoParent && Items.TryGetValue(current, out var item) && steps <= Items.Count;
             current = item.Parent)
        {
            if (current == node)
            {
                return true;
            }

            steps++;
        }

        return false;
    }

    private static bool IsPreferred(Item parent, Item currentParent)
        => parent.FromPosition.IsKnown && (!currentParent.FromPosition.IsKnown || parent.FromPosition > currentParent.FromPosition);

    private string GetClassName(ulong address, string fallback) => address == 0 ? fallback : GetObjectClass(address) ?? fallback;

    private string? GetObjectClass(ulong address)
        => Known.TryGetValue(address, out var item) ? item.ClassName : tree.GetClass(address, at);

    private ulong ReadPointer(ulong address)
        => Memory.TryRead(address, out ulong value) && value is >= MinimumAddress and <= MaximumAddress ? value : 0;

    private int ReadInt(ulong address) => Memory.TryRead(address, out int value) ? value : -1;

    private sealed record Edge(long Parent, long Child, int Order)
    {
        public int Index { get; init; } = -1;

        public string? Field { get; init; }

        public int Offset { get; init; } = -1;
    }

    private sealed class Item(long key,
                              TraceCompileNodeType type,
                              string name,
                              string objectClass,
                              ulong address,
                              TracePosition fromPosition,
                              TraceCompileTreeObject? item)
    {
        public long Key { get; } = key;

        public TraceCompileNodeType Type { get; } = type;

        public string Name { get; } = name;

        public string ObjectClass { get; } = objectClass;

        public ulong Address { get; } = address;

        public TracePosition FromPosition { get; } = fromPosition;

        public TraceCompileTreeObject? Object { get; } = item;

        public int? Level { get; init; }

        public long Parent { get; set; } = NoParent;

        public Edge? Edge { get; set; }

        public int GroupId { get; set; } = -1;

        public IReadOnlyList<int> ChildGroups { get; set; } = [];

        public string? ValueType { get; set; }

        public string? Value { get; set; }
    }
}
