using System.Data;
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
    private const int MaximumChildren = 64;

    private const int MaximumInputs = 32;

    private const int PointerSize = sizeof(ulong);

    private const int GroupIdSize = sizeof(int);

    private const int HelperLimit = 0x100;

    private const int MaximumLinkDepth = 3;

    private const int LinkOrder = MaximumChildren;

    private const string ReferenceField = "Reference";

    private const string BoundField = "Bound Value";

    private const string ReferenceClass = "CValRef";

    private const ulong LinkMultiplier = 0x9E37_79B9_7F4A_7C15;

    private const ulong LinkAddressMultiplier = 0xC2B2_AE3D_27D4_EB4F;

    private const long NoParent = -1;

    private const ulong MinimumAddress = 0x10000;

    private const ulong MaximumAddress = 0x7FFF_FFFF_FFFF;

    private const string ExpressionClass = "COptExpr";

    private const string ProjectionListClass = "CQtePrjList";

    private const string ScalarTemplateClass = "CQteScalar";

    private const string ScalarPrefix = "CScaOp_";

    private const string ConstantClass = "CScaOp_Const";

    private const string IdentifierClass = "CScaOp_Identifier";

    private const string ReferencePrefix = "CValRef";

    private const string AlgebrizerReferencePrefix = "CValRefAlg";

    private const string NumericName = "numeric";

    private MemoryHistoryReader Memory { get; } = new(tree.Store, at);

    private EngineLayout Layout => tree.Store.Layout;

    private Dictionary<ulong, TraceCompileTreeObject> Known { get; } = [];

    private Dictionary<long, Item> Items { get; } = [];

    private List<Edge> Edges { get; } = [];

    public TraceCompileSnapshot Build()
    {
        foreach (var item in tree.Objects.Where(o => o.FromPosition <= at))
        {
            Known[item.Address] = item;
        }

        var live = tree.Objects.Where(o => o.IsLive(at)).ToList();

        AddExpressions(live.Where(o => o.Type == TraceCompileNodeType.Expression).Select(o => o.Address));

        AddMemo(live);

        AddPlan(live.Where(o => o.Type is TraceCompileNodeType.PlanObject
                                          or TraceCompileNodeType.PlanTemplate
                                          or TraceCompileNodeType.CompiledExpression));

        AddValues(live.Where(o => o.Type == TraceCompileNodeType.BoundValue));

        Link();

        var unit = tree.GetUnit(at);

        AttachRoots(unit);

        return new TraceCompileSnapshot(at, unit, Order());
    }

    private void AddExpressions(IEnumerable<ulong> roots)
    {
        var layout = Layout.OptimizerExpression;

        var pending = new Queue<ulong>(roots);

        while (pending.TryDequeue(out var address))
        {
            if (Items.ContainsKey((long)address))
            {
                continue;
            }

            var operatorAddress = ReadPointer(address + (ulong)layout.OperatorField.Offset);

            var operatorName = GetClassName(operatorAddress, ExpressionClass);

            var item = Add(address, TraceCompileNodeType.Expression, operatorName);

            Describe(item, operatorAddress, operatorName);

            AddLinks(item, operatorAddress, operatorName, 0);

            var children = ReadPointer(address + (ulong)layout.ChildrenField.Offset);

            if (children == 0 || !Memory.TryRead(address + (ulong)layout.ChildCountField.Offset, out int count))
            {
                continue;
            }

            for (var index = 0; index < Math.Min(count, MaximumChildren); index++)
            {
                if (ReadPointer(children + (ulong)(index * PointerSize + layout.ChildField.Offset)) is > 0 and var child)
                {
                    Edges.Add(new Edge((long)address, (long)child, index) { Index = index });

                    pending.Enqueue(child);
                }
            }
        }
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

            Add(group.Address, TraceCompileNodeType.Group, group.ClassName, group).GroupId = id;

            if (!Items.ContainsKey((long)memo.Address))
            {
                Add(memo.Address, TraceCompileNodeType.Memo, memo.ClassName, memo);
            }

            Edges.Add(new Edge((long)memo.Address, (long)group.Address, id));
        }

        var layout = Layout.GroupExpression;

        foreach (var expression in live.Where(o => o.Type == TraceCompileNodeType.GroupExpression))
        {
            var id = ReadInt(expression.Address + (ulong)layout.GroupIdField.Offset);

            var count = ReadInt(expression.Address + (ulong)layout.ChildCountField.Offset);

            var children = ReadPointer(expression.Address + (ulong)layout.ChildGroupsField.Offset);

            var operatorAddress = ReadPointer(expression.Address + (ulong)layout.OperatorField.Offset);

            var operatorName = GetClassName(operatorAddress, expression.ClassName);

            var item = Add(expression.Address, TraceCompileNodeType.GroupExpression, operatorName, expression);

            Describe(item, operatorAddress, operatorName);

            AddLinks(item, operatorAddress, operatorName, 0);

            item.GroupId = id;

            item.ChildGroups = children == 0
                ? []
                : [.. Enumerable.Range(0, Math.Clamp(count, 0, MaximumChildren))
                                .Select(i => ReadInt(children + (ulong)(i * GroupIdSize + layout.ChildGroupField.Offset)))];

            if (memoOfGroup.TryGetValue(id, out var memo) && groups.TryGetValue((memo.Address, id), out var group))
            {
                Edges.Add(new Edge((long)group, (long)expression.Address, Items.Count));
            }
        }
    }

    private void AddPlan(IEnumerable<TraceCompileTreeObject> roots)
    {
        var inputs = Layout.PlanObject.InputsField.Offset;

        var pending = new Queue<TraceCompileTreeObject>(roots);

        while (pending.TryDequeue(out var item))
        {
            if (Items.ContainsKey((long)item.Address))
            {
                continue;
            }

            Add(item.Address, item.Type, item.ClassName, item);

            if (item.Type == TraceCompileNodeType.PlanObject && ReadPointer(item.Address + (ulong)inputs) is > 0 and var array)
            {
                for (var index = 0; index < MaximumInputs; index++)
                {
                    if (!Known.TryGetValue(ReadPointer(array + (ulong)(index * PointerSize)), out var input)
                        || input.Type != TraceCompileNodeType.PlanObject)
                    {
                        break;
                    }

                    Edges.Add(new Edge((long)item.Address, (long)input.Address, index) { Index = index });

                    pending.Enqueue(input);
                }
            }

            var fields = Layout.GetFields(item.ClassName).ToDictionary(f => f.Offset, f => f.Name);

            for (var offset = 0; offset + PointerSize <= item.Size; offset += PointerSize)
            {
                if (item.Type == TraceCompileNodeType.PlanObject && offset == inputs)
                {
                    continue;
                }

                var value = ReadPointer(item.Address + (ulong)offset);

                var order = MaximumInputs + offset * MaximumInputs;

                if (IsPart(value, item) is { } part)
                {
                    Edges.Add(new Edge((long)item.Address, (long)part.Address, order)
                    {
                        Field = fields.GetValueOrDefault(offset),
                        Offset = offset
                    });

                    pending.Enqueue(part);

                    continue;
                }

                foreach (var (index, helped) in GetHelped(value, item))
                {
                    Edges.Add(new Edge((long)item.Address, (long)helped.Address, order + index)
                    {
                        Index = index,
                        Field = fields.GetValueOrDefault(offset),
                        Offset = offset,
                        IsIndirect = true
                    });

                    pending.Enqueue(helped);
                }
            }
        }
    }

    private void AddValues(IEnumerable<TraceCompileTreeObject> values)
    {
        foreach (var value in values)
        {
            var item = Add(value.Address, TraceCompileNodeType.BoundValue, value.ClassName, value);

            AddLinks(item, value.Address, value.ClassName, 1, ReferenceField);

            var reference = tree.GetReference(value.Address) is > 0 and var created ? created : ReadReference(value);

            if (reference == 0)
            {
                continue;
            }

            var key = GetLinkKey(NoParent, 0, reference);

            if (!Items.ContainsKey(key))
            {
                var className = GetClassName(reference, ReferenceClass);

                var owner = new Item(key, TraceCompileNodeType.LinkedObject, className, reference, GetAllocated(reference), null);

                Items[key] = owner;

                AddLinks(owner, reference, Layout.IsA(className, ReferenceClass) ? className : ReferenceClass, 1);
            }

            Edges.Add(new Edge(key, (long)value.Address, 0) { Field = BoundField });
        }
    }

    private ulong ReadReference(TraceCompileTreeObject value)
        => Layout.GetFields(value.ClassName).Find(f => f.Name == ReferenceField) is { } field
            ? ReadPointer(value.Address + (ulong)field.Offset)
            : 0;

    private void AddLinks(Item item, ulong address, string className, int depth, string? skipped = null)
    {
        if (address == 0)
        {
            return;
        }

        foreach (var field in Layout.GetFields(className))
        {
            if (field.Name == skipped)
            {
                continue;
            }

            var value = ReadPointer(address + (ulong)field.Offset);

            if (value == 0)
            {
                continue;
            }

            if (field.IsText)
            {
                item.Value ??= WideTextReader.Read(Memory, value);
            }
            else if (field.Target is { } target && depth < MaximumLinkDepth)
            {
                AddLink(item, field, value, target, depth);
            }
        }
    }

    private void AddLink(Item owner, MemoryField field, ulong address, string target, int depth)
    {
        var key = GetLinkKey(owner.Key, field.Offset, address);

        if (Items.ContainsKey(key))
        {
            return;
        }

        Edges.Add(new Edge(owner.Key, key, LinkOrder + field.Offset) { Field = field.Name, Offset = field.Offset });

        var className = GetClassName(address, target);

        var linked = new Item(key, TraceCompileNodeType.LinkedObject, className, address, GetAllocated(address), null);

        Items[key] = linked;

        AddLinks(linked, address, Layout.IsA(className, target) ? className : target, depth + 1);
    }

    private static long GetLinkKey(long owner, int offset, ulong address)
    {
        var key = unchecked((long)(((ulong)owner * LinkMultiplier) ^ (address * LinkAddressMultiplier) ^ (ulong)offset) | long.MinValue);

        return key == NoParent ? key - 1 : key;
    }

    private TracePosition GetAllocated(ulong address)
        => tree.Store.GetBlock(address, at) is >= 0 and var block && tree.Store.Blocks[block].Address == address
            ? tree.Store.Blocks[block].FromPosition
            : TracePosition.Unknown;

    private TraceCompileTreeObject? IsPart(ulong value, TraceCompileTreeObject owner)
        => Known.TryGetValue(value, out var part)
           && part.Type is TraceCompileNodeType.PlanTemplate or TraceCompileNodeType.CompiledExpression
           && GetRank(part) > GetRank(owner)
            ? part
            : null;

    private IEnumerable<(int Index, TraceCompileTreeObject Part)> GetHelped(ulong value, TraceCompileTreeObject owner)
    {
        if (value == 0 || Known.ContainsKey(value))
        {
            yield break;
        }

        var block = tree.Store.GetBlock(value, at);

        if (block < 0 || tree.Store.Blocks[block] is not { IsStack: false, Size: <= HelperLimit } helper || helper.Address != value)
        {
            yield break;
        }

        for (var offset = 0; offset + PointerSize <= helper.Size; offset += PointerSize)
        {
            if (IsPart(ReadPointer(value + (ulong)offset), owner) is { } part)
            {
                yield return (offset / PointerSize, part);
            }
        }
    }

    private void Link()
    {
        foreach (var edge in Edges)
        {
            if (!Items.TryGetValue(edge.Child, out var child)
                || !Items.TryGetValue(edge.Parent, out var parent)
                || edge.Parent == edge.Child
                || (child.Edge is { } current && !IsPreferred(edge, parent, current, Items[child.Parent]))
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

            Items[stage] = new Item(stage, TraceCompileNodeType.Stage, tree.Stages[stage].Name, 0, span.From.Position, null)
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
            nodes.Add(new TraceCompileSnapshotNode(item.Key, item.Parent, item.Type, item.Name, item.Address, item.FromPosition)
            {
                Stage = item.Type == TraceCompileNodeType.Stage ? (int)item.Key : -1,
                Index = item.Edge?.Index ?? -1,
                Field = item.Edge?.Field,
                Offset = item.Edge?.Offset ?? -1,
                GroupId = item.GroupId,
                ChildGroups = item.ChildGroups,
                ValueType = item.ValueType,
                Value = item.Value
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

    private Item Add(ulong address, TraceCompileNodeType type, string name, TraceCompileTreeObject? item = null)
    {
        item ??= Known.GetValueOrDefault(address);

        var added = new Item((long)address, type, name, address, item?.FromPosition ?? TracePosition.Unknown, item);

        Items[(long)address] = added;

        return added;
    }

    private void Describe(Item item, ulong operatorAddress, string operatorName)
    {
        if (operatorAddress == 0 || !operatorName.StartsWith(ScalarPrefix, StringComparison.Ordinal))
        {
            return;
        }

        var layout = Layout.ScalarOperator;

        if (!Memory.TryRead(operatorAddress + (ulong)layout.TypeField.Offset, out ulong header)
            || !Memory.TryRead(operatorAddress + (ulong)layout.TypeDetailsField.Offset, out ulong details))
        {
            return;
        }

        var type = SqlTypeInfo.Create(header, details);

        item.ValueType = type.ToString();

        item.Value = operatorName switch
        {
            ConstantClass => ReadConstant(operatorAddress + (ulong)layout.ValueField.Offset, type),
            IdentifierClass => ReadColumnName(ReadPointer(operatorAddress + (ulong)layout.ColumnField.Offset)),
            _ => null
        };
    }

    private string? ReadConstant(ulong address, SqlTypeInfo type)
    {
        var name = type.BaseName == NumericName ? nameof(SqlDbType.Decimal) : type.BaseName;

        if (!Enum.TryParse<SqlDbType>(name, ignoreCase: true, out var sqlType)
            || VariantLocator.Read(Memory, -1, address) is not { } locator)
        {
            return null;
        }

        return PlanOutputValueReader.ReadVariant(Memory, new VariantLocator(locator), sqlType);
    }

    private string? ReadColumnName(ulong column)
    {
        if (column == 0
            || tree.GetClass(column, at) is not { } className
            || !className.StartsWith(ReferencePrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var layout = Layout.ScalarOperator;

        if (className.StartsWith(AlgebrizerReferencePrefix, StringComparison.Ordinal)
            && WideTextReader.Read(Memory, ReadPointer(column + (ulong)layout.AlgebrizerColumnNameField.Offset)) is { } name)
        {
            return name;
        }

        var qualified = ReadPointer(column + (ulong)layout.ReferenceNameField.Offset);

        return qualified == 0 ? null : WideTextReader.Read(Memory, ReadPointer(qualified + (ulong)layout.QualifiedNameField.Offset));
    }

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

    private static bool IsPreferred(Edge edge, Item parent, Edge current, Item currentParent)
    {
        if (edge.IsIndirect != current.IsIndirect)
        {
            return current.IsIndirect;
        }

        return parent.FromPosition.IsKnown
               && (!currentParent.FromPosition.IsKnown || parent.FromPosition > currentParent.FromPosition);
    }

    private static int GetRank(TraceCompileTreeObject item)
        => item.Type switch
        {
            TraceCompileNodeType.PlanObject => 0,
            TraceCompileNodeType.PlanTemplate when item.ClassName == ProjectionListClass => 1,
            TraceCompileNodeType.PlanTemplate when item.ClassName == ScalarTemplateClass => 3,
            TraceCompileNodeType.PlanTemplate => 2,
            _ => 4
        };

    private string GetClassName(ulong address, string fallback) => address == 0 ? fallback : tree.GetClass(address, at) ?? fallback;

    private ulong ReadPointer(ulong address)
        => Memory.TryRead(address, out ulong value) && value is >= MinimumAddress and <= MaximumAddress ? value : 0;

    private int ReadInt(ulong address) => Memory.TryRead(address, out int value) ? value : -1;

    private sealed record Edge(long Parent, long Child, int Order)
    {
        public int Index { get; init; } = -1;

        public string? Field { get; init; }

        public int Offset { get; init; } = -1;

        public bool IsIndirect { get; init; }
    }

    private sealed class Item(long key,
                              TraceCompileNodeType type,
                              string name,
                              ulong address,
                              TracePosition fromPosition,
                              TraceCompileTreeObject? item)
    {
        public long Key { get; } = key;

        public TraceCompileNodeType Type { get; } = type;

        public string Name { get; } = name;

        public ulong Address { get; } = address;

        public TracePosition FromPosition { get; } = fromPosition;

        public TraceCompileTreeObject? Object { get; } = item;

        public long Parent { get; set; } = NoParent;

        public Edge? Edge { get; set; }

        public int GroupId { get; set; } = -1;

        public IReadOnlyList<int> ChildGroups { get; set; } = [];

        public string? ValueType { get; set; }

        public string? Value { get; set; }
    }
}
