using System.Globalization;
using System.Runtime.InteropServices;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Locators.Values;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal sealed class TraceCompileSnapshotBuilder(TraceCompileTree tree,
                                                  TracePosition at,
                                                  int root,
                                                  TraceCompileFields fields,
                                                  MemoryHistoryLabelResolver labels,
                                                  TracePosition? flowsAfter = null)
{
    private const int MaximumElements = 64;

    private const int MaximumInterfaces = 64;

    private const int PointerSize = sizeof(ulong);

    private const int GroupIdSize = sizeof(int);

    private const int NamingOrder = 0x10_0000;

    private const int ParentOrder = -1;

    private const long TokensKey = -2;

    private const long OutsideKey = long.MinValue + 1;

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

    private const string JumpKey = "Jump";

    private const string MatchKey = "Match";

    private const int BitsPerByte = 8;

    private const string PushText = "Push";

    private const string PopText = "Pop";

    private const string ValueTypeKey = "Value Type";

    private const string ValuePropertyName = "Value";

    private const string NameSeparator = " · ";

    private const int MaximumOwnerSteps = 8;

    private const int DetailHeading = 1;

    private const int ThirdHeading = 2;

    private const string ListSeparator = ", ";

    private const string RowBufferName = "Prefetch Buffer";

    private const string SlotName = "Prefetch Buffer Slot";

    private const string StackSlotName = "Evaluation Stack Slot";

    private const string SlotsField = "Slots";

    private const string PartitionsField = "Partitions";

    private const string BucketPagesField = "Bucket Pages";

    private const string BitmapPagesField = "Bitmap Pages";

    private const string WorkfilePagesField = "Workfile Pages";

    private const string HashTablePageName = "Hash Table Page";

    private const int HashTableOffset = 0x1000;

    private const string RecordPagesField = "Record Pages";

    private const string ComparePagesField = "Compare Pages";

    private const string SortTablePageName = "Sort Table Page";

    private const int SortTableOffset = 0x1000;

    private const string SameColumnField = "Column";

    private const string ValueClass = "CVal";

    private const string RecordName = "Record";

    private MemoryHistoryReader Memory { get; } = new(tree.Store, at);

    private EngineLayout Layout => tree.Store.Layout;

    private TraceCompileDefinition Definition => tree.Definition;

    private string? RootStage => root == TraceCompileTree.AllStages ? null : tree.Stages[root].Name;

    private Dictionary<ulong, TraceCompileTreeObject> Known { get; } = [];

    private Dictionary<long, Item> Items { get; } = [];

    private List<Edge> Edges { get; } = [];

    private Queue<(ulong Address, TraceCompileNodeType Type, string ClassName)> Pending { get; } = new();

    private int LinkedEdges { get; set; }

    private HashSet<ulong> Visiting { get; } = [];

    private HashSet<ulong> Replaced { get; } = [];

    private HashSet<long> Detached { get; } = [];

    private HashSet<long> TimedNodes { get; } = [];

    private HashSet<long> RunNodes { get; } = [];

    private HashSet<long> UpdatedNodes { get; } = [];

    private Dictionary<long, long> IdleNodes { get; } = [];

    private List<(Item Item, string Field, ulong Pointer)> PointerLinks { get; } = [];

    private Dictionary<ulong, long> Slots { get; } = [];

    private Dictionary<ulong, string> SlotValues { get; } = [];

    private Dictionary<ulong, long> SlotKeys { get; } = [];

    private Dictionary<(ulong Partition, ulong Page), long> WorkfilePages { get; } = [];

    private Dictionary<ulong, long> RecordPages { get; } = [];

    private Dictionary<ulong, (long Descriptor, List<long> Pages)> SortRecordPages { get; } = [];

    private Dictionary<long, List<long>> InsertedColumns { get; } = [];

    private List<(ulong Writer, ulong Target, TracePosition Position)> StageWrites => field ??= GetStageWrites();

    private HashSet<ulong> StageWriters => field ??= [.. StageWrites.Select(w => w.Writer)];

    private HashSet<ulong> StageTargets => field ??= [.. StageWrites.Select(w => w.Target)];

    private Dictionary<int, TracePosition> LastFills => field ??= GetLastFills();

    private Dictionary<string, bool> TakenPaths => field ??= GetTakenPaths();

    private HashSet<ulong> LeftOut { get; } = [];

    private Dictionary<ulong, string?> ClassesByAddress { get; } = [];

    private Dictionary<ulong, string?> VtableClassesByAddress { get; } = [];

    private Dictionary<string, List<MemoryField>> FieldsByClass { get; } = [];

    private Dictionary<string, List<MemoryField>> LinkFieldsByClass { get; } = [];

    private Dictionary<string, HashSet<string>> DefaultFields { get; } = [];

    private Dictionary<string, Dictionary<string, int>> FieldOffsetsByClass { get; } = [];

    private Dictionary<string, int> SizesByClass { get; } = [];

    private Dictionary<ulong, Item> Elements
        => field ??= Items.Values.Where(i => i is { Type: TraceCompileNodeType.EmbeddedObject, Address: not 0 })
                                 .GroupBy(i => i.Address)
                                 .ToDictionary(g => g.Key, g => g.First());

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

        AttachBoundValues();

        AddPending();

        Link();

        BindRunValues();

        LinkReferences();

        AddTokens();

        ReadSlotValues();

        ReadCachedValues();

        ReadRowRecords();

        MarkOutputs();

        NameFromOwners();

        ValueFromReferences();

        ReadCurrentIndexes();

        ResolveValues();

        FoldValueSources();

        DetachBoxes();

        AttachRoots();

        LinkPointers();

        ShareDuplicates();

        LinkCopies();

        NestWrapped();

        LinkFills();

        LinkWriters();

        MarkCurrent();

        MapStack();

        LinkWrittenSources();

        ReadRecords();

        AddEvaluationStacks();

        ReadHashRows();

        NameColumns();

        LinkSameColumns();

        LinkSortInserts();

        ValueFromPaths();

        MarkHolders();

        HideFields();

        AddOutside();

        MarkIdle();

        MarkFlows();

        return new TraceCompileSnapshot(at, root == TraceCompileTree.AllStages ? tree.GetUnit(at) : root, Order());
    }

    private void AddPending()
    {
        while (Pending.TryDequeue(out var next))
        {
            if (!Items.ContainsKey((long)next.Address))
            {
                AddNode(next.Address, next.Type, next.ClassName, next.Type == TraceCompileNodeType.BoundValue ? IsBindingReference : null);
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

        bool IsSkipped(MemoryField field)
            => (field == parentField && !fields.IsShown(className, field.Name)) || isSkipped?.Invoke(field) == true;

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
        var added = new List<(Item Value, ulong Reference)>();

        foreach (var value in values)
        {
            var item = AddNode(value.Address, TraceCompileNodeType.BoundValue, value.ClassName, IsBindingReference);

            var reference = tree.GetReference(value.Address) is > 0 and var created
                ? created
                : GetFields(value.ClassName).Find(IsBindingReference) is { } field
                    ? ReadPointer(value.Address + (ulong)field.Offset)
                    : 0;

            if (reference != 0)
            {
                added.Add((item, reference));
            }
        }

        return added;
    }

    private bool IsBindingReference(MemoryField field)
        => field.Target is { } target && Layout.IsClass(target, Definition.Binding.ReferenceClass);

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

                var layoutClass = Layout.IsClass(className, binding.ReferenceClass) ? className : binding.ReferenceClass;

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

    private void AttachBoundValues()
    {
        var binding = Definition.Binding;

        foreach (var reference in Items.Values.Where(i => Layout.IsClass(i.LayoutClass, binding.ReferenceClass)).ToList())
        {
            if (tree.GetBoundValue(reference.Address, at) is not (> 0 and var value))
            {
                continue;
            }

            if (FindBox(value, reference) is { } box)
            {
                if (box.Parent != reference.Key)
                {
                    AddLink(reference, box.Key, binding.Field);
                }

                continue;
            }

            var item = AddNode(value, TraceCompileNodeType.BoundValue, GetClassName(value, binding.ReferenceClass), IsBindingReference);

            Edges.Add(new Edge(reference.Key, item.Key, 0) { Field = binding.Field });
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
            if (!Layout.IsPresent(className, field, Memory, address)
                || isSkipped?.Invoke(field) == true
                || (Definition.IsSkipped(RootStage, classes, field.Name)
                    && (!fields.IsShown(className, field.Name) || IsColumn(classes, className, field.Name))))
            {
                continue;
            }

            if (Definition.IsUsedField(RootStage, classes, field.Name)
                && !fields.IsShown(className, field.Name)
                && ReadPointer(address + (ulong)field.Offset) is var used
                && !IsInUse(used))
            {
                item.UnusedFields.Add(field.Name);

                LeaveOut(used, field.Target);

                continue;
            }

            if (field.Target is not null && IsTicked(className, field.Name) && ReadFieldPointer(address, field) == 0)
            {
                item.EmptyFields.Add(field.Name);
            }

            if (Definition.IsLinkOnly(classes, field.Name))
            {
                PointerLinks.Add((item, field.Name, ReadPointer(address + (ulong)field.Offset)));

                continue;
            }

            if (Definition.GetReplacement(classes, field.Name) is { } replacement && IsWorkedOut(address, className, replacement, field))
            {
                if (field is { Target: not null, IsArray: false, IsObjectArray: false })
                {
                    Replace(ReadPointer(address + (ulong)field.Offset), field.Target, 0);
                }

                continue;
            }

            if (field.IsText)
            {
                item.Value ??= WideTextReader.Read(Memory, ReadPointer(address + (ulong)field.Offset));
            }
            else if (field is { Target: not null, IsArray: true })
            {
                var elements = ReadArray(address, className, field).ToList();

                if (elements.Count == 0
                    && tree.IteratorWrappers.TryGetValue(address, out var wrapped))
                {
                    elements.Add((0, wrapped.Iterator));
                }

                foreach (var (index, element) in elements)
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
            else if (field.Target is not null && ReadFieldPointer(address, field) is > 0 and var target)
            {
                Follow(item, field, target, -1, depth, order);
            }
        }

        if (Layout.IsClass(className, Layout.RowsetIterator.ClassName))
        {
            AddRowBuffer(item, address, order);
        }

        if (Definition.IsHashTable(classes))
        {
            AddHashTable(item, address, depth, order);
        }

        if (Definition.IsSortTable(classes))
        {
            AddSortTable(item, address, order);
        }

        if (Definition.GetInterface(GetRuleClasses(className)) is { } rule && FindField(rule.OffsetClass, rule.OffsetField) is { } part)
        {
            var owner = new MemoryField(rule.Label, 0, PointerSize) { Target = rule.OwnerClass };

            Follow(item, owner, address - (ulong)part.Offset, -1, depth, order);
        }
    }

    private void AddHashTable(Item group, ulong address, int depth, int order)
    {
        var field = new MemoryField(PartitionsField, HashTableOffset, PointerSize) { Target = TraceHashTableLayout.PartitionClass };

        foreach (var partition in TraceHashTableReader.ReadPartitions(tree.Store, address, at, tree.HashPartitions))
        {
            Follow(group, field, partition.Address, partition.Index, depth, order);

            if (!Items.TryGetValue(GetFieldKey(group.Key, field, partition.Index), out var item))
            {
                continue;
            }

            var workfilePages = partition.Buckets.SelectMany(b => b.Entries)
                                         .Select(e => GetBlock(e.Row))
                                         .Where(b => b >= 0)
                                         .Select(b => tree.Store.Blocks[b].Address);

            AddPages(item, BucketPagesField, HashTableOffset, partition.Pages.Select(p => p.BucketPage), order, HashTablePageName);

            AddPages(item, BitmapPagesField, HashTableOffset + 1, partition.BitmapPages, order, HashTablePageName);

            foreach (var (page, key) in AddPages(item, WorkfilePagesField, HashTableOffset + 2, workfilePages, order, HashTablePageName))
            {
                WorkfilePages[(partition.Address, page)] = key;
            }
        }
    }

    private void AddSortTable(Item descriptor, ulong address, int order)
    {
        if (GetBlock(address) is not (>= 0 and var block) || tree.Store.Blocks[block].Iterator is not (> 0 and var iterator))
        {
            return;
        }

        var pages = tree.SortPages.GetOrAdd(iterator, tree.GetSortPages);

        IEnumerable<ulong> GetPages(TraceSortPartType type)
            => pages.Where(p => p.Type == type && tree.Store.IsLive(p.Block, at)).Select(p => tree.Store.Blocks[p.Block].Address);

        var recordPages = new List<long>();

        foreach (var (page, key) in AddPages(descriptor,
                                             RecordPagesField,
                                             SortTableOffset,
                                             GetPages(TraceSortPartType.RecordPage),
                                             order,
                                             SortTablePageName))
        {
            RecordPages[page] = key;

            recordPages.Add(key);
        }

        SortRecordPages[iterator] = (descriptor.Key, recordPages);

        AddPages(descriptor, ComparePagesField, SortTableOffset + 1, GetPages(TraceSortPartType.ComparePage), order, SortTablePageName);
    }

    private List<(ulong Page, long Key)> AddPages(Item owner,
                                                  string field,
                                                  int offset,
                                                  IEnumerable<ulong> pages,
                                                  int order,
                                                  string pageClass)
    {
        var added = new List<(ulong Page, long Key)>();

        var index = 0;

        foreach (var page in pages.Where(p => p != 0).Distinct().Order())
        {
            var key = GetLinkKey(owner.Key, offset * MaximumElements + index, page);

            Edges.Add(new Edge(owner.Key, key, order + offset * MaximumElements + index) { Index = index, Field = field, Offset = offset });

            Items[key] = new Item(key, TraceCompileNodeType.EmbeddedObject, $"0x{page:X}", pageClass, 0, GetAllocated(page), null)
            {
                Level = owner.Level,
                Owner = owner,
                PageAddress = page
            };

            added.Add((page, key));

            index++;
        }

        return added;
    }

    private void AddRowBuffer(Item iterator, ulong address, int order)
    {
        var field = Layout.RowsetIterator.RowBufferField;

        if (AccessorBindingLayout.ReadScan(Memory, address) is not { RowBuffer: > 0 and var buffer } scan
            || AccessorBindingLayout.ReadHeader(Memory, scan.Bindings) is not { } header)
        {
            return;
        }

        var key = GetLinkKey(iterator.Key, field.Offset * MaximumElements, buffer);

        if (Items.ContainsKey(key))
        {
            return;
        }

        Edges.Add(new Edge(iterator.Key, key, order + field.Offset * MaximumElements) { Field = field.Name, Offset = field.Offset });

        Items[key] = new Item(key, TraceCompileNodeType.LinkedObject, RowBufferName, RowBufferName, buffer, GetAllocated(buffer), null)
        {
            Level = iterator.Level,
            Owner = iterator
        };

        foreach (var column in AccessorBindingLayout.ReadColumns(Memory, header.Columns, header.ColumnCount))
        {
            var slot = buffer + (ulong)column.StatusOffset;

            var slotKey = GetLinkKey(key, column.Index, slot);

            Edges.Add(new Edge(key, slotKey, column.Index) { Index = column.Index, Field = SlotsField, Offset = column.StatusOffset });

            var name = $"Column {column.Ordinal}";

            var value = ReadSlot(slot, column.Type, column.Precision, column.Scale);

            Items[slotKey] = new Item(slotKey, TraceCompileNodeType.EmbeddedObject, name, SlotName, 0, GetWritten(slot), null)
            {
                Level = iterator.Level,
                Owner = Items[key],
                Value = value,
                IsData = value is not null,
                IsHeld = value is not null
            };

            Slots[slot] = key;

            SlotKeys[slot] = slotKey;

            if (value is not null)
            {
                SlotValues[slot] = value;
            }
        }
    }

    private string? ReadSlot(ulong slot, byte type, byte precision, byte scale)
        => SqlTypeHelpers.TryGetSqlType(type, out var sqlType) && VariantLocator.Read(Memory, -1, slot) is { } locator
            ? PlanOutputValueReader.ReadVariant(Memory, new VariantLocator(locator), sqlType, precision, scale)
            : null;

    private void BindRunValues()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge is not null).ToLookup(i => i.Parent);

        foreach (var executor in Items.Values.ToList())
        {
            if (Definition.GetRunValues(GetRuleClasses(executor.LayoutClass)) is not { } rule
                || children[executor.Key].FirstOrDefault(c => c.Edge!.Field == rule.ProgramField) is not { } program)
            {
                continue;
            }

            var values = Edges.Where(e => e.Parent == executor.Key && e.Field == rule.ValuesField && Items.ContainsKey(e.Child))
                              .Select(e => (Item: Items[e.Child], Edge: e))
                              .DistinctBy(v => v.Item.Key)
                              .ToList();

            var directValues = rule.DirectField is { } field && FindField(executor.LayoutClass, field) is { } found
                ? ReadPointer(executor.Address + (ulong)found.Offset)
                : 0;

            if (values.Count == 0)
            {
                program.DirectValues = directValues;

                continue;
            }

            if (children[program.Key].Any(IsReference))
            {
                foreach (var (value, edge) in values)
                {
                    value.Parent = program.Key;

                    value.Edge = edge with { Parent = program.Key, Field = rule.OperandsField };
                }

                program.DirectValues = directValues;
            }
            else
            {
                BindDirectValues(executor, values, directValues, rule.ValuesField);
            }

            foreach (var operand in children[program.Key].Where(c => c.Edge!.Field == rule.OperandsField && Items.ContainsKey(c.Key)))
            {
                RemoveUnshared(operand);
            }
        }
    }

    private void RemoveUnshared(Item item)
    {
        var removed = new HashSet<long>();

        var pending = new Stack<long>([item.Key]);

        while (pending.TryPop(out var key))
        {
            if (removed.Add(key))
            {
                foreach (var child in Items.Values.Where(i => i.Parent == key))
                {
                    pending.Push(child.Key);
                }
            }
        }

        foreach (var key in removed.Where(k => k != item.Key))
        {
            if (Edges.FindLast(e => e.Child == key
                                    && !removed.Contains(e.Parent)
                                    && Items.TryGetValue(e.Parent, out var owner)
                                    && e.Field is { } field
                                    && Definition.IsOwned(GetRuleClasses(owner.LayoutClass), field)) is not { } edge)
            {
                continue;
            }

            Items[key].Parent = edge.Parent;

            Items[key].Edge = edge;
        }

        RemoveTree(item);
    }

    private void BindDirectValues(Item executor, List<(Item Item, Edge Edge)> values, ulong directValues, string field)
    {
        foreach (var (value, edge) in values)
        {
            if (ReadElement(directValues, edge.Index) is not (not 0 and var pointer) || IsSameBlock(pointer, value.Address))
            {
                continue;
            }

            if (IsOwnStorage(value, pointer))
            {
                if (value.Value is null && ReadLoadedValue(Memory, pointer, null) is { } loaded)
                {
                    SetLoadedValue(value, loaded, true);
                }

                continue;
            }

            RemoveTree(value);

            PointerLinks.Add((executor, field, pointer));
        }
    }

    private bool IsOwnStorage(Item item, ulong pointer)
        => item.Address != 0
           && GetLinkFields(item.LayoutClass).Exists(f => f.IsPointer && ReadPointer(item.Address + (ulong)f.Offset) == pointer);

    private bool IsReference(Item item) => Definition.GetReferences(GetRuleClasses(item.LayoutClass)).Count > 0;

    private bool IsSameBlock(ulong pointer, ulong address)
        => GetBlock(pointer) is >= 0 and var block && block == GetBlock(address);

    private ulong ReadElement(ulong array, int index) => array != 0 && index >= 0 ? ReadPointer(array + (ulong)(index * sizeof(ulong))) : 0;

    private void ReadSlotValues()
    {
        foreach (var (item, field, pointer) in PointerLinks)
        {
            if (SlotValues.TryGetValue(pointer, out var value))
            {
                if (item.Value is null)
                {
                    item.Value = value;

                    item.IsData = true;
                }

                item.LinkValues.TryAdd(field, value);

                item.Sources.Add(SlotKeys[pointer]);
            }
        }
    }

    private void LinkPointers()
    {
        foreach (var (item, field, pointer) in PointerLinks)
        {
            if (pointer != 0 && Items.ContainsKey(item.Key) && (FindBox(pointer, item) ?? FindBoundBox(pointer, item)) is { } box)
            {
                AddLink(item, box.Key, field);
            }
        }
    }

    private void LinkFills()
    {
        var latest = new Dictionary<long, (ulong Source, TracePosition Position, Item? Box, string? Label)>();

        var found = new Dictionary<(ulong Pointer, long Except), Item?>();

        foreach (var (source, target, position, label) in tree.Fills.Where(f => f.Position <= at))
        {
            var box = Find(source, null);

            if (Find(target, box) is not { } filled)
            {
                continue;
            }

            AddFlow(filled, position);

            var isLineShown = !IsFillLineHidden(filled);

            if (box is not null && isLineShown && !box.Fills.Contains(filled.Key))
            {
                box.Fills.Add(filled.Key);
            }

            if (box is not null && isLineShown && label is not null)
            {
                box.FillLabels[filled.Key] = label;
            }

            latest[filled.Key] = (source, position, box, label);
        }

        foreach (var (key, (source, position, box, label)) in latest)
        {
            if (!ReadFillValues(Items[key], source, position) && box is not null)
            {
                CopyElementValues(box, Items[key]);
            }

            if (box is not null && !IsPathNotTaken(label))
            {
                Items[key].Sources.Add(box.Key);

                foreach (var element in GetElements(Items[key]).Where(e => e.Sources.Count == 0))
                {
                    element.Sources.Add(box.Key);
                }
            }
        }

        bool IsFillLineHidden(Item filled)
            => filled.Edge?.Field is { } field
               && Items.TryGetValue(filled.Parent, out var parent)
               && Definition.IsFillLineHidden(GetRuleClasses(parent.LayoutClass), field);

        Item? Find(ulong pointer, Item? except)
        {
            var key = (pointer, except?.Key ?? long.MinValue);

            if (!found.TryGetValue(key, out var box))
            {
                box = FindBox(pointer, except);

                found[key] = box;
            }

            return box;
        }
    }

    private void AddOutside()
    {
        var groups = Items.Values.Where(i => i.Type != TraceCompileNodeType.EmbeddedObject && i.Address != 0)
                                 .Select(i => (Item: i, Name: Definition.GetSendsTo(GetRuleClasses(i.LayoutClass))))
                                 .Where(s => s.Name is not null)
                                 .GroupBy(s => s.Name!, s => s.Item)
                                 .ToList();

        for (var index = 0; index < groups.Count; index++)
        {
            var senders = groups[index].OrderBy(i => GetSentRow(i) is null).ThenBy(i => i.Written is null).ThenBy(i => i.Key).ToList();

            var key = OutsideKey + index;

            var name = groups[index].Key;

            var parent = GetSentRow(senders[0]) ?? senders[0];

            Items[key] = new Item(key, TraceCompileNodeType.LinkedObject, name, name, 0, TracePosition.Unknown, null)
            {
                Parent = parent.Key,
                Edge = new Edge(parent.Key, key, 0),
                IsOutside = true
            };

            foreach (var sender in senders.Skip(1))
            {
                AddLink(sender, key, null);
            }
        }
    }

    private void LinkWriters()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        var writes = tree.Writers.Where(w => w.Position <= at).Concat(StageWrites).ToList();

        var lastWrites = GetLastWrites(writes);

        var sent = new List<(Item Sender, Item Written)>();

        foreach (var (writer, target, _) in writes.DistinctBy(w => (w.Writer, w.Target)))
        {
            if (FindBox(writer, null) is { } box && FindBox(target, box) is { } written)
            {
                box.Written = written.Key;

                AddFlow(written, lastWrites[(writer, target)]);

                sent.Add((GetSender(box, children), written));
            }
        }

        var latest = sent.GroupBy(s => s.Written.Key).ToDictionary(g => g.Key, g => g.Last().Sender);

        foreach (var (sender, written) in sent)
        {
            if (Detached.Contains(written.Key) && ReferenceEquals(latest[written.Key], sender) && !IsAncestor(written.Key, sender.Key))
            {
                written.Parent = sender.Key;

                written.Edge = new Edge(sender.Key, written.Key, int.MaxValue);
            }
            else if (!sender.Fills.Contains(written.Key))
            {
                sender.Fills.Add(written.Key);
            }
        }
    }

    private Item? GetSentRow(Item sender) => Items.Values.FirstOrDefault(i => i.Parent == sender.Key && Detached.Contains(i.Key));

    private bool IsSent(Item item) => item.Edge is { Field: null } && Detached.Contains(item.Key);

    private bool IsFilledThroughSender(Item item, long target)
        => Items.TryGetValue(target, out var written) && IsSent(written) && item.Fills.Contains(written.Parent);

    private Item GetSender(Item writer, ILookup<long, Item> children)
    {
        var pending = new Queue<Item>([writer]);

        while (pending.TryDequeue(out var item))
        {
            if (Definition.IsSender(GetRuleClasses(item.LayoutClass)))
            {
                return item;
            }

            foreach (var child in children[item.Key])
            {
                pending.Enqueue(child);
            }
        }

        return writer;
    }

    private static Dictionary<(ulong Writer, ulong Target), TracePosition> GetLastWrites(
        List<(ulong Writer, ulong Target, TracePosition Position)> writes)
    {
        var last = new Dictionary<(ulong Writer, ulong Target), TracePosition>();

        foreach (var (writer, target, position) in writes)
        {
            if (!last.TryGetValue((writer, target), out var found) || found < position)
            {
                last[(writer, target)] = position;
            }
        }

        return last;
    }

    private void AddFlow(Item item, TracePosition position)
    {
        TimedNodes.Add(item.Key);

        if (IsFlow(position))
        {
            UpdatedNodes.Add(item.Key);
        }
    }

    private bool IsFlow(TracePosition position) => flowsAfter is { } after && after < position && position <= at;

    private void MarkIdle()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        foreach (var item in Items.Values.Where(i => i.Edge?.Field is not null))
        {
            if (Items.TryGetValue(item.Parent, out var owner)
                && Definition.GetIdlePath(GetRuleClasses(owner.LayoutClass), item.Edge!.Field!) is { } name
                && Definition.Paths.Find(p => p.Name == name) is { } rule
                && IsPathTaken(owner, rule) == true)
            {
                AddIdle(item, item.Key, children);
            }
        }

        foreach (var item in IdleNodes.Keys.Select(k => Items[k]))
        {
            item.Value = null;

            item.ValueName = null;

            item.IsData = false;

            item.IsHeld = false;

            item.IsCurrent = false;

            item.ValueSources = [];

            item.Sources.Clear();

            item.Via.Clear();

            item.CurrentProperty = item.CurrentProperty is { } current ? current with { Value = string.Empty } : null;

            item.ValueProperty = item.ValueProperty is { } value ? value with { Value = string.Empty } : null;

            item.ReadProperty = item.ReadProperty is { } read ? read with { Value = string.Empty } : null;
        }
    }

    private void AddIdle(Item item, long root, ILookup<long, Item> children)
    {
        if (Detached.Contains(item.Key) || !IdleNodes.TryAdd(item.Key, root))
        {
            return;
        }

        foreach (var child in children[item.Key])
        {
            AddIdle(child, root, children);
        }
    }

    private Dictionary<string, bool> GetTakenPaths()
    {
        var taken = new Dictionary<string, bool>(StringComparer.Ordinal);

        foreach (var rule in Definition.Paths)
        {
            foreach (var item in Items.Values.Where(i => i.Address != 0))
            {
                if (IsPathTaken(item, rule) is { } isTaken)
                {
                    taken[rule.Name] = taken.GetValueOrDefault(rule.Name) || isTaken;
                }
            }
        }

        return taken;
    }

    private bool? IsPathTaken(Item item, TraceCompileDefinition.PathRule rule)
    {
        if (!GetRuleClasses(item.LayoutClass).Contains(rule.Class))
        {
            return null;
        }

        var (address, className) = FollowPath(item.Address, item.LayoutClass, rule.FieldPath[..^1]);

        return GetFieldText(address, className, rule.FieldPath[^1]) is { } text ? text == rule.Value : null;
    }

    private bool IsPathNotTaken(string? name) => name is not null && TakenPaths.TryGetValue(name, out var isTaken) && !isTaken;

    private void MarkFlows()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge is not null).ToLookup(i => i.Parent);

        foreach (var key in TimedNodes.ToList())
        {
            var isUpdated = UpdatedNodes.Contains(key);

            foreach (var element in children[key].Where(c => GetElementIndex(c) >= 0))
            {
                TimedNodes.Add(element.Key);

                if (isUpdated)
                {
                    UpdatedNodes.Add(element.Key);
                }
            }
        }

        MarkRuns(children);

        if (UpdatedNodes.Count == 0)
        {
            return;
        }

        var produced = Items.Values.Where(i => !TimedNodes.Contains(i.Key)
                                               && GetSources(i).Any(s => RunNodes.Contains(s) && UpdatedNodes.Contains(s)))
                                   .Select(i => i.Key)
                                   .ToList();

        UpdatedNodes.UnionWith(produced);
    }

    private void MarkRuns(ILookup<long, Item> children)
    {
        foreach (var executor in Items.Values.Where(i => i.Address != 0).ToList())
        {
            var classes = GetRuleClasses(executor.LayoutClass);

            if (Definition.GetCurrentField(classes) is not { } name
                || FindField(executor.LayoutClass, name) is not { } field
                || Definition.GetRunValues(classes) is not { } rule
                || children[executor.Key].FirstOrDefault(c => c.Edge!.Field == rule.ProgramField) is not { } program
                || GetBlock(executor.Address) is not (>= 0 and var block))
            {
                continue;
            }

            var address = executor.Address + (ulong)field.Offset;

            var offset = (int)(address - tree.Store.Blocks[block].Address);

            if (!tree.Store.IsChanged(block, offset, field.Length))
            {
                continue;
            }

            var instructions = GetInstructions(children[program.Key]).OfType<Item>().Select(i => i.Key).ToHashSet();

            TimedNodes.UnionWith(instructions);

            RunNodes.UnionWith(instructions);

            MarkRun(address, block, offset, field.Length, instructions);
        }
    }

    private void MarkRun(ulong address, int block, int offset, int length, HashSet<long> instructions)
    {
        if (flowsAfter is not { } after || after >= at)
        {
            return;
        }

        var current = ReadPointer(address, after);

        var remaining = instructions.Count;

        foreach (var write in tree.Store.GetChanges(block, offset, length, after, true))
        {
            if (write.Position > at)
            {
                break;
            }

            var previous = current;

            current = ReadPointer(address, write.Position);

            if (IsJump(previous, write)
                || !Elements.TryGetValue(current, out var run)
                || !instructions.Contains(run.Key)
                || !UpdatedNodes.Add(run.Key))
            {
                continue;
            }

            remaining--;

            if (remaining == 0)
            {
                break;
            }
        }
    }

    private string GetTitle(Item item)
        => TraceCompileDefinition.Format(Definition.GetText(item.Type, IsLinked(item) ? GetRuleClasses(item.LayoutClass) : []).Title,
                                         k => GetText(item, k));

    private SqlTypeInfo GetTypeDetails(Item element, string? detailsField)
        => detailsField is not null
           && FindField(element.LayoutClass, detailsField) is { } field
           && TryReadNumber(element.Address + (ulong)field.Offset, field.Length, out var details)
            ? SqlTypeInfo.Create(0, details)
            : default;

    private bool ReadFillValues(Item target, ulong source, TracePosition position)
    {
        var elements = GetElements(target);

        if (elements.Count == 0
            || Definition.GetFillValues(GetRuleClasses(elements[0].LayoutClass)) is not { } rule
            || FindField(elements[0].LayoutClass, rule.TypeField) is not { } typeField)
        {
            return false;
        }

        var memory = new MemoryHistoryReader(tree.Store, position);

        for (var index = 0; index < elements.Count; index++)
        {
            var slot = source + (ulong)(index * rule.Stride);

            var details = GetTypeDetails(elements[index], rule.DetailsField);

            if (SlotKeys.TryGetValue(slot, out var slotKey))
            {
                elements[index].Sources.Add(slotKey);
            }

            if (TryReadNumber(elements[index].Address + (ulong)typeField.Offset, typeField.Length, out var type)
                && SqlTypeHelpers.TryGetSqlType((byte)type, out var sqlType)
                && VariantLocator.Read(memory, -1, slot) is { } locator
                && PlanOutputValueReader.ReadVariant(memory, new VariantLocator(locator), sqlType, details.Precision, details.Scale)
                    is { } value)
            {
                elements[index].Value = value;

                elements[index].IsData = true;

                elements[index].IsHeld = true;
            }
        }

        return true;
    }

    private void CopyElementValues(Item source, Item target)
    {
        var sources = GetElements(source);

        var elements = GetElements(target);

        for (var index = 0; index < Math.Min(sources.Count, elements.Count); index++)
        {
            if (sources[index].Value is { } value)
            {
                elements[index].Value = value;

                elements[index].IsData = sources[index].IsData;

                elements[index].IsHeld = sources[index].IsHeld;

                elements[index].Sources.Add(sources[index].Key);
            }
        }
    }

    private List<Item> GetElements(Item list)
        => [.. Items.Values.Where(i => i.Parent == list.Key && GetElementIndex(i) >= 0).OrderBy(GetElementIndex)];

    private static int GetElementIndex(Item item) => item.Edge?.Index ?? -1;

    private Item? FindBoundBox(ulong reference, Item item)
        => tree.GetBoundValue(reference, at) is > 0 and var value ? FindBox(value, item) : null;

    private Item? FindBox(ulong pointer, Item? except)
    {
        if (Slots.TryGetValue(pointer, out var buffer) && Items.TryGetValue(buffer, out var slotBox))
        {
            return slotBox;
        }

        var start = GetInterfaceStart(pointer) ?? pointer;

        var blockStart = GetBlock(pointer) is >= 0 and var block ? tree.Store.Blocks[block].Address : start;

        return Items.Values.FirstOrDefault(i => (i.Address == start || i.Address == blockStart) && i.Address != 0 && i != except)
                   is { } target
               && (target.Type == TraceCompileNodeType.EmbeddedObject ? GetOwnerBox(target) : target) is { } box
               && box != except
            ? box
            : null;
    }

    private bool IsWorkedOut(ulong address, string className, string fieldName, MemoryField replaced)
    {
        if (FindField(className, fieldName) is not { } field || GetBlock(address) is not (>= 0 and var block))
        {
            return false;
        }

        var start = (int)(address - tree.Store.Blocks[block].Address);

        var written = GetLastWrite(block, start + field.Offset, field.Length);

        var attached = GetLastWrite(block, start + replaced.Offset, replaced.Length);

        return written.IsKnown && (!attached.IsKnown || written > attached);
    }

    private TracePosition GetLastWrite(int block, int offset, int length)
    {
        var last = TracePosition.Unknown;

        foreach (var write in tree.Store.GetWrites(block))
        {
            if (write.Type != MemoryHistoryAccessType.Read
                && write.Position <= at
                && write.Offset < offset + length
                && offset < write.Offset + write.Length
                && (!last.IsKnown || write.Position > last))
            {
                last = write.Position;
            }
        }

        return last;
    }

    private void Replace(ulong address, string target, int depth)
    {
        if (address == 0 || depth >= Definition.LinkDepth || !Replaced.Add(address))
        {
            return;
        }

        var className = GetObjectClass(address) ?? target;

        if (Definition.GetNodeType(className) is not null)
        {
            return;
        }

        var layoutClass = Layout.IsClass(className, target) ? className : target;

        foreach (var field in GetLinkFields(layoutClass).Where(f => f is { Target: not null, IsArray: false, IsObjectArray: false }))
        {
            if (!Layout.IsPresent(layoutClass, field, Memory, address))
            {
                continue;
            }

            Replace(ReadPointer(address + (ulong)field.Offset), field.Target!, depth + 1);
        }
    }

    private void Follow(Item owner, MemoryField field, ulong address, int index, int depth, int order)
    {
        address = GetObjectStart(address, field);

        var staticClass = field.Target is { } target ? GetStaticClass(address, target) : null;

        var className = (GetObjectClass(address) ?? staticClass) is { } objectClass
                        && (!field.IsObjectArray || Layout.IsClass(objectClass, field.Target!))
            ? objectClass
            : field.IsObjectArray ? field.Target : null;

        var targetClasses = GetRuleClasses(className ?? field.Target!);

        if ((Definition.IsHidden(RootStage, targetClasses) && !fields.IsShown(owner.LayoutClass, field.Name))
            || (Definition.GetWriterClass(targetClasses) is { } writerClass && !tree.IsWrittenBy(address, writerClass)))
        {
            return;
        }

        var edgeOrder = order + field.Offset * MaximumElements + Math.Max(index, 0);

        var nodeType = Definition.GetNodeType(className ?? field.Target) is { } found
                       and not (TraceCompileNodeType.Memo or TraceCompileNodeType.Group)
            ? found
            : (TraceCompileNodeType?)null;

        var isHiddenType = Definition.IsHiddenType(RootStage, className ?? field.Target);

        if (isHiddenType && !fields.IsShown(owner.LayoutClass, field.Name))
        {
            return;
        }

        if (!isHiddenType && nodeType is { } type && IsOwned(owner, type))
        {
            Edges.Add(new Edge(owner.Key, (long)address, edgeOrder) { Index = index, Field = field.Name, Offset = field.Offset });

            Pending.Enqueue((address, type, className ?? field.Target!));

            return;
        }

        if (FindOnPath(owner, address) is { } ancestor)
        {
            if (ancestor.Type != TraceCompileNodeType.EmbeddedObject && ancestor != GetOwnerBox(owner))
            {
                AddLink(owner, ancestor.Key, field.Name, index);
            }

            return;
        }

        if (depth >= Definition.LinkDepth)
        {
            return;
        }

        if (className is null || (nodeType is null && GetBlock(address) < 0 && staticClass is null))
        {
            AddAddressField(owner, field, address, index);

            return;
        }

        var key = GetFieldKey(owner.Key, field, index);

        if (Items.ContainsKey(key))
        {
            return;
        }

        Edges.Add(new Edge(owner.Key, key, edgeOrder) { Index = index, Field = field.Name, Offset = field.Offset });

        var layoutClass = Layout.IsClass(className, field.Target!) ? className : field.Target!;

        var from = field.IsObjectArray ? GetWritten(address) : GetAllocated(address);

        var isEmbedded = Definition.IsEmbedded(GetRuleClasses(layoutClass))
                         || Definition.IsEmbedded(GetRuleClasses(owner.LayoutClass), field.Name);

        var linkedType = isEmbedded && !isHiddenType
            ? TraceCompileNodeType.EmbeddedObject
            : TraceCompileNodeType.LinkedObject;

        var linked = new Item(key, linkedType, className, className, address, from, null)
        {
            Level = owner.Level,
            Owner = owner,
            LayoutClass = layoutClass,
            Copies = nodeType is null || isHiddenType ? null : (long)address
        };

        Items[key] = linked;

        linked.Value = tree.GetName(address) ?? GetSourceName(address, layoutClass);

        Describe(linked, address, layoutClass);

        if (nodeType is null || isHiddenType)
        {
            AddLinks(linked, address, layoutClass, depth + 1, 0, isHiddenType ? f => !fields.IsShown(layoutClass, f.Name) : null);
        }
    }

    private void AddAddressField(Item owner, MemoryField field, ulong address, int index)
    {
        if (FindField(owner.LayoutClass, field.Name) is not { } found || found.Offset != field.Offset)
        {
            return;
        }

        owner.AddressFields.Add(new TraceCompileProperty(field.Name, GetPointerText(address), Address: address, Index: index));
    }

    private ulong GetObjectStart(ulong address, MemoryField field)
    {
        if (GetInterfaceStart(address) is { } first)
        {
            return first;
        }

        if (field.Target is null
            || field.IsArray
            || field.IsObjectArray
            || Known.ContainsKey(address)
            || GetBlock(address) is not (>= 0 and var block))
        {
            return address;
        }

        var start = tree.Store.Blocks[block].Address;

        return start < address && Layout.IsClass(GetObjectClass(start), field.Target) ? start : address;
    }

    private ulong? GetInterfaceStart(ulong address)
    {
        if (GetVtableClass(address) is not { } vtableClass || GetVtableClass(address - PointerSize) != vtableClass)
        {
            return null;
        }

        var first = address - PointerSize;

        for (var index = 0; index < MaximumInterfaces && GetVtableClass(first - PointerSize) == vtableClass; index++)
        {
            first -= PointerSize;
        }

        return first;
    }

    private string? GetVtableClass(ulong address)
    {
        if (!VtableClassesByAddress.TryGetValue(address, out var className))
        {
            className = Memory.TryRead(address, out ulong vtable) && vtable != 0 ? tree.GetVtableClass(vtable) : null;

            VtableClassesByAddress[address] = className;
        }

        return className;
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

        if (first == 0 || size <= 0 || GetBlock(first) is not (>= 0 and var block))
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

            if ((Memory.TryRead(element, out ulong head) && (head != 0 || countField is not null)) || GetWritten(element).IsKnown)
            {
                yield return (index, element);
            }
        }
    }

    private int GetCapacity(ulong array)
        => GetBlock(array) is >= 0 and var block
           && tree.Store.Blocks[block] is { IsStack: false } found
           && found.Address == array
            ? Math.Min(found.Size / PointerSize, MaximumElements)
            : MaximumElements;

    private bool IsElement(ulong address, string target)
        => (GetObjectClass(address) ?? GetStaticClass(address, target)) is { } className
           && (Layout.IsClass(className, target)
               || Definition.GetNodeType(className) is { } type && type == Definition.GetNodeType(target));

    private List<MemoryField> GetLinkFields(string className)
    {
        if (!LinkFieldsByClass.TryGetValue(className, out var fields))
        {
            fields = [.. ReadLinkFields(className)];

            LinkFieldsByClass[className] = fields;
        }

        return fields;
    }

    private IEnumerable<MemoryField> ReadLinkFields(string className)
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

    private string? GetStorageName(ulong address, string className, IReadOnlyList<string> classes)
    {
        if (Definition.GetHoBtNameField(classes) is { } hobtField
            && FindField(className, hobtField) is { } hobt
            && TryReadNumber(address + (ulong)hobt.Offset, hobt.Length, out var hobtId)
            && tree.GetHoBtName(hobtId) is { } hobtName)
        {
            return hobtName;
        }

        return Definition.GetObjectNameField(classes) is { } objectField
               && FindField(className, objectField) is { } objectId
               && TryReadNumber(address + (ulong)objectId.Offset, objectId.Length, out var id)
            ? tree.GetObjectName((int)id)
            : null;
    }

    private void Describe(Item item, ulong address, string className)
    {
        var classes = GetRuleClasses(className);

        if (GetStorageName(address, className, classes) is { } storageName)
        {
            item.Value = storageName;
        }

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
            var value = new VariantLocator(locator);

            if (value.Status != VariantStatus.Empty && item.Value is null)
            {
                item.Value = PlanOutputValueReader.ReadVariant(Memory, value, sqlType, type.Precision, type.Scale);

                item.IsData = item.Value is not null;

                item.IsHeld = item.IsData;
            }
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
                var sources = children[item.Key].Where(c => c.Edge!.Field == field && IsInUse(item, field, c.Edge.Index))
                                                .OrderBy(c => c.Edge!.Order)
                                                .ToList();

                var values = sources.Select(c => Resolve(c, depth + 1)).Where(v => v is { Length: > 0 }).ToList();

                if (values.Count > 0)
                {
                    item.Value = string.Join(ListSeparator, values);

                    item.ValueSources = sources;

                    item.IsData = sources.Any(s => s.IsData);

                    break;
                }
            }

            return item.Value;
        }

        foreach (var item in Items.Values)
        {
            Resolve(item, 0);
        }

        foreach (var item in Items.Values.Where(i => i.IsOutput && i.Value is null))
        {
            item.Value = Definition.GetValueFields(GetRuleClasses(item.Name))
                                   .SelectMany(f => children[item.Key].Where(c => c.Edge!.Field == f).OrderBy(c => c.Edge!.Order))
                                   .Select(c => c.Name)
                                   .FirstOrDefault();
        }
    }

    private static bool IsInUse(Item item, string field, int index) => item.CurrentList != field || index == item.CurrentIndex;

    private void NameFromOwners()
    {
        foreach (var item in Items.Values.Where(i => i.Value is null))
        {
            if (Definition.GetOwnerName(GetRuleClasses(item.LayoutClass)) is { } path
                && Items.TryGetValue(item.Parent, out var owner)
                && FollowPath(owner.Address, owner.LayoutClass, path) is (> 0 and var address, var className))
            {
                item.Value = GetTargetText(address, className);
            }
        }
    }

    private void ValueFromPaths()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge?.Field is not null).ToLookup(i => (i.Parent, i.Edge!.Field));

        foreach (var item in Items.Values.Where(i => i.Value is null))
        {
            var classes = GetRuleClasses(item.LayoutClass).Union(GetRuleClasses(item.Name));

            if (Definition.GetValuePath(classes) is { } path && FindSource(item, path, 0, children) is { } source)
            {
                item.Value = source.Value;

                item.IsData = source.IsData;

                item.Sources.Add(source.Key);
            }
        }
    }

    private static Item? FindSource(Item item, IReadOnlyList<string> path, int step, ILookup<(long Parent, string? Field), Item> children)
        => step == path.Count
            ? item.Value is null ? null : item
            : children[(item.Key, path[step])].OrderBy(c => c.Edge!.Index)
                                              .Select(c => FindSource(c, path, step + 1, children))
                                              .FirstOrDefault(v => v is not null);

    private void ValueFromReferences()
    {
        var referenceClass = Definition.Binding.ReferenceClass;

        foreach (var item in Items.Values.Where(i => i.Value is null && i.Address != 0))
        {
            if (Definition.IsReferenceValue(GetRuleClasses(item.LayoutClass))
                && tree.GetBoundReference(item.Address, at) is > 0 and var reference)
            {
                item.Value = GetTargetText(reference, GetClassName(reference, referenceClass));
            }
        }
    }

    private void MapStack()
    {
        var code = Layout.CodeInstruction;

        var programs = Items.Values.Where(i => i is { Address: not 0, Edge.Index: >= 0 } && Layout.IsClass(i.LayoutClass, code.Name))
                                   .GroupBy(i => i.Parent);

        foreach (var program in programs)
        {
            var instructions = new Item?[program.Max(i => i.Edge!.Index) + 1];

            var entries = new (int? Count, ulong Target, bool? IsEnd)[instructions.Length];

            var handlers = new string?[instructions.Length];

            foreach (var instruction in program)
            {
                var index = instruction.Edge!.Index;

                var handler = ReadPointer(instruction.Address + (ulong)code.HandlerField.Offset);

                int? count = Memory.TryRead(instruction.Address + (ulong)code.StackChangeField.Offset, out int found) ? found : null;

                var target = Memory.TryRead(instruction.Address + (ulong)code.SecondParameterField.Offset, out ulong jump) ? jump : 0;

                instructions[index] = instruction;

                entries[index] = (count, target, handler == 0);

                handlers[index] = handler == 0 ? null : tree.GetSymbol(handler);
            }

            var depths = ExpressionStackMap.Map(entries);

            for (var index = 0; index < instructions.Length; index++)
            {
                if (instructions[index] is { } instruction && depths[index].IsKnown)
                {
                    instruction.Depth = depths[index];

                    AddTaken(instruction, instructions, depths, index);
                }

                if (Definition.GetArguments(handlers[index]) is not { } names || !depths[index].IsKnown)
                {
                    continue;
                }

                var first = depths[index].Before - names.Count;

                for (var argument = 0; argument < names.Count; argument++)
                {
                    if (GetProducer(depths, index, first + argument) is { } producer && instructions[producer] is { } item)
                    {
                        item.Role = names[argument];
                    }
                }
            }
        }
    }

    private void AddTaken(Item instruction, Item?[] instructions, ExpressionStackDepth[] depths, int index)
    {
        if (GetStackCounts(instruction, GetRuleClasses(instruction.LayoutClass)) is not (> 0 and var taken, _))
        {
            return;
        }

        for (var slot = depths[index].Before - taken; slot < depths[index].Before; slot++)
        {
            if (slot >= 0 && GetProducer(depths, index, slot) is { } producer && instructions[producer] is { } item)
            {
                instruction.Taken.Add(item);

                instruction.Sources.Add(item.Key);
            }
        }
    }

    private void LinkWrittenSources()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        foreach (var writer in Items.Values.Where(i => i.Written is not null).ToList())
        {
            if (!Items.TryGetValue(writer.Written!.Value, out var written))
            {
                continue;
            }

            written.Sources.Add(writer.Key);

            var output = children[writer.Key].SelectMany(p => children[p.Key]).FirstOrDefault(i => i.IsOutput && i.Taken.Count > 0);

            var elements = GetElements(written);

            long[] path = [writer.Key, GetSender(writer, children).Key, .. output is not null ? new[] { output.Key } : []];

            for (var index = 0; index < elements.Count; index++)
            {
                var taken = output is not null && index < output.Taken.Count ? output.Taken[index] : null;

                elements[index].Sources.Add(taken?.Key ?? writer.Key);

                elements[index].Via.AddRange(path.Distinct());

                if (taken?.Value is { } value)
                {
                    elements[index].Value = value;

                    elements[index].IsData = taken.IsData;

                    elements[index].IsHeld = taken.IsData;
                }
            }
        }
    }

    private static int? GetProducer(ExpressionStackDepth[] depths, int consumer, int slot)
    {
        for (var index = consumer - 1; index >= 0 && depths[index].IsKnown; index--)
        {
            if (depths[index].After == slot + 1)
            {
                return index;
            }
        }

        return null;
    }

    private void ReadRecords()
    {
        var code = Layout.CodeInstruction;

        var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge is not null).ToLookup(i => i.Parent);

        foreach (var executor in Items.Values.Where(i => i.Address != 0).ToList())
        {
            if (Definition.GetRunValues(GetRuleClasses(executor.LayoutClass)) is not { } rule
                || children[executor.Key].FirstOrDefault(c => c.Edge!.Field == rule.ProgramField) is not { } program)
            {
                continue;
            }

            foreach (var instruction in children[program.Key].Where(c => c.Depth is { } depth && depth.After > depth.Before))
            {
                var next = instruction.Address + (ulong)code.Size;

                if (GetOperand(children, instruction, rule.OperandsField) is not { } value)
                {
                    continue;
                }

                instruction.Sources.Add(value.Key);

                var classes = GetRuleClasses(value.LayoutClass);

                var label = Definition.GetRead(classes);

                var isLoaded = value.Value is null && Definition.IsLoadedValue(classes);

                if ((label is null && !isLoaded) || FindPushed(executor.Address, next, instruction.Depth!.Value.Before) is not { } pushed)
                {
                    continue;
                }

                if (label is not null && ReadRecord(pushed.Memory, pushed.Variant, pushed.Position) is { } record)
                {
                    value.ReadProperty = new TraceCompileProperty(label, record);
                }

                if (isLoaded && ReadLoadedValue(pushed.Memory, pushed.Variant, GetOperandType(program.Address, instruction)) is { } loaded)
                {
                    SetLoadedValue(value, loaded, false);

                    foreach (var reader in value.Links.Select(l => Items.GetValueOrDefault(l)).OfType<Item>())
                    {
                        if (Definition.GetHashRowField(GetRuleClasses(reader.LayoutClass)) is not null)
                        {
                            reader.ReadAt = pushed.Position;
                        }
                    }

                    if (instruction.Value is null)
                    {
                        instruction.Value = loaded;

                        instruction.IsData = true;
                    }
                }
            }
        }
    }

    private void AddEvaluationStacks()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge is not null).ToLookup(i => i.Parent);

        foreach (var executor in Items.Values.Where(i => i.Address != 0).ToList())
        {
            if (Definition.GetEvaluationStack(GetRuleClasses(executor.LayoutClass)) is not { } rule
                || !fields.IsShown(executor.LayoutClass, rule.StackField)
                || FindField(executor.LayoutClass, rule.StackField) is not { } field
                || children[executor.Key].FirstOrDefault(c => c.Edge!.Field == rule.ProgramField) is not { } program)
            {
                continue;
            }

            var instructions = GetInstructions(children[program.Key]);

            if (instructions.Length == 0 || GetSlotCount(program, rule.DepthField, instructions) is not (> 0 and var slotCount))
            {
                continue;
            }

            var depths = instructions.Select(i => i?.Depth ?? ExpressionStackDepth.Unknown).ToArray();

            var current = Array.FindIndex(instructions, i => i is { IsCurrent: true });

            var stack = ReadPointer(executor.Address + (ulong)field.Offset);

            var live = stack == 0 ? 0 : current >= 0 && depths[current].IsKnown ? depths[current].Before : slotCount;

            for (var slot = 0; slot < slotCount; slot++)
            {
                var variant = slot < live ? stack + (ulong)(slot * Layout.RowBuffer.EntryField.Length) : 0;

                var producer = variant != 0 && current >= 0 && GetProducer(depths, current, slot) is { } index ? instructions[index] : null;

                AddStackSlot(executor, field, slot, variant, program, producer);
            }
        }
    }

    private Item?[] GetInstructions(IEnumerable<Item> children)
    {
        var found = children.Where(c => c is { Address: not 0, Edge.Index: >= 0 } && Layout.IsClass(c.LayoutClass, Layout.CodeInstruction.Name))
                            .ToList();

        var instructions = new Item?[found.Count == 0 ? 0 : found.Max(i => i.Edge!.Index) + 1];

        foreach (var instruction in found)
        {
            instructions[instruction.Edge!.Index] = instruction;
        }

        return instructions;
    }

    private int GetSlotCount(Item program, string depthField, Item?[] instructions)
    {
        if (FindField(program.LayoutClass, depthField) is { } field
            && TryReadNumber(program.Address + (ulong)field.Offset, field.Length, out var depth)
            && depth is > 0 and <= MaximumElements)
        {
            return (int)depth;
        }

        return instructions.Select(i => i?.Depth is { IsKnown: true } known ? known.SlotCount : 0).DefaultIfEmpty().Max();
    }

    private void AddStackSlot(Item executor, MemoryField field, int slot, ulong variant, Item program, Item? producer)
    {
        var key = GetLinkKey(executor.Key, field.Offset * MaximumElements + slot, 0);

        var locator = variant != 0 && VariantLocator.Read(Memory, -1, variant) is { } found
            ? new VariantLocator(found)
            : (VariantLocator?)null;

        var type = locator is null ? null : GetSlotType(variant, program, producer);

        var value = locator is { } read ? ReadStackValue(read, type) : null;

        var edge = new Edge(executor.Key, key, field.Offset * MaximumElements + slot)
        {
            Index = slot,
            Field = field.Name,
            Offset = field.Offset
        };

        var item = new Item(key, TraceCompileNodeType.EmbeddedObject, GetStatusText(locator), StackSlotName, 0, TracePosition.Unknown, null)
        {
            Level = executor.Level,
            Owner = executor,
            Parent = executor.Key,
            Edge = edge,
            Value = value,
            ValueType = type?.ToString(),
            IsData = value is not null,
            IsHeld = locator is { Length: 0 }
        };

        Items[key] = item;

        if (producer is not null)
        {
            item.Sources.Add(producer.Key);
        }

        if (locator is { Status: VariantStatus.Value, Length: > 0, Value: var pointer } && FindHolder(pointer) is { } holder)
        {
            item.Sources.Add(holder.Key);
        }
    }

    private SqlTypeInfo? GetSlotType(ulong variant, Item program, Item? producer)
    {
        var own = Memory.TryRead(variant + (ulong)Layout.RowBuffer.TypeField.Offset, out byte found) ? found : (byte)0;

        var operand = producer is { ReferenceIndex: >= 0 }
            ? GetReferenceType(ReadElement(ReadPointer(program.Address + (ulong)Layout.Expression.OperandsField.Offset),
                                           producer.ReferenceIndex))
            : null;

        return own == 0 || operand?.TypeId == own ? operand : new SqlTypeInfo(own, 0, 0, 0, 0, 0);
    }

    private string ReadStackValue(VariantLocator variant, SqlTypeInfo? type)
        => type is { } found && SqlTypeHelpers.TryGetSqlType(found.TypeId, out var sqlType)
            ? PlanOutputValueReader.ReadVariant(Memory, variant, sqlType, found.Precision, found.Scale) ?? variant.ToString()
            : variant.ToString();

    private static string GetStatusText(VariantLocator? variant)
        => variant?.Status is not { } status
            ? string.Empty
            : Enum.IsDefined(status) ? status.GetDescription() : $"0x{(byte)status:X2}";

    private Item? FindHolder(ulong pointer)
    {
        if (GetBlock(pointer) is >= 0 and var block)
        {
            var page = tree.Store.Blocks[block].Address;

            foreach (var ((_, workfilePage), key) in WorkfilePages)
            {
                if (workfilePage == page && Items.TryGetValue(key, out var found))
                {
                    return found;
                }
            }
        }

        return FindBox(pointer, null);
    }

    private (bool IsSteppable, TracePoint? Previous, TracePoint? Next) GetStep(Item item, string? name)
    {
        if (name is null
            || item.Address == 0
            || FindField(item.LayoutClass, name) is not { } field
            || GetBlock(item.Address) is not (>= 0 and var block))
        {
            return (false, null, null);
        }

        var address = item.Address + (ulong)field.Offset;

        var offset = (int)(address - tree.Store.Blocks[block].Address);

        return tree.Store.IsChanged(block, offset, field.Length)
            ? (true, GetPreviousStep(block, offset, field.Length, address), GetNextStep(block, offset, field.Length, address))
            : (false, null, null);
    }

    private TracePoint? GetNextStep(int block, int offset, int length, ulong address)
    {
        var element = ReadPointer(address);

        foreach (var write in tree.Store.GetChanges(block, offset, length, at, true))
        {
            if (!IsJump(element, write))
            {
                return tree.Store.GetPoint(write.Index);
            }

            element = ReadPointer(address, write.Position);
        }

        return null;
    }

    private TracePoint? GetPreviousStep(int block, int offset, int length, ulong address)
    {
        MemoryHistoryWrite? later = null;

        foreach (var write in tree.Store.GetChanges(block, offset, length, at, false))
        {
            if (later is { } candidate && !IsJump(ReadPointer(address, write.Position), candidate))
            {
                return tree.Store.GetPoint(candidate.Index);
            }

            later = write;
        }

        return later is { } first && !IsJump(0, first) ? tree.Store.GetPoint(first.Index) : null;
    }

    private bool IsJump(ulong element, MemoryHistoryWrite write)
    {
        if (element == 0 || !Elements.TryGetValue(element, out var item) || tree.Store.GetWriterSymbol(write) is not { Length: > 0 } writer)
        {
            return false;
        }

        return Definition.GetJumps(GetRuleClasses(item.LayoutClass))
                         .Any(r => r.Condition.Matches(writer)
                                   && GetFieldText(item.Address, item.LayoutClass, r.ConditionField) is { } condition
                                   && r.Condition.Matches(condition));
    }

    private ulong ReadPointer(ulong address, TracePosition position)
        => new MemoryHistoryReader(tree.Store, position).TryRead(address, out ulong value) ? value : 0;

    private Item? GetOperand(ILookup<long, Item> children, Item instruction, string field)
        => children[instruction.Key].FirstOrDefault(c => c.Edge!.Field == field)
           ?? instruction.Links.Where(t => instruction.LinkFields.GetValueOrDefault(t) == field)
                               .Select(t => Items.GetValueOrDefault(t))
                               .FirstOrDefault(i => i is not null);

    private (MemoryHistoryReader Memory, ulong Variant, TracePosition Position)? FindPushed(ulong executor, ulong next, int slot)
    {
        var layout = Layout.Executor;

        if (GetBlock(executor) is not (>= 0 and var block))
        {
            return null;
        }

        var field = executor + (ulong)layout.CurrentInstructionField.Offset;

        var current = (int)(field - tree.Store.Blocks[block].Address);

        TracePosition? latest = null;

        foreach (var write in tree.Store.GetWrites(block))
        {
            if (write.Position > at
                || write.Offset > current
                || current >= write.Offset + write.Length
                || latest is { } found && found >= write.Position)
            {
                continue;
            }

            if (new MemoryHistoryReader(tree.Store, write.Position).TryRead(field, out ulong pointer) && pointer == next)
            {
                latest = write.Position;
            }
        }

        if (latest is not { } position)
        {
            return null;
        }

        var memory = new MemoryHistoryReader(tree.Store, position);

        return memory.TryRead(executor + (ulong)layout.StackField.Offset, out ulong stack) && stack != 0
            ? (memory, stack + (ulong)(slot * Layout.RowBuffer.EntryField.Length), position)
            : null;
    }

    private string? ReadRecord(MemoryHistoryReader memory, ulong variant, TracePosition position)
        => VariantLocator.Read(memory, -1, variant) is { } locator
           && new VariantLocator(locator) is { Status: VariantStatus.Value, Value: > 0 } pushed
            ? tree.GetRecord(pushed.Value, position)
            : null;

    private string? ReadLoadedValue(MemoryHistoryReader memory, ulong variant, SqlTypeInfo? operandType)
    {
        var type = memory.TryRead(variant + (ulong)Layout.RowBuffer.TypeField.Offset, out byte own) && own != 0
            ? own
            : operandType?.TypeId ?? 0;

        var known = operandType is { } operand && operand.TypeId == type ? operand : default;

        return SqlTypeHelpers.TryGetSqlType(type, out var sqlType) && VariantLocator.Read(memory, -1, variant) is { } locator
            ? PlanOutputValueReader.ReadVariant(memory, new VariantLocator(locator), sqlType, known.Precision, known.Scale)
            : null;
    }

    private SqlTypeInfo? GetOperandType(ulong program, Item instruction)
        => Memory.TryRead(instruction.Address + (ulong)Layout.CodeInstruction.FirstParameterField.Offset, out int index)
           && ReadElement(ReadPointer(program + (ulong)Layout.Expression.OperandsField.Offset), index) is > 0 and var operand
            ? GetReferenceType(operand)
            : null;

    private SqlTypeInfo? GetReferenceType(ulong pointer)
    {
        if (pointer == 0)
        {
            return null;
        }

        var start = pointer;

        foreach (var rule in Definition.GetInterfaceRules())
        {
            if (FindField(rule.OffsetClass, rule.OffsetField) is { } part
                && GetVtableClass(pointer - (ulong)part.Offset) is { } ownerClass
                && ownerClass == GetVtableClass(pointer)
                && Layout.IsClass(ownerClass, rule.OwnerClass))
            {
                start = pointer - (ulong)part.Offset;

                break;
            }
        }

        if (GetVtableClass(start) is not { } className
            || Definition.GetTypeFields(GetRuleClasses(className)) is not { } names
            || FindField(className, names.Type) is not { } typeField
            || !Memory.TryRead(start + (ulong)typeField.Offset, out ulong header))
        {
            return null;
        }

        var details = FindField(className, names.Details) is { } detailsField
                      && Memory.TryRead(start + (ulong)detailsField.Offset, out ulong found)
            ? found
            : 0;

        return SqlTypeInfo.Create(header, details);
    }

    private void ReadCachedValues()
    {
        foreach (var item in Items.Values.Where(i => i.Address != 0).ToList())
        {
            if (Definition.GetCachedValue(GetRuleClasses(item.LayoutClass)) is not { } rule
                || ReadCachedValue(item.Address, item.LayoutClass, rule) is not { } value)
            {
                continue;
            }

            SetLoadedValue(item, value, true);

            if (FindField(item.LayoutClass, rule.ValueField) is { } valueField
                && ReadPointer(item.Address + (ulong)valueField.Offset) is > 0 and var target)
            {
                foreach (var read in Items.Values.Where(i => i.Address == target))
                {
                    if (read.Value is null)
                    {
                        SetLoadedValue(read, value, false);
                    }

                    item.Sources.Add(read.Key);
                }
            }
        }
    }

    private string? ReadCachedValue(ulong address, string className, TraceCompileDefinition.CachedValueRule rule)
    {
        if (FindField(className, rule.VariantField) is not { } variant)
        {
            return null;
        }

        var type = FindField(className, rule.TypeField) is { } typeField
            ? GetReferenceType(ReadPointer(address + (ulong)typeField.Offset))
            : null;

        return ReadLoadedValue(Memory, address + (ulong)variant.Offset, type);
    }

    private static void SetLoadedValue(Item item, string value, bool isHeld)
    {
        item.Value = value;

        item.IsData = true;

        item.IsHeld = isHeld;

        item.ValueProperty = new TraceCompileProperty(ValuePropertyName, value, true, isHeld, true);
    }

    private (ulong Address, string ClassName) FollowPath(ulong address, string className, IReadOnlyList<string> path)
    {
        foreach (var name in path)
        {
            if (address == 0 || FindField(className, name) is not { } field)
            {
                return (0, className);
            }

            address = ReadPointer(address + (ulong)field.Offset);

            className = GetObjectClass(address) ?? field.Target ?? className;
        }

        return (address, className);
    }

    private void MarkOutputs()
    {
        foreach (var item in Items.Values)
        {
            var rules = Definition.GetOutputs(GetRuleClasses(item.LayoutClass));

            item.IsOutput = rules.Any(r => r.Condition.Matches(GetFieldText(item.Address, item.LayoutClass, r.Field)));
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

            var row = new Item(key,
                               TraceCompileNodeType.EmbeddedObject,
                               token.TokenTypeName,
                               token.TokenTypeName,
                               address,
                               token.Position,
                               null)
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
                AddLink(rows[last], node.Key, null);
            }
        }
    }

    private bool IsUsed(Item item) => IsInUse(item.Address);

    private bool IsInUse(ulong address) => StageWriters.Contains(address) || IsRead(address);

    private void LeaveOut(ulong address, string? target)
    {
        if (address == 0 || (GetObjectClass(address) ?? target) is not { } className)
        {
            return;
        }

        LeftOut.Add(address);

        var classes = GetRuleClasses(className);

        foreach (var field in GetLinkFields(className).Where(f => f.Target is not null && Definition.IsOwned(classes, f.Name)))
        {
            if (ReadPointer(address + (ulong)field.Offset) is > 0 and var owned)
            {
                LeftOut.Add(owned);
            }
        }
    }

    private List<(ulong Writer, ulong Target, TracePosition Position)> GetStageWrites()
    {
        if (root < 0)
        {
            return [];
        }

        var span = tree.Stages[root].Span;

        return [.. tree.Writers.Where(w => w.Position >= span.From.Position && w.Position <= span.To.Position)];
    }

    private bool IsRead(ulong address)
    {
        if (root < 0)
        {
            return true;
        }

        var span = tree.Stages[root].Span;

        var block = GetBlock(address);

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

        var marks = new Dictionary<long, List<int>?>();

        foreach (var (item, rule, index) in references)
        {
            if (rule.MarkField is not null && !marks.ContainsKey(item.Parent))
            {
                marks[item.Parent] = ReadMarks(item.Parent, rule, children);
            }

            var position = !rule.IsRemaining
                ? index
                : marks.GetValueOrDefault(item.Parent) is { } marked
                    ? index >= 0 && index < marked.Count ? marked[index] : -1
                    : GetRemaining(item.Parent, rule.ArrayField, index, used);

            item.ReferenceIndex = position;

            var element = children[item.Parent].FirstOrDefault(c => c.Parent == item.Parent
                                                                    && c.Edge!.Field == rule.ArrayField
                                                                    && c.Edge.Index == position);

            if (rule.IsRemaining
                && Items.TryGetValue(item.Parent, out var program)
                && ReadElement(program.DirectValues, index) is not 0 and var pointer
                && (element is null || !IsSameBlock(pointer, element.Address)))
            {
                if (element is not null)
                {
                    RemoveTree(element);
                }

                PointerLinks.Add((item, rule.Field, pointer));
            }
            else if (element is not null)
            {
                element.Parent = item.Key;
            }
            else if (children[item.Parent].FirstOrDefault(c => c.Edge!.Field == rule.ArrayField && c.Edge.Index == position) is { } shared)
            {
                AddLink(item, shared.Key, rule.Field);
            }
        }
    }

    private List<int>? ReadMarks(long parent, TraceCompileDefinition.ReferenceRule rule, ILookup<long, Item> children)
    {
        if (!Items.TryGetValue(parent, out var owner)
            || FindField(owner.LayoutClass, rule.MarkField!) is not { } field
            || ReadPointer(owner.Address + (ulong)field.Offset) is not (> 0 and var bitmap))
        {
            return null;
        }

        var count = children[parent].Where(c => c.Edge!.Field == rule.ArrayField).Select(c => c.Edge!.Index + 1).DefaultIfEmpty(0).Max();

        var marked = new List<int>();

        for (var element = 0; element < count; element++)
        {
            if (!Memory.TryRead(bitmap + (ulong)(element / BitsPerByte), out byte bits))
            {
                return null;
            }

            if ((bits & (1 << (element % BitsPerByte))) != 0)
            {
                marked.Add(element);
            }
        }

        return marked;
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
            var kept = group.OrderBy(IsUnderHiddenField).ThenBy(i => !IsOrigin(i)).ThenBy(i => !IsInContainer(i)).ThenBy(GetDepth).First();

            if (kept.Type == TraceCompileNodeType.EmbeddedObject
                && kept.Edge is { Index: >= 0, Field: var field }
                && !(Items.TryGetValue(kept.Parent, out var owner) && Definition.IsEmbedded(GetRuleClasses(owner.LayoutClass), field!)))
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

            var isOrigin = IsOrigin(kept);

            foreach (var duplicate in group.Where(i => i != kept))
            {
                if (Items.TryGetValue(duplicate.Parent, out var parent)
                    && isOrigin
                    && duplicate.Edge?.Field is { } copy
                    && !IsOrigin(duplicate)
                    && !fields.IsShown(parent.LayoutClass, copy))
                {
                    parent.UnusedFields.Add(copy);
                }
                else if (parent is not null)
                {
                    AddLink(parent, kept.Key, duplicate.Edge?.Field, duplicate.Edge?.Index ?? -1);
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
                AddLink(parent, copy.Copies!.Value, copy.Edge?.Field, copy.Edge?.Index ?? -1);

                Items.Remove(copy.Key);
            }
        }
    }

    private void MarkCurrent()
    {
        foreach (var item in Items.Values.Where(i => i.Address != 0).ToList())
        {
            var classes = GetRuleClasses(item.LayoutClass);

            if (Definition.GetCurrentField(classes) is not { } name
                || FindField(item.LayoutClass, name) is not { } field)
            {
                continue;
            }

            if (Definition.GetCurrentList(classes) is not null)
            {
                continue;
            }

            var pointer = ReadPointer(item.Address + (ulong)field.Offset);

            var current = pointer == 0
                ? null
                : Items.Values.FirstOrDefault(i => i.Address == pointer && i.Type == TraceCompileNodeType.EmbeddedObject);

            if (current is null)
            {
                item.CurrentProperty = new TraceCompileProperty(name, string.Empty);

                continue;
            }

            current.IsCurrent = true;

            item.CurrentProperty = new TraceCompileProperty(name, (current.Edge?.Index ?? -1).ToString(CultureInfo.InvariantCulture));
        }
    }

    private void ReadCurrentIndexes()
    {
        foreach (var item in Items.Values.Where(i => i.Address != 0))
        {
            var classes = GetRuleClasses(item.LayoutClass);

            if (Definition.GetCurrentList(classes) is not { } list
                || Definition.GetCurrentField(classes) is not { } name
                || FindField(item.LayoutClass, name) is not { } field)
            {
                continue;
            }

            item.CurrentList = list;

            var pointer = ReadPointer(item.Address + (ulong)field.Offset);

            if (pointer == 0 || !Memory.TryRead(pointer, out int index))
            {
                item.CurrentProperty = new TraceCompileProperty(name, string.Empty);

                continue;
            }

            item.CurrentIndex = index;

            item.CurrentProperty = new TraceCompileProperty(name, index.ToString(CultureInfo.InvariantCulture));
        }
    }

    private void NestWrapped()
    {
        foreach (var item in Items.Values.Where(i => i.Edge?.Field is not null && Items.ContainsKey(i.Parent)).ToList())
        {
            var parent = Items[item.Parent];

            if (Definition.GetNest(GetRuleClasses(parent.LayoutClass), item.Edge!.Field!) is { } label)
            {
                item.Type = TraceCompileNodeType.EmbeddedObject;

                item.IsNested = true;

                item.Edge = item.Edge with { Index = -1, Field = label };
            }
        }
    }

    private void FoldValueSources()
    {
        foreach (var item in Items.Values.Where(i => i.Type == TraceCompileNodeType.EmbeddedObject).OrderByDescending(GetDepth).ToList())
        {
            var folded = item.ValueSources.Where(s => s.Type == TraceCompileNodeType.EmbeddedObject
                                                      && s.Parent == item.Key
                                                      && s.Links.Count == 0
                                                      && !Items.Values.Any(i => i.Parent == s.Key))
                             .ToList();

            foreach (var source in folded)
            {
                Items.Remove(source.Key);
            }

            if (item.ValueSources is [var single] && Definition.IsNamedValue(GetRuleClasses(single.LayoutClass)))
            {
                item.ValueName = single.Name;
            }
        }
    }

    private void Rehome(List<Item> orphans, ILookup<long, Item> children)
    {
        var removed = new HashSet<long>();

        var pending = new Stack<Item>(orphans);

        while (pending.TryPop(out var item))
        {
            if (removed.Add(item.Key))
            {
                foreach (var child in children[item.Key])
                {
                    pending.Push(child);
                }
            }
        }

        foreach (var child in orphans.SelectMany(o => children[o.Key]))
        {
            if (Edges.FindLast(e => e.Child == child.Key && !removed.Contains(e.Parent) && Items.ContainsKey(e.Parent)) is { } edge)
            {
                child.Parent = edge.Parent;

                child.Edge = edge;
            }
        }
    }

    private string? GetStack(Item item, IEnumerable<string> classes)
        => GetStackCounts(item, classes) switch
        {
            (> 0 and var taken, > 0 and var left) => $"{PopText} {taken}{ListSeparator}{PushText} {left}",
            (> 0 and var taken, _) => $"{PopText} {taken}",
            (_, > 0 and var left) => $"{PushText} {left}",
            _ => null
        };

    private (int Taken, int Left)? GetStackCounts(Item item, IEnumerable<string> classes)
    {
        if (Definition.GetStackField(classes) is not { } field
            || !int.TryParse(GetText(item, field), NumberStyles.Integer, CultureInfo.InvariantCulture, out var change))
        {
            return null;
        }

        var result = Definition.GetNoResults(classes)
                               .Any(r => r.Matches(GetFieldText(item.Address, item.LayoutClass, r.ConditionField)))
            ? 0
            : 1;

        var taken = Math.Max(change + result, 0);

        return (taken, taken - change);
    }

    private string? GetJumpText(Item item)
    {
        foreach (var rule in Definition.GetJumps(GetRuleClasses(item.LayoutClass)))
        {
            if (rule.Condition.Matches(GetFieldText(item.Address, item.LayoutClass, rule.ConditionField))
                && FindField(item.LayoutClass, rule.Field) is { } field
                && TryReadNumber(item.Address + (ulong)field.Offset, field.Length, out var target))
            {
                return $"{rule.Text} {target}";
            }
        }

        return null;
    }

    private string? GetMatchText(Item item)
    {
        foreach (var rule in Definition.GetMatches(GetRuleClasses(item.LayoutClass)))
        {
            if (rule.Condition.Matches(GetFieldText(item.Address, item.LayoutClass, rule.ConditionField))
                && FindField(item.LayoutClass, rule.Field) is { } field
                && TryReadNumber(item.Address + (ulong)field.Offset, field.Length, out var mask))
            {
                return rule.Format.GetText(Layout, mask);
            }
        }

        return null;
    }

    private void DetachBoxes()
    {
        foreach (var item in Items.Values.Where(i => i.Parent != NoParent && Definition.IsDetached(GetRuleClasses(i.LayoutClass))).ToList())
        {
            if (Items.TryGetValue(item.Parent, out var parent) && !StageTargets.Contains(item.Address))
            {
                AddLink(parent, item.Key, item.Edge?.Field);
            }

            item.Parent = NoParent;

            item.Edge = null;

            Detached.Add(item.Key);
        }
    }

    private void AttachRoots()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        void Remove(Item item)
        {
            Items.Remove(item.Key);

            foreach (var child in children[item.Key].Where(c => c.Parent == item.Key))
            {
                Remove(child);
            }
        }

        var orphans = Items.Values.Where(i => i.Parent == NoParent && !Definition.IsRoot(RootStage, i.Type) && !Detached.Contains(i.Key))
                                  .ToList();

        Rehome(orphans, children);

        foreach (var item in orphans)
        {
            Remove(item);
        }

        foreach (var item in Items.Values.Where(i => i.Parent == NoParent && Replaced.Contains(i.Address)).ToList())
        {
            if (Items.ContainsKey(item.Key))
            {
                Remove(item);
            }
        }

        var unused = Items.Values.Where(i => i.Parent == NoParent
                                             && (LeftOut.Contains(i.Address) || Definition.IsUsedOnly(RootStage, i.Type) && !IsUsed(i)))
                                 .ToList();

        foreach (var item in unused)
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

        StartAtNode();
    }

    private void StartAtNode()
    {
        if (root == TraceCompileTree.AllStages || Definition.GetStart(RootStage) is not { } type)
        {
            return;
        }

        var candidates = Items.Values.Where(i => i.Parent == root && i.Type == type).OrderBy(i => i.FromPosition).ToList();

        var children = Items.Values.ToLookup(i => i.Parent);

        if ((candidates.Find(c => LeadsTo(c, TraceCompileNodeType.Iterator, children)) ?? candidates.FirstOrDefault()) is not { } start)
        {
            return;
        }

        foreach (var item in Items.Values.Where(i => i.Parent == root && i != start).ToList())
        {
            if (item.Type == type || item.Type == TraceCompileNodeType.CompiledExpression)
            {
                RemoveTree(item);

                continue;
            }

            item.Parent = start.Key;

            item.Edge = null;
        }

        start.Parent = NoParent;

        start.Edge = null;

        Items.Remove(root);
    }

    private static bool LeadsTo(Item item, TraceCompileNodeType type, ILookup<long, Item> children)
    {
        var seen = new HashSet<long> { item.Key };

        var pending = new Stack<Item>([item]);

        while (pending.TryPop(out var next))
        {
            foreach (var child in children[next.Key].Where(c => seen.Add(c.Key)))
            {
                if (child.Type == type)
                {
                    return true;
                }

                pending.Push(child);
            }
        }

        return false;
    }

    private List<TraceCompileSnapshotNode> Order()
    {
        var children = Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

        var nodes = new List<TraceCompileSnapshotNode>();

        void Visit(Item item, (TraceCompileDefinition.PanelRule Rule, long Root)? panel, bool isPanelEnd, long? container)
        {
            string? GetKey(string key) => GetText(item, key);

            var text = Definition.GetText(item.Type, IsLinked(item) ? GetRuleClasses(item.LayoutClass) : []);

            var classes = GetRuleClasses(item.LayoutClass).Union(GetRuleClasses(item.Name)).ToList();

            var parentClasses = Items.TryGetValue(item.Parent, out var parent)
                ? GetRuleClasses(parent.LayoutClass).Union(GetRuleClasses(parent.Name)).ToList()
                : [];

            var field = item.Edge?.Field;

            var headings = Definition.GetHeadings(classes);

            var columns = GetColumns(item, headings);

            var stack = GetStack(item, classes);

            var third = stack
                        ?? (Definition.GetThirdText(classes) is { } template ? TraceCompileDefinition.Format(template, GetKey) : null);

            var stepRule = Definition.GetStep(classes);

            var step = GetStep(item, stepRule?.Field);

            var containerRule = Definition.GetContainer(classes);

            nodes.Add(new TraceCompileSnapshotNode(item.Key,
                                                   item.Parent,
                                                   item.Type,
                                                   item.Name,
                                                   item.PageAddress ?? item.Address,
                                                   item.FromPosition)
            {
                Stage = item.Type == TraceCompileNodeType.Stage ? (int)item.Key : -1,
                Index = item.Edge?.Index ?? -1,
                Field = item.Edge?.Field,
                Offset = item.Edge?.Offset ?? -1,
                FieldOffsets = GetFieldOffsets(item.LayoutClass),
                ObjectSize = GetKnownSize(item.LayoutClass),
                FieldAddress = GetFieldAddress(item, parent),
                GroupId = item.GroupId,
                ChildGroups = item.ChildGroups,
                ValueType = item.ValueType,
                Value = item.Value,
                ValueName = item.ValueName,
                IsData = item.IsData,
                IsHeld = item.IsHeld,
                IsFed = item.IsFed,
                IsUpdated = UpdatedNodes.Contains(item.Key) && !IdleNodes.ContainsKey(item.Key),
                IdleRoot = IdleNodes.TryGetValue(item.Key, out var idleRoot) ? idleRoot : null,
                ObjectClass = item.ObjectClass,
                LayoutClass = item.LayoutClass,
                NamingAddress = item.NamingAddress,
                Links = [.. item.Links.Distinct()],
                Fills = [.. item.Fills.Distinct().Where(t => !IsFilledThroughSender(item, t))],
                Sources = GetSources(item),
                Via = [.. item.Via.Where(v => v != item.Key && Items.ContainsKey(v) && !IdleNodes.ContainsKey(v)).Distinct()],
                LinkFields = item.LinkFields,
                LinkIndexes = item.LinkIndexes,
                LinkValues = item.LinkValues,
                Properties = [.. new[] { item.ValueProperty }.OfType<TraceCompileProperty>(),
                              .. GetProperties(item, classes),
                              .. GetAddressFields(item, classes, children),
                              .. new[] { item.ReadProperty, item.CurrentProperty }
                                     .OfType<TraceCompileProperty>()
                                     .Where(p => !fields.IsHidden(item.LayoutClass, p.Name))],
                UnusedFields = [.. item.UnusedFields.Distinct()],
                EmptyFields = [.. GetEmptyFields(item, children)],
                IsList =item.Type != TraceCompileNodeType.EmbeddedObject && Definition.IsList(classes),
                IsNested = item.IsNested,
                Headings = GetHeadings(item, headings, columns),
                Cells = GetCells(item, headings, columns, third, children),
                IsCurrent = item.IsCurrent,
                CurrentList = item.CurrentList,
                CurrentIndex = item.CurrentIndex,
                IsSteppable = step.IsSteppable,
                PreviousStep = step.Previous,
                NextStep = step.Next,
                StepTurnsOn = stepRule?.TurnedOn,
                IsOwned = field is not null && (Definition.IsOwned(parentClasses, field) || Definition.IsOwned(classes)) || IsSent(item),
                IsInput = field is not null && Definition.IsInput(parentClasses, field),
                IsRight = field is not null && Definition.IsRight(parentClasses, field),
                IsCollapsed = field is not null && Definition.IsCollapsed(parentClasses, field),
                IsFromHeader = field is not null && Definition.IsFromHeader(parentClasses, field),
                IsObjectLink = field is not null && Definition.IsObjectLink(parentClasses, field),
                IsBottomRight = field is not null && Definition.IsBottomRight(parentClasses, field),
                IsOutput = item.IsOutput,
                IsOutside = item.IsOutside,
                IsDetached = Detached.Contains(item.Key),
                FillLabels = item.FillLabels,
                IdleFills = [.. item.FillLabels.Where(f => IsPathNotTaken(f.Value)).Select(f => f.Key)],
                Title = TraceCompileDefinition.Format(text.Title, GetKey),
                Detail = !IsHeadingShown(item, headings, DetailHeading)
                    ? string.Empty
                    : TraceCompileDefinition.Format(text.Detail, GetKey),
                Panel = panel?.Rule.Name,
                Align = Definition.GetAlign(classes),
                Stack = stack,
                Container = containerRule is not null ? item.Key : container,
                ContainerTitle = containerRule?.Title is { } title ? TraceCompileDefinition.Format(title, GetKey) : null,
                ContainerColour = containerRule?.Colour,
                ContainerIcon = containerRule?.Icon,
                PanelRoot = panel?.Root
            });

            var ordered = item.Type == TraceCompileNodeType.Stage
                ? children[item.Key].OrderBy(c => c.FromPosition)
                : children[item.Key].OrderBy(c => c.Edge?.Order ?? int.MaxValue).ThenBy(c => c.FromPosition);

            (TraceCompileDefinition.PanelRule Rule, long Root)? GetChildPanel(Item child)
            {
                if (panel is { } current && (!isPanelEnd || IsSent(child)))
                {
                    return current;
                }

                return child.Edge?.Field is { } name && Definition.GetPanel(classes, name) is { } rule ? (rule, child.Key) : null;
            }

            foreach (var child in ordered)
            {
                var childPanel = GetChildPanel(child);

                var own = Definition.IsContainer(classes) ? item.Key : container;

                var childContainer = own is not null && child.Edge?.Field is { } through && Definition.IsContainerField(classes, through)
                    ? own
                    : null;

                Visit(child,
                      childPanel,
                      childPanel is { } entered && (child.Edge?.Field == entered.Rule.EndField || IsSent(child)),
                      childContainer);
            }
        }

        var roots = Items.Values.Where(i => i.Parent == NoParent)
                                .OrderBy(i => i.Type == TraceCompileNodeType.Stage ? i.Key : long.MaxValue)
                                .ToList();

        foreach (var root in roots)
        {
            Visit(root, null, false, null);
        }

        DropContainedFills(nodes);

        return nodes;
    }

    internal static void DropContainedFills(List<TraceCompileSnapshotNode> nodes)
    {
        var containers = new Dictionary<long, long>();

        foreach (var node in nodes)
        {
            if (node.Container is { } container)
            {
                containers.TryAdd(node.Key, container);
            }
        }

        var linked = nodes.Where(n => n.Container is not null)
                          .SelectMany(n => n.Links.Select(l => (Container: n.Container!.Value, Target: l)));

        var owned = nodes.Where(n => containers.ContainsKey(n.Parent)).Select(n => (Container: containers[n.Parent], Target: n.Key));

        var reached = linked.Concat(owned).ToHashSet();

        for (var index = 0; index < nodes.Count; index++)
        {
            var node = nodes[index];

            var kept = node.Fills.Where(t => !(containers.TryGetValue(t, out var container)
                                               && node.Container != container
                                               && reached.Contains((container, node.Key))))
                                 .ToList();

            if (kept.Count < node.Fills.Count)
            {
                nodes[index] = node with { Fills = kept };
            }
        }
    }

    private static void AddLink(Item item, long target, string? field, int index = -1)
    {
        item.Links.Add(target);

        if (field is not null)
        {
            item.LinkFields.TryAdd(target, field);
        }

        if (index >= 0)
        {
            if (!item.LinkIndexes.TryGetValue(target, out var indexes))
            {
                indexes = [];

                item.LinkIndexes[target] = indexes;
            }

            indexes.Add(index);
        }
    }

    private List<TraceCompileProperty> GetProperties(Item item, IReadOnlyList<string> classes)
        => item.Type == TraceCompileNodeType.Stage || item is { Type: TraceCompileNodeType.EmbeddedObject, IsNested: false }
            ? []
            : [.. Definition.GetProperties(classes).Concat(fields.GetShown(item.LayoutClass)
                                                                 .Where(f => FindField(item.LayoutClass, f) is { Target: null }
                                                                             && !Definition.IsLinkOnly(classes, f)))
                                                   .Distinct()
                                                   .Where(f => !fields.IsHidden(item.LayoutClass, f)
                                                               && IsListed(item, classes, f)
                                                               && !Definition.IsEvaluationStack(classes, f))
                                                   .Select(f => (Name: f, Value: GetPropertyText(item, f)))
                                                   .Where(p => p.Value is { Length: > 0 }
                                                               || fields.IsShown(item.LayoutClass, p.Name)
                                                               || (item.Address != 0 && FindField(item.LayoutClass, p.Name) is not null))
                                                   .SelectMany(p => GetFieldProperties(item, p.Name, p.Value))];

    private List<TraceCompileProperty> GetFieldProperties(Item item, string field, string? value)
        => GetPointerArrayProperties(item, field)
           ?? [new TraceCompileProperty(field,
                                        value ?? string.Empty,
                                        Address: GetPointerAddress(item, field),
                                        IsId: GetIdField(item, field) is not null,
                                        Page: GetPage(item, field))];

    private List<TraceCompileProperty>? GetPointerArrayProperties(Item item, string field)
    {
        if (FindField(item.LayoutClass, field) is not { IsPointerArray: true } arrayField
            || item.Address == 0
            || !Memory.TryRead(item.Address + (ulong)arrayField.Offset, out ulong pointer)
            || labels.GetPointerArray(pointer, at) is not { } elements)
        {
            return null;
        }

        return [.. elements.Select(e => new TraceCompileProperty(field,
                                                                  GetPointerText(e.Value),
                                                                  Address: e.Value,
                                                                  Index: e.Offset / PointerSize))];
    }

    private string? GetPropertyText(Item item, string field)
    {
        if (GetPointerField(item, field) is { } pointerField)
        {
            if (item.Address == 0 || !Memory.TryRead(item.Address + (ulong)pointerField.Offset, out ulong pointer))
            {
                return null;
            }

            if (pointer != 0
                && pointerField.Target is { } target
                && Definition.GetCachedValue(GetRuleClasses(target)) is { } rule
                && ReadCachedValue(pointer, target, rule) is { } value)
            {
                return value;
            }

            return GetPointerText(pointer);
        }

        if (GetIdField(item, field) is { } idField)
        {
            return GetIdText(item.Address, idField);
        }

        return field != ValueKey && FindField(item.LayoutClass, field) is not null
            ? GetFieldText(item.Address, item.LayoutClass, field)
            : GetText(item, field);
    }

    private string GetPointerText(ulong pointer)
    {
        var address = MemoryValueText.GetAddressText(pointer);

        return labels.GetPointerDescription(pointer, at) is { } description ? $"{address} {description}" : address;
    }

    private MemoryField? GetPointerField(Item item, string field)
        => FindField(item.LayoutClass, field) is { IsPointer: true, IsFunction: false, IsLiteral: false, IsText: false } pointerField
            ? pointerField
            : null;

    private MemoryField? GetIdField(Item item, string field)
        => FindField(item.LayoutClass, field) is { IsBytes: false, Format.IsId: true } idField ? idField : null;

    private string? GetIdText(ulong address, MemoryField field)
    {
        if (address == 0
            || field.Format is not { } format
            || !TryReadNumber(address + (ulong)field.Offset, field.Length, out var value)
            || format.GetId(value, format.IsHoBtId ? null : tree) is not (var id, var name))
        {
            return null;
        }

        return name is null ? id : $"{id} {name}";
    }

    private PageAddress? GetPage(Item item, string field)
        => FindField(item.LayoutClass, field) is { IsBytes: false, Format: { IsPage: true } format } pageField
           && item.Address != 0
           && TryReadNumber(item.Address + (ulong)pageField.Offset, pageField.Length, out var value)
            ? format.GetPage(value)
            : null;

    private ulong? GetPointerAddress(Item item, string field)
        => GetPointerField(item, field) is { } pointerField
            ? item.Address != 0 ? ReadPointer(item.Address + (ulong)pointerField.Offset) : 0
            : null;

    private List<string> GetColumns(Item item, IReadOnlyList<string> headings)
        => headings.Count == 0 && item is not { Type: TraceCompileNodeType.EmbeddedObject, IsNested: false }
            ? []
            : [.. GetTickedFields(item)
                        .Where(f => f != TraceCompileFields.ValueField && !headings.Contains(f))
                        .Select(f => (Name: f, Field: FindField(item.LayoutClass, f)))
                        .Where(f => f.Field is not null)
                        .OrderBy(f => f.Field!.Offset)
                        .Select(f => f.Name)];

    private bool IsHeadingShown(Item item, IReadOnlyList<string> headings, int heading)
        => heading >= headings.Count || !fields.IsHidden(item.LayoutClass, headings[heading]);

    private List<string> GetHeadings(Item item, IReadOnlyList<string> headings, List<string> columns)
    {
        if (headings.Count == 0)
        {
            return [];
        }

        List<string> shown = [headings[0], IsHeadingShown(item, headings, DetailHeading) ? headings[DetailHeading] : string.Empty];

        if (headings.Count > ThirdHeading && IsHeadingShown(item, headings, ThirdHeading))
        {
            shown.Add(headings[ThirdHeading]);
        }

        return [.. shown, .. columns];
    }

    private List<TraceCompileProperty> GetCells(Item item,
                                                IReadOnlyList<string> headings,
                                                List<string> columns,
                                                string? third,
                                                ILookup<long, Item> children)
    {
        List<TraceCompileProperty> cells = headings.Count > ThirdHeading && IsHeadingShown(item, headings, ThirdHeading)
            ? [new TraceCompileProperty(headings[ThirdHeading], third ?? string.Empty)]
            : [];

        return [.. cells,
                .. columns.Select(c => GetLinkedName(item, c, children) is { } name
                                      ? new TraceCompileProperty(c, name)
                                      : new TraceCompileProperty(c,
                                                                 GetPropertyText(item, c) ?? string.Empty,
                                                                 Address: GetPointerAddress(item, c),
                                                                 IsId: GetIdField(item, c) is not null))];
    }

    private string? GetLinkedName(Item item, string field, ILookup<long, Item> children)
        => children[item.Key].FirstOrDefault(c => c.Edge?.Field == field)?.Name
           ?? item.LinkFields.Where(l => l.Value == field && Items.ContainsKey(l.Key)).Select(l => Items[l.Key].Name).FirstOrDefault();

    private bool IsTicked(string className, string field)
        => fields.IsShown(className, field) || (GetDefaultFields(className).Contains(field) && !fields.IsHidden(className, field));

    private IEnumerable<string> GetTickedFields(Item item)
        => GetDefaultFields(item.LayoutClass).Where(f => !item.UnusedFields.Contains(f) && !fields.IsHidden(item.LayoutClass, f))
                                             .Concat(fields.GetShown(item.LayoutClass))
                                             .Distinct();

    private HashSet<string> GetDefaultFields(string className)
    {
        if (!DefaultFields.TryGetValue(className, out var found))
        {
            found = [.. tree.GetFieldChoices(className, root).Where(c => c.IsDefault).Select(c => c.Name)];

            DefaultFields[className] = found;
        }

        return found;
    }

    private bool IsColumn(IReadOnlyList<string> classes, string className, string field)
        => fields.IsShown(className, field) && Definition.GetHeadings(classes).Count > 0;

    private void NameColumns()
    {
        foreach (var item in Items.Values.Where(i => i.Value is null))
        {
            if (Definition.GetColumnName(GetRuleClasses(item.LayoutClass)) is not { } rule
                || FindField(item.LayoutClass, rule.OrdinalField) is not { } ordinalField
                || !TryReadNumber(item.Address + (ulong)ordinalField.Offset, ordinalField.Length, out var ordinal)
                || FindOwner(item, rule.OwnerClass) is not { } owner
                || FindField(owner.LayoutClass, rule.HoBtField) is not { } hobtField
                || !TryReadNumber(owner.Address + (ulong)hobtField.Offset, hobtField.Length, out var hobt))
            {
                continue;
            }

            item.Value = tree.GetColumnName(hobt, (int)ordinal);
        }
    }

    private List<long> GetSources(Item item)
    {
        var sources = item.Sources.Concat(item.ValueSources.Select(s => s.Key)).ToList();

        if (sources.Count == 0 && item.IsData)
        {
            sources.AddRange(item.Links);
        }

        return [.. sources.Where(s => s != item.Key && Items.ContainsKey(s) && !IdleNodes.ContainsKey(s)).Distinct()];
    }

    private void ReadHashRows()
    {
        var rows = new Dictionary<(ulong Partition, TracePosition At), ulong>();

        foreach (var item in Items.Values.Where(i => i.Address != 0).ToList())
        {
            if (Definition.GetHashRowField(GetRuleClasses(item.LayoutClass)) is not { } name
                || FindField(item.LayoutClass, name) is not { } field
                || ReadPointer(item.Address + (ulong)field.Offset) is not (> 0 and var partitionField)
                || ReadPointer(partitionField) is not (> 0 and var partition))
            {
                continue;
            }

            var readAt = item.ReadAt ?? at;

            if (!rows.TryGetValue((partition, readAt), out var row))
            {
                row = TraceHashTableReader.GetCurrentRow(tree.Store, partition, readAt);

                rows[(partition, readAt)] = row;
            }

            if (row == 0
                || GetBlock(row) is not (>= 0 and var block)
                || !WorkfilePages.TryGetValue((partition, tree.Store.Blocks[block].Address), out var key)
                || !Items.TryGetValue(key, out var page))
            {
                continue;
            }

            item.Sources.Add(key);

            AddLink(item, page.Parent, name);

            page.IsCurrent = true;

            page.IsHeld = true;
        }
    }

    private IEnumerable<TraceCompileProperty> GetAddressFields(Item item, IReadOnlyList<string> classes, ILookup<long, Item> children)
        => item.AddressFields.Distinct()
                             .Where(p => !Definition.GetProperties(classes).Contains(p.Name)
                                         && !IsHiddenField(item, p.Name)
                                         && !item.LinkFields.ContainsValue(p.Name)
                                         && !children[item.Key].Any(c => c.Edge?.Field == p.Name));

    private static IEnumerable<string> GetEmptyFields(Item item, ILookup<long, Item> children)
        => item.EmptyFields.Distinct()
                           .Where(f => !item.LinkFields.ContainsValue(f) && !children[item.Key].Any(c => c.Edge?.Field == f));

    private void HideFields()
    {
        foreach (var item in Items.Values.Where(i => fields.IsHidden(i.LayoutClass, TraceCompileFields.ValueField)))
        {
            item.Value = null;

            item.IsData = false;

            item.IsHeld = false;

            item.ValueProperty = null;
        }

        foreach (var item in Items.Values.Where(i => i.Edge?.Field is { } field && IsHidden(i.Parent, field)).ToList())
        {
            if (Items.ContainsKey(item.Key))
            {
                RemoveTree(item);
            }
        }

        foreach (var item in Items.Values)
        {
            foreach (var (target, field) in item.LinkFields.Where(l => IsHidden(item.Key, l.Value)).ToList())
            {
                item.Links.Remove(target);

                item.LinkFields.Remove(target);
            }
        }

        bool IsHidden(long owner, string field) => Items.TryGetValue(owner, out var parent) && IsHiddenField(parent, field);
    }

    private bool IsHiddenField(Item parent, string field)
        => GetRuleClasses(parent.LayoutClass) is var classes
           && (fields.IsHidden(parent.LayoutClass, field)
               || IsColumn(classes, parent.LayoutClass, field)
               || (Definition.IsOptional(classes, field) && !fields.IsShown(parent.LayoutClass, field))
               || (FindField(parent.LayoutClass, field) is not null
                   && Definition.IsStartedOff(RootStage, classes, field)
                   && !fields.IsShown(parent.LayoutClass, field)));

    private bool IsUnderHiddenField(Item item)
    {
        var depth = 0;

        for (var current = item;
             current.Edge?.Field is { } field && Items.TryGetValue(current.Parent, out var parent) && depth <= Items.Count;
             current = parent)
        {
            if (IsHiddenField(parent, field))
            {
                return true;
            }

            depth++;
        }

        return false;
    }

    private bool IsOrigin(Item item)
        => item.Edge?.Field is { } field
           && Items.TryGetValue(item.Parent, out var parent)
           && Definition.IsOrigin(GetRuleClasses(parent.LayoutClass), field);

    private bool IsInContainer(Item item)
    {
        var depth = 0;

        for (var current = item; depth <= Items.Count; depth++)
        {
            if (Definition.IsContainer(GetRuleClasses(current.LayoutClass)))
            {
                return true;
            }

            if (current.Edge?.Field is not { } field
                || !Items.TryGetValue(current.Parent, out var parent)
                || !Definition.IsContainerField(GetRuleClasses(parent.LayoutClass), field))
            {
                return false;
            }

            current = parent;
        }

        return false;
    }

    private void MarkHolders()
    {
        foreach (var item in Items.Values.Where(i => i.IsData && Definition.IsHolder(GetRuleClasses(i.LayoutClass))))
        {
            item.IsHeld = true;
        }
    }

    private void ReadRowRecords()
    {
        foreach (var item in Items.Values.Where(i => i.Address != 0 && i.Value is null))
        {
            if (Definition.GetRecord(GetRuleClasses(item.LayoutClass)) is not { } rule
                || FindField(item.LayoutClass, rule.Field) is not { } field)
            {
                continue;
            }

            var readAt = GetLastFill(item.Address) ?? GetLastFill(item) ?? at;

            var memory = readAt == at ? Memory : new MemoryHistoryReader(tree.Store, readAt);

            if (!memory.TryRead(item.Address + (ulong)field.Offset, out ulong pointer)
                || pointer is < MinimumAddress or > MaximumAddress
                || ReadRecord(item, rule, pointer, memory, readAt) is not { } record)
            {
                continue;
            }

            item.Value = record;

            item.IsData = true;

            item.ValueProperty = new TraceCompileProperty(RecordName, record, true);

            if (Items.TryGetValue(item.Parent, out var owner))
            {
                owner.Sources.Add(item.Key);
            }

            if (GetBlock(pointer) is >= 0 and var block
                && RecordPages.TryGetValue(tree.Store.Blocks[block].Address, out var pageKey)
                && Items.TryGetValue(pageKey, out var page))
            {
                item.Sources.Add(pageKey);

                page.IsCurrent = true;

                page.IsHeld = true;
            }
        }
    }

    private string? ReadRecord(Item item,
                               TraceCompileDefinition.RecordRule rule,
                               ulong pointer,
                               MemoryHistoryReader memory,
                               TracePosition readAt)
    {
        if (rule.SlotField is null)
        {
            return tree.GetRecord(pointer, readAt);
        }

        return FindField(item.LayoutClass, rule.SlotField) is { } slotField
               && memory.TryRead(item.Address + (ulong)slotField.Offset, out int slot)
            ? tree.GetBufferRecord(pointer, slot, readAt)
            : null;
    }

    private TracePosition? GetLastFill(Item item) => Items.TryGetValue(item.Parent, out var owner) ? GetLastFill(owner.Address) : null;

    private TracePosition? GetLastFill(ulong address)
        => GetBlock(address) is >= 0 and var block && LastFills.TryGetValue(block, out var position) ? position : null;

    private Dictionary<int, TracePosition> GetLastFills()
    {
        var lastFills = new Dictionary<int, TracePosition>();

        foreach (var fill in tree.Fills.Where(f => f.Position <= at))
        {
            if (GetBlock(fill.Source) is >= 0 and var block
                && (!lastFills.TryGetValue(block, out var last) || last < fill.Position))
            {
                lastFills[block] = fill.Position;
            }
        }

        return lastFills;
    }

    private ulong ReadFieldPointer(ulong address, MemoryField field)
        => GetLastFill(address) is { } filled
           && ReadPointer(address + (ulong)field.Offset, filled) is >= MinimumAddress and <= MaximumAddress and var row
           && GetObjectClass(row) is { } className
           && Definition.GetRecord(GetRuleClasses(className)) is not null
            ? row
            : ReadPointer(address + (ulong)field.Offset);

    private void LinkSameColumns()
    {
        var columns = new List<(Item Item, Item Owner, ulong HoBt, ulong Ordinal)>();

        foreach (var item in Items.Values.Where(i => i.Address != 0))
        {
            if (Definition.GetSameColumn(GetRuleClasses(item.LayoutClass)) is not { } rule
                || FindField(item.LayoutClass, rule.OrdinalField) is not { } ordinalField
                || !TryReadNumber(item.Address + (ulong)ordinalField.Offset, ordinalField.Length, out var ordinal)
                || FindOwner(item, rule.OwnerClass) is not { } owner
                || FindField(owner.LayoutClass, rule.HoBtField) is not { } hobtField
                || !TryReadNumber(owner.Address + (ulong)hobtField.Offset, hobtField.Length, out var hobt))
            {
                continue;
            }

            columns.Add((item, owner, hobt, ordinal));
        }

        var counts = columns.GroupBy(c => c.Owner.Key).ToDictionary(g => g.Key, g => g.Count());

        var operands = Items.Values.Where(i => i.Taken.Count > 0)
                                   .SelectMany(i => Items.Values.Where(o => o.Parent == i.Key).Select(o => (Operand: o.Key, Instruction: i)))
                                   .ToLookup(o => o.Operand, o => o.Instruction);

        foreach (var column in columns)
        {
            LinkWrittenColumn(column.Item, operands);
        }

        foreach (var column in columns.GroupBy(c => (c.HoBt, c.Ordinal)))
        {
            var writer = column.MaxBy(c => counts[c.Owner.Key]);

            if (counts[writer.Owner.Key] <= 1 || GetOwnerBox(writer.Item) is not { } box)
            {
                continue;
            }

            foreach (var reader in column.Where(c => counts[c.Owner.Key] == 1))
            {
                AddLink(reader.Item, box.Key, SameColumnField);
            }
        }
    }

    private void LinkWrittenColumn(Item column, ILookup<long, Item> operands)
    {
        if (FindOwner(column, ValueClass) is not { } target
            || operands[target.Key].FirstOrDefault() is not { } instruction
            || GetElementIndex(column) is not (>= 0 and var index)
            || index >= instruction.Taken.Count)
        {
            return;
        }

        column.Sources.Add(instruction.Taken[index].Key);

        column.Via.Add(instruction.Key);

        for (var owner = Items.GetValueOrDefault(column.Parent); owner is not null; owner = Items.GetValueOrDefault(owner.Parent))
        {
            column.Via.Add(owner.Key);

            if (owner == target)
            {
                break;
            }
        }

        if (!InsertedColumns.TryGetValue(target.Key, out var inserted))
        {
            inserted = [];

            InsertedColumns[target.Key] = inserted;
        }

        inserted.Add(column.Key);
    }

    private void LinkSortInserts()
    {
        foreach (var item in Items.Values.Where(i => i.Address != 0 && Definition.IsSortInsert(GetRuleClasses(i.LayoutClass))).ToList())
        {
            if (GetBlock(item.Address) is not (>= 0 and var block)
                || !SortRecordPages.TryGetValue(tree.Store.Blocks[block].Iterator, out var sort)
                || !Items.TryGetValue(sort.Descriptor, out var descriptor))
            {
                continue;
            }

            List<long> columns = InsertedColumns.TryGetValue(item.Key, out var inserted) ? inserted : [item.Key];

            foreach (var page in sort.Pages.Select(p => Items.GetValueOrDefault(p)).OfType<Item>())
            {
                page.Sources.AddRange(columns);

                page.IsFed = true;
            }

            if (Items.GetValueOrDefault(columns[0]) is { } column && GetOwnerBox(column) is { } box && box != descriptor)
            {
                AddLink(box, descriptor.Key, null);
            }
        }
    }

    private Item? FindOwner(Item item, string ownerClass)
    {
        var owner = Items.GetValueOrDefault(item.Parent);

        for (var step = 0; step < MaximumOwnerSteps && owner is not null; step++)
        {
            if (Layout.IsClass(owner.LayoutClass, ownerClass))
            {
                return owner;
            }

            owner = Items.GetValueOrDefault(owner.Parent);
        }

        return null;
    }

    private bool IsListed(Item item, IReadOnlyList<string> classes, string field)
        => Definition.GetReplaced(classes, field) is not { } replaced
           || FindField(item.LayoutClass, replaced) is not { } source
           || IsWorkedOut(item.Address, item.LayoutClass, field, source);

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
        RoleKey => item.Role ?? (item.Edge is { Index: >= 0 } edge && Items.TryGetValue(item.Parent, out var parent)
            ? Definition.GetRole(GetRuleClasses(parent.Name), edge.Index)
            : null),
        ValueTypeKey => item.ValueType,
        JumpKey => GetJumpText(item),
        MatchKey when GetMatchText(item) is { } match => match,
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

        if (field.IsFunction || field.IsLiteral)
        {
            return ReadPointer(fieldAddress) is > 0 and var code ? tree.GetSymbol(code) : null;
        }

        if (field.Target is not null && !field.IsArray && !field.IsObjectArray)
        {
            return GetTargetText(ReadPointer(fieldAddress), field.Target);
        }

        if (field.IsText)
        {
            return WideTextReader.Read(Memory, ReadPointer(fieldAddress));
        }

        if (!field.IsNumber || !TryReadNumber(fieldAddress, field.Length, out var value))
        {
            return null;
        }

        return MemoryValueText.GetText(Layout, field, value, tree);
    }

    private string? GetTargetText(ulong address, string target)
    {
        if (address == 0 || !Visiting.Add(address))
        {
            return null;
        }

        var className = GetObjectClass(address) is { } found && Layout.IsClass(found, target) ? found : target;

        var text = tree.GetName(address) ?? Definition.GetValueText(GetRuleClasses(className), k => GetFieldText(address, className, k));

        Visiting.Remove(address);

        return text;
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

    private IReadOnlyList<string> GetRuleClasses(string className) => tree.GetRuleClasses(className);

    private MemoryField? FindField(string className, string name) => GetFields(className).Find(f => f.Name == name);

    private List<MemoryField> GetFields(string className)
    {
        if (!FieldsByClass.TryGetValue(className, out var fields))
        {
            fields = Layout.GetFields(className);

            FieldsByClass[className] = fields;
        }

        return fields;
    }

    private Dictionary<string, int> GetFieldOffsets(string className)
    {
        if (!FieldOffsetsByClass.TryGetValue(className, out var offsets))
        {
            offsets = [];

            foreach (var field in GetFields(className))
            {
                offsets.TryAdd(field.Name, field.Offset);
            }

            FieldOffsetsByClass[className] = offsets;
        }

        return offsets;
    }

    private ulong GetFieldAddress(Item item, Item? parent)
        => item.Edge is { Index: < 0, Offset: >= 0, Field: { } field } edge
           && parent is { Address: not 0 }
           && GetFieldOffsets(parent.LayoutClass).TryGetValue(field, out var offset)
           && offset == edge.Offset
            ? parent.Address + (ulong)offset
            : 0;

    private int GetKnownSize(string className)
    {
        if (className.Length == 0)
        {
            return 0;
        }

        if (!SizesByClass.TryGetValue(className, out var size))
        {
            size = Layout.GetKnownSize(className);

            SizesByClass[className] = size;
        }

        return size;
    }

    private int GetBlock(ulong address) => Memory.GetBlock(address);

    private static long GetFieldKey(long owner, MemoryField field, int index)
        => GetLinkKey(owner, field.Offset * MaximumElements + Math.Max(index, 0), 0);

    private static long GetLinkKey(long owner, int offset, ulong address)
    {
        var key = unchecked((long)(((ulong)owner * LinkMultiplier) ^ (address * LinkAddressMultiplier) ^ (ulong)offset) | long.MinValue);

        return key == NoParent ? key - 1 : key;
    }

    private TracePosition GetWritten(ulong address)
    {
        if (GetBlock(address) is not (>= 0 and var block))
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
        => GetBlock(address) is >= 0 and var block && tree.Store.Blocks[block].Address == address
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
    {
        if (!ClassesByAddress.TryGetValue(address, out var className))
        {
            className = Known.TryGetValue(address, out var item) && !IsReused(address, item)
                ? item.ClassName
                : tree.IteratorWrappers.TryGetValue(address, out var wrapper) && wrapper.From <= at
                    ? wrapper.ClassName
                    : tree.GetClass(address, at);

            ClassesByAddress[address] = className;
        }

        return className;
    }

    private string? GetStaticClass(ulong address, string target)
        => GetBlock(address) < 0 && tree.GetStaticClass(address) is { } className && Layout.IsClass(className, target) ? className : null;

    private bool IsReused(ulong address, TraceCompileTreeObject item)
        => GetBlock(address) is >= 0 and var block && tree.Store.Blocks[block].FromPosition > item.FromPosition;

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

        if (length is <= 0 or > sizeof(ulong))
        {
            return false;
        }

        return Memory.Read(address, MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref value, 1))[..length]) == length;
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

        public string? ValueName { get; set; }

        public bool IsData { get; set; }

        public bool IsHeld { get; set; }

        public bool IsFed { get; set; }

        public List<Item> ValueSources { get; set; } = [];

        public long? Copies { get; init; }

        public bool IsToken { get; init; }

        public List<long> Links { get; } = [];

        public List<long> Fills { get; } = [];

        public List<long> Sources { get; } = [];

        public List<long> Via { get; } = [];

        public List<Item> Taken { get; } = [];

        public TracePosition? ReadAt { get; set; }

        public Dictionary<long, string> LinkFields { get; } = [];

        public Dictionary<long, List<int>> LinkIndexes { get; } = [];

        public List<string> EmptyFields { get; } = [];

        public List<TraceCompileProperty> AddressFields { get; } = [];

        public List<string> UnusedFields { get; } = [];

        public Dictionary<string, string> LinkValues { get; } = [];

        public string? ReferenceField { get; set; }

        public int ReferenceIndex { get; set; } = -1;

        public ulong DirectValues { get; set; }

        public ulong NamingAddress { get; set; }

        public ulong? PageAddress { get; init; }

        public bool IsNested { get; set; }

        public bool IsCurrent { get; set; }

        public bool IsOutput { get; set; }

        public TraceCompileProperty? CurrentProperty { get; set; }

        public string? CurrentList { get; set; }

        public int CurrentIndex { get; set; } = -1;

        public TraceCompileProperty? ReadProperty { get; set; }

        public TraceCompileProperty? ValueProperty { get; set; }

        public long? Written { get; set; }

        public bool IsOutside { get; init; }

        public Dictionary<long, string> FillLabels { get; } = [];

        public ExpressionStackDepth? Depth { get; set; }

        public string? Role { get; set; }
    }
}
