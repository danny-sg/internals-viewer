using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

internal sealed class TraceCompileSnapshotBuilder(TraceCompileTree tree, TracePosition at, int root)
{
    private const int MaximumElements = 64;

    private const int PointerSize = sizeof(ulong);

    private const int GroupIdSize = sizeof(int);

    private const int NamingOrder = 0x10_0000;

    private const int ParentOrder = -1;

    private const long TokensKey = -2;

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

    private const string RoleKey = "Role";

    private const string ValueTypeKey = "Value Type";

    private const string ListSeparator = ", ";

    private MemoryHistoryReader Memory { get; } = new(tree.Store, at);

    private EngineLayout Layout => tree.Store.Layout;

    private TraceCompileDefinition Definition => tree.Definition;

    private string? RootStage => root == TraceCompileTree.AllStages ? null : tree.Stages[root].Name;

    private Dictionary<ulong, TraceCompileTreeObject> Known { get; } = [];

    private Dictionary<long, Item> Items { get; } = [];

    private List<Edge> Edges { get; } = [];

    private Queue<(ulong Address, TraceCompileNodeType Type, string ClassName)> Pending { get; } = new();

    private int LinkedEdges { get; set; }

    public TraceCompileSnapshot Build()
    {
        foreach (var item in tree.Objects.Where(o => o.FromPosition <= at))
        {
            Known[item.Address] = item;
        }

        var live = tree.Objects.Where(o => o.IsLive(at) && Definition.IsShown(RootStage, o.Type)).ToList();

        foreach (var item in live.Where(o => o.Type is not (TraceCompileNodeType.Memo
                                                             or TraceCompileNodeType.Group
                                                             or TraceCompileNodeType.BoundValue)))
        {
            Pending.Enqueue((item.Address, item.Type, item.ClassName));
        }

        AddPending();

        if (Definition.IsShown(RootStage, TraceCompileNodeType.Memo))
        {
            AddMemo(live);
        }

        var values = AddValues(live.Where(o => o.Type == TraceCompileNodeType.BoundValue));

        AddPending();

        Link();

        AttachValues(values);

        AddPending();

        Link();

        LinkReferences();

        AddTokens();

        ResolveValues();

        FoldValueSources();

        AttachRoots();

        ShareDuplicates();

        LinkCopies();

        return new TraceCompileSnapshot(at, root == TraceCompileTree.AllStages ? tree.GetUnit(at) : root, Order());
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

        var parent = Definition.GetParent(type);

        var parentField = parent is { } rule ? FindField(className, rule.Field) : null;

        bool IsSkipped(MemoryField field) => field == parentField || isSkipped?.Invoke(field) == true;

        var item = Add(address, type, namedClass, className);

        item.NamingAddress = naming;

        Describe(item, naming == 0 ? address : naming, namedClass);

        AddLinks(item, address, className, 0, 0, IsSkipped);

        if (naming != 0)
        {
            AddLinks(item, naming, namedClass, 0, NamingOrder, IsSkipped);
        }

        if (parentField is not null && ReadPointer(address + (ulong)parentField.Offset) is > 0 and var owner)
        {
            Edges.Add(new Edge((long)owner, item.Key, ParentOrder) { Field = parent!.Value.Label, Offset = parentField.Offset });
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

    private List<(Item Value, ulong Reference)> AddValues(IEnumerable<TraceCompileTreeObject> values)
    {
        var binding = Definition.Binding;

        bool IsReference(MemoryField field) => field.Target is { } target && Layout.IsA(target, binding.ReferenceClass);

        var added = new List<(Item Value, ulong Reference)>();

        foreach (var value in values)
        {
            var item = AddNode(value.Address, TraceCompileNodeType.BoundValue, value.ClassName, IsReference);

            var reference = tree.GetReference(value.Address) is > 0 and var created
                ? created
                : Layout.GetFields(value.ClassName).Find(IsReference) is { } field
                    ? ReadPointer(value.Address + (ulong)field.Offset)
                    : 0;

            if (reference != 0)
            {
                added.Add((item, reference));
            }
        }

        return added;
    }

    private void AttachValues(List<(Item Value, ulong Reference)> values)
    {
        var binding = Definition.Binding;

        foreach (var (value, reference) in values)
        {
            var owner = Items.Values.Where(i => IsLinked(i) && i.Address == reference).MaxBy(GetDepth);

            if (owner is null)
            {
                var key = GetLinkKey(NoParent, 0, reference);

                var className = GetClassName(reference, binding.ReferenceClass);

                var layoutClass = Layout.IsA(className, binding.ReferenceClass) ? className : binding.ReferenceClass;

                owner = new Item(key, TraceCompileNodeType.LinkedObject, className, className, reference, GetAllocated(reference), null)
                {
                    LayoutClass = layoutClass
                };

                Items[key] = owner;

                Describe(owner, reference, layoutClass);

                AddLinks(owner, reference, layoutClass, 1, 0);
            }

            value.Parent = owner.Key;

            value.Edge = new Edge(owner.Key, value.Key, 0) { Field = binding.Field };
        }
    }

    private void AddLinks(Item item, ulong address, string className, int depth, int order, Func<MemoryField, bool>? isSkipped = null)
    {
        if (address == 0)
        {
            return;
        }

        var classes = GetRuleClasses(className);

        foreach (var field in GetLinkFields(className))
        {
            if (isSkipped?.Invoke(field) == true || Definition.IsSkipped(RootStage, classes, field.Name))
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
            else if (field is { Target: not null, IsObjectArray: true })
            {
                foreach (var (index, element) in ReadObjectArray(address, className, field))
                {
                    Follow(item, field, element, index, depth, order);
                }
            }
            else if (field.Target is not null && ReadPointer(address + (ulong)field.Offset) is > 0 and var target)
            {
                Follow(item, field, target, -1, depth, order);
            }
        }

        if (Definition.GetInterface(GetRuleClasses(className)) is { } rule && FindField(rule.OffsetClass, rule.OffsetField) is { } part)
        {
            var owner = new MemoryField(rule.Label, 0, PointerSize) { Target = rule.OwnerClass };

            Follow(item, owner, address - (ulong)part.Offset, -1, depth, order);
        }
    }

    private void Follow(Item owner, MemoryField field, ulong address, int index, int depth, int order)
    {
        var className = GetObjectClass(address) ?? (field.IsObjectArray ? field.Target : null);

        if (Definition.IsHidden(RootStage, GetRuleClasses(className ?? field.Target!)))
        {
            return;
        }

        var edgeOrder = order + field.Offset * MaximumElements + Math.Max(index, 0);

        var nodeType = Definition.GetNodeType(className ?? field.Target) is { } found
                       and not (TraceCompileNodeType.Memo or TraceCompileNodeType.Group)
            ? found
            : (TraceCompileNodeType?)null;

        if (nodeType is { } hidden && !Definition.IsShown(RootStage, hidden))
        {
            return;
        }

        if (nodeType is { } type && IsOwned(owner, type))
        {
            Edges.Add(new Edge(owner.Key, (long)address, edgeOrder) { Index = index, Field = field.Name, Offset = field.Offset });

            Pending.Enqueue((address, type, className ?? field.Target!));

            return;
        }

        if (FindOnPath(owner, address) is { } ancestor)
        {
            if (ancestor.Type != TraceCompileNodeType.EmbeddedObject && ancestor != GetOwnerBox(owner))
            {
                owner.Links.Add(ancestor.Key);
            }

            return;
        }

        if (className is null || depth >= Definition.LinkDepth || (nodeType is null && tree.Store.GetBlock(address, at) < 0))
        {
            return;
        }

        var key = GetLinkKey(owner.Key, field.Offset * MaximumElements + Math.Max(index, 0), address);

        if (Items.ContainsKey(key))
        {
            return;
        }

        Edges.Add(new Edge(owner.Key, key, edgeOrder) { Index = index, Field = field.Name, Offset = field.Offset });

        var layoutClass = Layout.IsA(className, field.Target!) ? className : field.Target!;

        var from = field.IsObjectArray ? GetWritten(address) : GetAllocated(address);

        var linkedType = Definition.IsEmbedded(GetRuleClasses(layoutClass))
            ? TraceCompileNodeType.EmbeddedObject
            : TraceCompileNodeType.LinkedObject;

        var linked = new Item(key, linkedType, className, className, address, from, null)
        {
            Level = owner.Level,
            Owner = owner,
            LayoutClass = layoutClass,
            Copies = nodeType is null ? null : (long)address
        };

        Items[key] = linked;

        linked.Value = tree.GetName(address) ?? GetSourceName(address, layoutClass);

        Describe(linked, address, layoutClass);

        if (nodeType is null)
        {
            AddLinks(linked, address, layoutClass, depth + 1, 0);
        }
    }

    private string? GetSourceName(ulong address, string className)
        => Definition.GetNameSource(GetRuleClasses(className)) is { } fieldName
           && FindField(className, fieldName) is { } field
           && ReadPointer(address + (ulong)field.Offset) is > 0 and var source
            ? tree.GetName(source)
            : null;

    private bool IsOwned(Item owner, TraceCompileNodeType type) => !IsLinked(owner) || Definition.GetLevel(type) > owner.Level;

    private IEnumerable<(int Index, ulong Element)> ReadArray(ulong owner, string className, MemoryField field)
    {
        var array = ReadPointer(owner + (ulong)field.Offset);

        if (array == 0)
        {
            yield break;
        }

        var countField = field.CountField is { } countName ? FindField(className, countName) : null;

        var isCounted = countField is not null;

        var count = countField is not null ? Math.Clamp(ReadCount(owner, countField), 0, MaximumElements) : GetCapacity(array);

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

    private IEnumerable<(int Index, ulong Element)> ReadObjectArray(ulong owner, string className, MemoryField field)
    {
        var first = ReadPointer(owner + (ulong)field.Offset);

        var size = Layout.GetKnownSize(field.Target!);

        if (first == 0 || size <= 0 || tree.Store.GetBlock(first, at) is not (>= 0 and var block))
        {
            yield break;
        }

        var end = tree.Store.Blocks[block].Address + (ulong)tree.Store.Blocks[block].Size;

        var countField = field.CountField is { } countName ? FindField(className, countName) : null;

        var count = countField is not null ? Math.Clamp(ReadCount(owner, countField), 0, MaximumElements) : MaximumElements;

        for (var index = 0; index < count; index++)
        {
            var element = first + (ulong)(index * size);

            if (element + (ulong)size > end)
            {
                yield break;
            }

            if (Memory.TryRead(element, out ulong head) && (head != 0 || countField is not null || GetWritten(element).IsKnown))
            {
                yield return (index, element);
            }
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

        item.Value ??= Definition.GetValueText(classes, k => GetFieldText(address, className, k));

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
            if (item.Value is not null || depth > Definition.LinkDepth)
            {
                return item.Value;
            }

            foreach (var field in Definition.GetValueFields(GetRuleClasses(item.Name)))
            {
                var sources = children[item.Key].Where(c => c.Edge!.Field == field).OrderBy(c => c.Edge!.Order).ToList();

                var values = sources.Select(c => Resolve(c, depth + 1)).Where(v => v is { Length: > 0 }).ToList();

                if (values.Count > 0)
                {
                    item.Value = string.Join(ListSeparator, values);

                    item.ValueSources = sources;

                    break;
                }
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
        foreach (var edge in Edges.Skip(LinkedEdges).ToList())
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

        LinkedEdges = Edges.Count;
    }

    private void AddTokens()
    {
        if (Definition.GetTokensTitle(RootStage) is not { } title || tree.Compilation.Tokens.Count == 0)
        {
            return;
        }

        var span = tree.Stages[root].Span;

        var text = tree.Compilation.Text;

        var box = new Item(TokensKey, TraceCompileNodeType.LinkedObject, title, title, text?.Address ?? 0, span.From.Position, null)
        {
            IsToken = true
        };

        Items[box.Key] = box;

        var tokens = tree.Compilation.Tokens.Where(t => t.Position <= at).ToList();

        var rows = new List<Item>();

        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];

            var address = text is null ? 0 : text.Address + (ulong)token.Offset;

            var key = TokensKey - 1 - index;

            var row = new Item(key, TraceCompileNodeType.EmbeddedObject, token.KindName, token.KindName, address, token.Position, null)
            {
                Parent = box.Key,
                Edge = new Edge(box.Key, key, index) { Index = index },
                Value = token.Text,
                IsToken = true
            };

            Items[row.Key] = row;

            rows.Add(row);
        }

        foreach (var node in Items.Values.Where(i => i.Object is { } built
                                                     && built.FromPosition >= span.From.Position
                                                     && built.FromPosition < span.To.Position).ToList())
        {
            var last = rows.FindLastIndex(r => r.FromPosition <= node.FromPosition);

            if (last >= 0)
            {
                rows[last].Links.Add(node.Key);
            }
        }
    }

    private bool IsUsed(Item item)
    {
        var span = tree.Stages[root].Span;

        var block = tree.Store.GetBlock(item.Address, at);

        return block >= 0 && tree.Store.GetReadRange(block, span.From.Position, span.To.Position).Count > 0;
    }

    private Item? GetOwnerBox(Item item)
    {
        for (var current = item; current is not null; current = current.Owner)
        {
            if (current.Type != TraceCompileNodeType.EmbeddedObject)
            {
                return current;
            }
        }

        return null;
    }

    private void LinkReferences()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge is not null).ToLookup(i => i.Parent);

        var references = new List<(Item Item, TraceCompileDefinition.ReferenceRule Rule, int Index)>();

        foreach (var item in Items.Values.Where(IsLinked).OrderBy(i => i.Edge?.Index ?? -1).ToList())
        {
            var rules = Definition.GetReferences(GetRuleClasses(item.LayoutClass));

            if (rules.Count == 0)
            {
                continue;
            }

            item.ReferenceField = rules[0].Field;

            if (rules.FirstOrDefault(r => r.Condition.Matches(GetFieldText(item.Address, item.LayoutClass, r.ConditionField))) is { } rule
                && FindField(item.LayoutClass, rule.Field) is { } field
                && TryReadNumber(item.Address + (ulong)field.Offset, field.Length, out var index))
            {
                references.Add((item, rule, (int)index));
            }
        }

        var used = references.Where(r => !r.Rule.IsRemaining).Select(r => (r.Item.Parent, r.Rule.ArrayField, r.Index)).ToHashSet();

        foreach (var (item, rule, index) in references)
        {
            var position = rule.IsRemaining ? GetRemaining(item.Parent, rule.ArrayField, index, used) : index;

            item.ReferenceIndex = position;

            var element = children[item.Parent].FirstOrDefault(c => c.Parent == item.Parent
                                                                    && c.Edge!.Field == rule.ArrayField
                                                                    && c.Edge.Index == position);

            if (element is not null)
            {
                element.Parent = item.Key;
            }
            else if (children[item.Parent].FirstOrDefault(c => c.Edge!.Field == rule.ArrayField && c.Edge.Index == position) is { } shared)
            {
                item.Links.Add(shared.Key);
            }
        }
    }

    private static int GetRemaining(long parent, string arrayField, int index, HashSet<(long Parent, string Field, int Index)> used)
    {
        if (index < 0)
        {
            return -1;
        }

        for (int position = 0, remaining = 0; ; position++)
        {
            if (!used.Contains((parent, arrayField, position)) && remaining++ == index)
            {
                return position;
            }
        }
    }

    private void ShareDuplicates()
    {
        while (Items.Values.Where(i => IsLinked(i) && i.Address != 0 && i.Copies is null && !i.IsToken)
                           .GroupBy(i => i.Address)
                           .Where(g => g.Count() > 1)
                           .OrderBy(g => g.Min(GetDepth))
                           .FirstOrDefault() is { } group)
        {
            var kept = group.OrderBy(GetDepth).First();

            if (kept.Type == TraceCompileNodeType.EmbeddedObject && kept.Edge is { Index: >= 0, Field: var field })
            {
                foreach (var sibling in Items.Values.Where(i => i.Parent == kept.Parent
                                                                && i.Type == TraceCompileNodeType.EmbeddedObject
                                                                && i.Edge is { Index: >= 0 } edge
                                                                && edge.Field == field))
                {
                    sibling.Type = TraceCompileNodeType.LinkedObject;
                }
            }

            kept.Type = TraceCompileNodeType.LinkedObject;

            foreach (var duplicate in group.Where(i => i != kept))
            {
                if (Items.TryGetValue(duplicate.Parent, out var parent))
                {
                    parent.Links.Add(kept.Key);
                }

                foreach (var child in Items.Values.Where(i => i.Parent == duplicate.Key).ToList())
                {
                    if (Items.Values.Any(i => i.Parent == kept.Key && i.Address == child.Address && i.Address != 0))
                    {
                        RemoveTree(child);
                    }
                    else
                    {
                        child.Parent = kept.Key;
                    }
                }

                Items.Remove(duplicate.Key);
            }
        }
    }

    private void RemoveTree(Item item)
    {
        foreach (var child in Items.Values.Where(i => i.Parent == item.Key).ToList())
        {
            RemoveTree(child);
        }

        Items.Remove(item.Key);
    }

    private void LinkCopies()
    {
        foreach (var copy in Items.Values.Where(i => i.Copies is { } target && Items.ContainsKey(target)).ToList())
        {
            if (Items.TryGetValue(copy.Parent, out var parent) && Items.Values.All(i => i.Parent != copy.Key))
            {
                parent.Links.Add(copy.Copies!.Value);

                Items.Remove(copy.Key);
            }
        }
    }

    private void FoldValueSources()
    {
        foreach (var item in Items.Values.Where(i => i.Type == TraceCompileNodeType.EmbeddedObject).OrderByDescending(GetDepth).ToList())
        {
            foreach (var source in item.ValueSources.Where(s => s.Type == TraceCompileNodeType.EmbeddedObject
                                                                && s.Parent == item.Key
                                                                && s.Links.Count == 0
                                                                && !Items.Values.Any(i => i.Parent == s.Key)))
            {
                Items.Remove(source.Key);
            }
        }
    }

    private void AttachRoots()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        void Remove(Item item)
        {
            Items.Remove(item.Key);

            foreach (var child in children[item.Key])
            {
                Remove(child);
            }
        }

        foreach (var item in Items.Values.Where(i => i.Parent == NoParent && !Definition.IsRoot(RootStage, i.Type)).ToList())
        {
            Remove(item);
        }

        foreach (var item in Items.Values.Where(i => Definition.IsUsedOnly(RootStage, i.Type) && !IsUsed(i)).ToList())
        {
            if (Items.ContainsKey(item.Key))
            {
                Remove(item);
            }
        }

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

            if (stage < 0)
            {
                continue;
            }

            item.Parent = tree.IsWithin(stage, root) ? stage : root;

            stages.Add((int)item.Parent);
        }

        if (root != TraceCompileTree.AllStages)
        {
            stages.Add(root);
        }

        for (var index = 0; index < tree.Stages.Count; index++)
        {
            var span = tree.Stages[index].Span;

            if (span.From.Position <= at && at < span.To.Position && tree.IsWithin(index, root) && !tree.Stages[index].IsSection)
            {
                stages.Add(index);
            }
        }

        foreach (var stage in stages.ToList())
        {
            for (var parent = tree.GetStageParent(stage); stage != root && parent >= 0; parent = tree.GetStageParent(parent))
            {
                stages.Add(parent);

                if (parent == root)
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
                Parent = stage == root ? NoParent : tree.GetStageParent(stage)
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

            var text = Definition.GetText(item.Type, IsLinked(item) ? GetRuleClasses(item.LayoutClass) : []);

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
                Links = [.. item.Links.Distinct()],
                Title = TraceCompileDefinition.Format(text.Title, GetKey),
                Detail = TraceCompileDefinition.Format(text.Detail, GetKey)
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

    private string? GetText(Item item, string key) => key switch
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
        RoleKey => item.Edge is { Index: >= 0 } edge && Items.TryGetValue(item.Parent, out var parent)
            ? Definition.GetRole(GetRuleClasses(parent.Name), edge.Index)
            : null,
        ValueTypeKey => item.ValueType,
        _ when key == item.ReferenceField => item.ReferenceIndex >= 0 ? $"{item.ReferenceIndex}" : null,
        _ => GetFieldText(item.Address, item.LayoutClass, key) ?? GetFieldText(item.NamingAddress, item.Name, key)
    };

    private string? GetFieldText(ulong address, string className, string name)
    {
        if (address == 0 || FindField(className, name) is not { } field)
        {
            return null;
        }

        var fieldAddress = address + (ulong)field.Offset;

        if (field.IsFunction)
        {
            return ReadPointer(fieldAddress) is > 0 and var code ? tree.GetSymbol(code) : null;
        }

        if (field.IsText)
        {
            return WideTextReader.Read(Memory, ReadPointer(fieldAddress));
        }

        if (!field.IsNumber || !TryReadNumber(fieldAddress, field.Length, out var value))
        {
            return null;
        }

        return field.Format is { } format
            ? format.GetText(Layout, value)
            : field.IsHex
                ? $"0x{value:X}"
                : field.Length switch
                {
                    sizeof(int) => $"{(int)value}",
                    sizeof(long) => $"{(long)value}",
                    _ => $"{value}"
                };
    }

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

    private TracePosition GetWritten(ulong address)
    {
        if (tree.Store.GetBlock(address, at) is not (>= 0 and var block))
        {
            return TracePosition.Unknown;
        }

        var offset = (int)(address - tree.Store.Blocks[block].Address);

        var found = TracePosition.Unknown;

        foreach (var write in tree.Store.GetWrites(block))
        {
            if (write.Type != MemoryHistoryAccessType.Read
                && write.Position <= at
                && write.Offset <= offset
                && offset < write.Offset + write.Length
                && (!found.IsKnown || write.Position < found))
            {
                found = write.Position;
            }
        }

        return found;
    }

    private int GetDepth(Item item)
    {
        var depth = 0;

        for (var current = item.Parent;
             current != NoParent && Items.TryGetValue(current, out var parent) && depth <= Items.Count;
             current = parent.Parent)
        {
            depth++;
        }

        return depth;
    }

    private static bool IsLinked(Item item) => item.Type is TraceCompileNodeType.LinkedObject or TraceCompileNodeType.EmbeddedObject;

    private static Item? FindOnPath(Item owner, ulong address)
    {
        for (var current = owner; current is not null; current = current.Owner)
        {
            if (current.Address == address)
            {
                return current;
            }
        }

        return null;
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

    private int ReadCount(ulong owner, MemoryField field)
        => TryReadNumber(owner + (ulong)field.Offset, field.Length, out var value)
            ? field.Length == sizeof(int) ? (int)value : (int)Math.Min(value, int.MaxValue)
            : -1;

    private bool TryReadNumber(ulong address, int length, out ulong value)
    {
        value = 0;

        switch (length)
        {
            case sizeof(byte) when Memory.TryRead(address, out byte found):
                value = found;
                return true;

            case sizeof(ushort) when Memory.TryRead(address, out ushort found):
                value = found;
                return true;

            case sizeof(uint) when Memory.TryRead(address, out uint found):
                value = found;
                return true;

            case sizeof(ulong) when Memory.TryRead(address, out ulong found):
                value = found;
                return true;

            default:
                return false;
        }
    }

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

        public TraceCompileNodeType Type { get; set; } = type;

        public string Name { get; } = name;

        public string ObjectClass { get; } = objectClass;

        public ulong Address { get; } = address;

        public TracePosition FromPosition { get; } = fromPosition;

        public TraceCompileTreeObject? Object { get; } = item;

        public int? Level { get; init; }

        public Item? Owner { get; init; }

        public string LayoutClass { get; init; } = objectClass;

        public long Parent { get; set; } = NoParent;

        public Edge? Edge { get; set; }

        public int GroupId { get; set; } = -1;

        public IReadOnlyList<int> ChildGroups { get; set; } = [];

        public string? ValueType { get; set; }

        public string? Value { get; set; }

        public List<Item> ValueSources { get; set; } = [];

        public long? Copies { get; init; }

        public bool IsToken { get; init; }

        public List<long> Links { get; } = [];

        public string? ReferenceField { get; set; }

        public int ReferenceIndex { get; set; } = -1;

        public ulong NamingAddress { get; set; }
    }
}
