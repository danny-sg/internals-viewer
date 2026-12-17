using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using InternalsViewer.Internals.Converters;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Locators.Values;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal abstract partial class TraceTreeSnapshotBuilder(TraceTree tree,
                                                         TracePosition snapshotPosition,
                                                         int root,
                                                         TraceTreeFields fields,
                                                         MemoryHistoryLabelResolver labels,
                                                         MemoryHistoryImageCache? images = null,
                                                         MemoryHistoryImageCache? frameImages = null)
{
    private const int MaximumElements = 64;

    private const int MaximumInterfaces = 64;

    private const int PointerSize = sizeof(ulong);

    private const int NamingOrder = 0x10_0000;

    private const int ParentOrder = -1;

    private const long NoParent = TraceTreeSnapshotNode.NoParent;

    private const ulong LinkMultiplier = 0x9E37_79B9_7F4A_7C15;

    private const ulong LinkAddressMultiplier = 0xC2B2_AE3D_27D4_EB4F;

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

    private const string PushText = "Push";

    private const string PopText = "Pop";

    private const string ValueTypeKey = "Value Type";

    private const string ValuePropertyName = "Value";

    private const int MaximumOwnerSteps = 8;

    private const int FirstKeyOrdinal = 1;

    private const int DetailHeading = 1;

    private const int ThirdHeading = 2;

    private const string ListSeparator = ", ";

    private const string RowBufferName = "Prefetch Buffer";

    private const string SlotName = "Prefetch Buffer Slot";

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

    private const string SortTableEntryName = "Sort Table Entry";

    private const int SortTableOffset = 0x1000;

    private const string SameColumnField = "Column";

    private const string ValueClass = "CVal";

    private TraceTree Tree => tree;

    private TracePosition SnapshotPosition { get; set; } = snapshotPosition;

    private int Root => root;

    private TraceTreeFields Fields => fields;

    private MemoryHistoryReader Memory { get; set; } = new(tree.Store, snapshotPosition, images);

    private bool IsFramed => SnapshotPosition != snapshotPosition;

    private EngineLayout Layout => tree.Store.Layout;

    private TraceTreeDefinition Definition { get; } = tree.Definition;

    private string? RootStage => root == TraceTree.AllStages ? null : tree.Stages[root].Name;

    private protected abstract bool IsWalk { get; }

    private protected virtual TraceTreeRunMap RunMap => TraceTreeRunMap.Empty;

    private protected virtual TraceTreeRunMap? SurveyMap => null;

    private List<(Item Item, string Field, int Index, ulong Pointer, int Order)> CopyLinks { get; } = [];

    private List<(Item Item, ulong Pointer)> CopyPointers { get; } = [];

    private HashSet<long> RowHolders { get; } = [];

    private Dictionary<ulong, TraceTreeObject> Known { get; } = [];

    private Dictionary<long, Item> Items { get; } = [];

    private List<Edge> Edges { get; } = [];

    private Queue<(ulong Address, TraceTreeNodeType Type, string ClassName)> Pending { get; } = new();

    private int LinkedEdges { get; set; }

    private HashSet<ulong> Visiting { get; } = [];

    private HashSet<long> Detached { get; } = [];

    private HashSet<long> Uncontained { get; } = [];

    private HashSet<long> UpdatedNodes { get; } = [];

    private Dictionary<long, long> IdleNodes { get; } = [];

    private Dictionary<long, TracePosition> Released { get; } = [];

    private HashSet<long> Uncreated { get; } = [];

    private Dictionary<ulong, TracePosition> PendingFrames { get; } = [];

    private HashSet<(long Owner, string Field)> CollapsedFields { get; } = [];

    private List<(Item Item, string Field, ulong Pointer, int Index)> PointerLinks { get; } = [];

    private List<(Item Item, string Field, ulong Address)> FieldLinks { get; } = [];

    private List<(Item Item, string Field, ulong Address, string? ValueClass)> RowValueLinks { get; } = [];

    private Dictionary<ulong, (long Buffer, long Key, string? Value)> Slots { get; } = [];

    private Dictionary<(ulong Partition, ulong Page), long> WorkfilePages { get; } = [];

    private Dictionary<ulong, long> RecordPages { get; } = [];

    private HashSet<ulong> UntrackedRecordPages { get; } = [];

    private Dictionary<ulong, (long Descriptor, List<long> Pages)> SortRecordPages { get; } = [];

    private Dictionary<ulong, long> ComparePages { get; } = [];

    private Dictionary<long, (MemoryField Field, ulong Entry)> SortEntries { get; } = [];

    private List<(ulong Writer, ulong Target, TracePosition Position)> StageWrites => field ??= GetStageWrites();

    private HashSet<ulong> StageWriters => field ??= [.. StageWrites.Select(w => w.Writer)];

    private Dictionary<int, TracePosition> LastFills => field ??= GetLastFills();

    private Dictionary<string, bool> TakenPaths => field ??= GetTakenPaths();

    private Dictionary<ulong, string?> ClassesByAddress { get; } = [];

    private Dictionary<ulong, string?> VtableClassesByAddress { get; } = [];

    private Dictionary<string, List<MemoryField>> FieldsByClass { get; } = [];

    private Dictionary<string, List<MemoryField>> LinkFieldsByClass { get; } = [];

    private Dictionary<string, Dictionary<string, int>> FieldOffsetsByClass { get; } = [];

    private Dictionary<string, Dictionary<string, int>> FieldLengthsByClass { get; } = [];

    private Dictionary<string, int> SizesByClass { get; } = [];

    private Dictionary<ulong, Item> Elements
        => field ??= Items.Values.Where(i => i is { Type: TraceTreeNodeType.EmbeddedObject, Address: not 0 })
                                 .GroupBy(i => i.Address)
                                 .ToDictionary(g => g.Key, g => g.First());

    public TraceTreeSnapshot Build()
    {
        foreach (var item in tree.Objects.Where(o => o.FromPosition <= snapshotPosition))
        {
            Known[item.Address] = item;
        }

        BuildTree();

        return new TraceTreeSnapshot(snapshotPosition, root == TraceTree.AllStages ? tree.GetUnit(snapshotPosition) : root, Order());
    }

    private protected abstract void BuildTree();

    private protected virtual bool IsEmptyNode(Item owner, IReadOnlyList<string> classes, MemoryField field) => false;

    private protected virtual void AddEmpty(Item owner, MemoryField field, ulong ownerAddress, int depth, int order)
    {
    }

    private protected virtual bool IsHeldElsewhere(ulong address) => false;

    private protected virtual bool TryAddReleasedSlot(ulong slot, Action add) => false;

    private protected virtual bool TryAddReleasedLocal(ulong owner, string field, Action add) => false;

    private protected virtual bool TryAddReleasedCall(ulong owner, string function, Action add) => false;

    private protected virtual TraceTreeCall? GetEmptyCall(Item owner, string function, ulong ownerAddress) => null;

    private protected virtual List<ulong> GetFrameOwners(Item owner) => owner.Address == 0 ? [] : [owner.Address];

    private protected virtual bool TryAddFreedBlock(ulong slot, ulong address, Action add) => false;

    private protected virtual TracePosition? GetFreePosition(int block) => null;

    private protected virtual bool HoldsOtherObject(ulong slot, ulong originSlot) => false;

    private protected virtual void AddListPositions(ulong head, int nextOffset)
    {
    }

    private protected virtual bool TryReplace(ulong address, string className, IReadOnlyList<string> classes, MemoryField field) => false;

    private protected virtual string? GetEmptyPointerClass(Item item, MemoryField field, ulong address) => null;

    private protected virtual bool IsUnusedInRun(Item owner, MemoryField field, ulong ownerAddress) => false;

    private protected virtual void AddTaken(Item instruction, Item?[] instructions, ExpressionStackDepth[] depths, int index)
    {
    }

    private protected virtual void LinkWrittenColumns(List<(Item Item, Item Owner, ulong HoBt, ulong Ordinal)> columns)
    {
    }

    private protected MemoryHistoryReader GetMemory(TracePosition position) => new(tree.Store, position, frameImages);

    private void AddPending()
    {
        while (Pending.TryDequeue(out var next))
        {
            if (Items.ContainsKey((long)next.Address))
            {
                continue;
            }

            if (PendingFrames.Remove(next.Address, out var frame))
            {
                InFrame(frame, AddPendingNode);
            }
            else
            {
                AddPendingNode();
            }

            continue;

            void AddPendingNode()
                => AddNode(next.Address,
                    next.Type,
                    next.ClassName,
                    next.Type == TraceTreeNodeType.BoundValue ? IsBindingReference : null);
        }
    }

    private void InFrame(TracePosition position, Action add)
    {
        var (previous, memory) = (At: SnapshotPosition, Memory);

        var known = Items.Keys.ToHashSet();

        (SnapshotPosition, Memory) = (position, GetMemory(position));

        try
        {
            add();
        }
        finally
        {
            (SnapshotPosition, Memory) = (previous, memory);
        }

        foreach (var key in Items.Keys.Where(k => !known.Contains(k)))
        {
            Released.TryAdd(key, position);
        }
    }

    private Item AddNode(ulong address, TraceTreeNodeType type, string className, Func<MemoryField, bool>? isSkipped = null)
    {
        var naming = Definition.GetNamingField(type) is { } name && FindField(className, name) is { } field
            ? ReadPointer(address + (ulong)field.Offset)
            : 0;

        var namedClass = naming == 0 ? className : GetClassName(naming, className);

        var parent = Definition.GetParent(type);

        var parentField = parent is { } rule ? FindField(className, rule.Field) : null;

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

        bool IsSkipped(MemoryField field)
            => (field == parentField && !fields.IsShown(item.ObjectPath, className, field.Name)) || isSkipped?.Invoke(field) == true;
    }

    private bool IsBindingReference(MemoryField field)
        => field.Target is { } target && Layout.IsClass(target, Definition.Binding.ReferenceClass);

    private void AttachBoundValues()
    {
        var binding = Definition.Binding;

        foreach (var reference in Items.Values.Where(i => Layout.IsClass(i.LayoutClass, binding.ReferenceClass)).ToList())
        {
            if (tree.GetBoundValue(reference.Address, snapshotPosition) is not (> 0 and var value))
            {
                continue;
            }

            if (FindNode(value, reference) is { } node)
            {
                if (node.Parent != reference.Key)
                {
                    AddLink(reference, node.Key, binding.Field);
                }

                continue;
            }

            var item = AddNode(value, TraceTreeNodeType.BoundValue, GetClassName(value, binding.ReferenceClass), IsBindingReference);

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
                    && (!fields.IsShown(item.ObjectPath, className, field.Name) || IsColumn(classes, item, className, field.Name))))
            {
                continue;
            }

            AddField(item, address, className, classes, field, depth, order);
        }

        if (Layout.IsClass(className, Layout.RowsetIterator.ManagerClassName))
        {
            AddRowBuffer(item, address - (ulong)Layout.RowsetIterator.ManagerField.Offset, order);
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

    private void AddField(Item item,
                          ulong address,
                          string className,
                          IReadOnlyList<string> classes,
                          MemoryField field,
                          int depth,
                          int order)
    {
        if (IsLocal(classes, field))
        {
            AddLocal(item, address, className, classes, field, depth, order);

            return;
        }

        if (tree.GetCallFunction(className, field.Name) is { } function)
        {
            AddCall(item, address, className, function, field, order);

            return;
        }

        if (address != 0 && field is { Target: { } listClass, NextField: { } nextField } && FindField(listClass, nextField) is { } next)
        {
            AddListPositions(address + (ulong)field.Offset, next.Offset);
        }

        if (Definition.IsCollapseUnusedField(RootStage, classes, field.Name) && !IsInUse(ReadLink(address, field)))
        {
            CollapsedFields.Add((item.Key, field.Name));
        }

        if (IsSelected(item, className, field.Name) && IsUnusedInRun(item, field, address))
        {
            item.UnusedFields.Add(field.Name);

            return;
        }

        if (field.Target is not null && IsSelected(item, className, field.Name) && ReadFieldPointer(address, field) == 0)
        {
            if (RunMap.CopySlots.TryGetValue((item.Key, field.Name, -1), out var isUnused) && isUnused)
            {
                item.UnusedFields.Add(field.Name);

                return;
            }

            if (TryAddReleased(item, address, className, classes, field, depth, order))
            {
                return;
            }

            if (IsEmptyNode(item, classes, field))
            {
                AddEmpty(item, field, address, depth, order);

                return;
            }

            item.EmptyFields.Add(field.Name);
        }

        if (Definition.IsLinkOnly(classes, field.Name))
        {
            if (field.IsRepeated)
            {
                foreach (var (index, pointer) in ReadRepeated(address, field))
                {
                    PointerLinks.Add((item, field.Name, pointer, index));

                    AddWriterRole(item, classes, field, address + (ulong)(field.Offset + index * field.Length), index);
                }
            }
            else
            {
                PointerLinks.Add((item, field.Name, ReadLink(address, field), -1));

                AddWriterRole(item, classes, field, address + (ulong)field.Offset, -1);
            }

            return;
        }

        if (TryReplace(address, className, classes, field))
        {
            return;
        }

        if (field.IsText)
        {
            item.Value ??= WideTextReader.Read(Memory, ReadPointer(address + (ulong)field.Offset));
        }
        else if (field is { Target: not null, IsArray: true })
        {
            var elements = ReadArray(address, className, field).ToList();

            if (elements.Count == 0
                && tree.Repository.IteratorWrappers.TryGetValue(address, out var wrapped))
            {
                elements.Add((0, wrapped.Iterator));
            }

            if (elements.Count == 0 && TryAddFreedArray(item, address, className, classes, field, depth, order))
            {
                return;
            }

            AddElements(item, field, elements, depth, order);
        }
        else if (field is { Target: not null, IsObjectArray: true })
        {
            var elements = ReadObjectArray(address, className, field).ToList();

            if (elements.Count == 0 && TryAddFreedArray(item, address, className, classes, field, depth, order))
            {
                return;
            }

            AddElements(item, field, elements, depth, order);
        }
        else if (field is { Target: not null, NextField: not null })
        {
            AddElements(item, field, [.. ReadList(address, field)], depth, order);
        }
        else if (field is { Target: not null, IsRepeated: true })
        {
            AddElements(item, field, [.. ReadRepeated(address, field)], depth, order);
        }
        else if (field.Target is not null && ReadFieldPointer(address, field) is > 0 and var target)
        {
            Follow(item, field, target, -1, depth, order, address + (ulong)field.Offset);
        }
        else if (field.Target is null
                 && ReadPointer(address + (ulong)field.Offset) is var pointer
                 && GetPointerClass(item, className, classes, field, pointer, address) is { } objectClass)
        {
            item.ObjectFields.Add(field.Name);

            if (pointer > 0)
            {
                Follow(item, field with { Target = objectClass }, pointer, -1, depth, order, address + (ulong)field.Offset);
            }
            else if (!TryAddReleased(item, address, className, classes, field, depth, order))
            {
                AddEmpty(item, field with { Target = objectClass }, address, depth, order);
            }
        }
    }

    private void AddLocal(Item item,
                          ulong address,
                          string className,
                          IReadOnlyList<string> classes,
                          MemoryField field,
                          int depth,
                          int order)
    {
        var isSelected = IsSelected(item, className, field.Name);

        if (isSelected && IsUnusedInRun(item, field, address))
        {
            item.UnusedFields.Add(field.Name);

            return;
        }

        if (tree.GetLocal(address, field.Name, SnapshotPosition) is > 0 and var local)
        {
            Follow(item, field, local, -1, depth, order);

            return;
        }

        if (!isSelected
            || TryAddReleasedLocal(address, field.Name, () => AddLocal(item, address, className, classes, field, depth, order)))
        {
            return;
        }

        if (IsEmptyNode(item, classes, field))
        {
            AddEmpty(item, field, address, depth, order);

            return;
        }

        item.EmptyFields.Add(field.Name);
    }

    private bool IsLocal(IReadOnlyList<string> classes, MemoryField field) => Definition.GetLocal(classes, field.Name) is not null;

    private void AddCall(Item item, ulong address, string className, string function, MemoryField field, int order)
    {
        if (!IsSelected(item, className, field.Name))
        {
            return;
        }

        if (IsUnusedInRun(item, field, address))
        {
            item.UnusedFields.Add(field.Name);

            return;
        }

        if (address != 0 && tree.GetCall(address, function, SnapshotPosition) is { } call)
        {
            AddCallNode(item, field, call, false, order);

            return;
        }

        if (TryAddReleasedCall(address, function, () => AddCall(item, address, className, function, field, order)))
        {
            return;
        }

        if (GetEmptyCall(item, function, address) is { } first)
        {
            AddCallNode(item, field, first, true, order);

            return;
        }

        item.EmptyFields.Add(field.Name);
    }

    private void AddCallNode(Item owner, MemoryField field, TraceTreeCall call, bool isEmpty, int order)
    {
        var key = GetFieldKey(owner.Key, field, -1);

        if (Items.ContainsKey(key))
        {
            return;
        }

        Items[key] = new Item(key,
                              TraceTreeNodeType.EmbeddedObject,
                              call.Function,
                              call.Function,
                              0,
                              isEmpty ? TracePosition.Unknown : call.From.Position,
                              null)
        {
            Level = owner.Level,
            Owner = owner,
            LayoutClass = call.Function,
            IsNested = true,
            ObjectPath = GetObjectPath(owner, field.Name),
            IsEmpty = isEmpty,
            Call = call
        };

        Edges.Add(new Edge(owner.Key, key, order + field.Offset * MaximumElements) { Field = field.Name, Offset = field.Offset });
    }

    private bool IsFrameField(Item item, IReadOnlyList<string> ownerClasses, string field)
        => item.Call is not null || Definition.GetLocal(ownerClasses, field) is not null;

    private List<TraceTreeProperty> GetCallProperties(Item item, TraceTreeCall call, IReadOnlyList<string> classes)
        => [.. GetSelectedParameters(item.ObjectPath, call.Function).Select(p => GetCallProperty(item, call, classes, p.Parameter, p.Name))];

    private TraceTreeProperty GetCallProperty(Item item, TraceTreeCall call, IReadOnlyList<string> classes, string parameter, string name)
    {
        var argument = call.GetArgument(parameter);

        return new TraceTreeProperty(name,
                                     argument is { } value && IsArgumentVisible(item, call, value)
                                         ? GetArgumentText(call.Function, value)
                                         : string.Empty,
                                     Address: argument is { } pointer && IsArgumentPointer(pointer) ? pointer.Value : null)
        {
            IsDisplay = Definition.IsDisplay(classes, name)
        };
    }

    private IEnumerable<(string Parameter, string Name)> GetSelectedParameters(string objectPath, string function)
        => tree.GetParameters(function)
               .Select(p => (Parameter: p, Name: tree.GetParameterName(function, p)))
               .Where(p => IsSelected(objectPath, function, p.Name));

    private bool IsCallSelected(string objectPath, string function)
    {
        foreach (var parameter in tree.GetParameters(function))
        {
            if (IsSelected(objectPath, function, tree.GetParameterName(function, parameter)))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsCurrentCallReturnShown(Item item)
        => item.LayoutClass.Length > 0 && fields.IsShown(item.ObjectPath, item.LayoutClass, TraceTreeFields.CurrentCallReturnField);

    private TraceTreeFrameWatch? GetCurrentCallWatch(Item item)
        => IsCurrentCallReturnShown(item) && GetFrameOwners(item) is { Count: > 0 } owners
            ? new TraceTreeFrameWatch(TraceTreeFields.CurrentCallReturnField, owners) { CallReturnClass = item.LayoutClass }
            : null;

    private string? GetCurrentCallReturn(Item item)
    {
        if (!IsCurrentCallReturnShown(item))
        {
            return null;
        }

        return tree.GetCurrentCalls(item.Address, item.LayoutClass, SnapshotPosition) is [.., var current]
               && tree.GetCall(current) is { Return: { } returned } call
               && SnapshotPosition >= call.To.Position
            ? GetArgumentText(call.Function, returned)
            : string.Empty;
    }

    private bool IsArgumentVisible(Item item, TraceTreeCall call, TraceTreeArgument argument)
        => !item.IsEmpty && (argument.Parameter != TraceCallArgumentReader.ReturnParameter || SnapshotPosition >= call.To.Position);

    private static bool IsArgumentPointer(TraceTreeArgument argument)
        => ArgumentValue.IsPointer(argument.Type) && argument.Value != 0;

    private string GetArgumentText(string function, TraceTreeArgument argument)
        => Definition.GetParameter(function, argument.Parameter)?.Format is { } format
            ? GetFormattedArgumentText(format, argument)
            : GetLockResourceArgumentText(argument)
              ?? ArgumentValue.Decode(argument.Type, argument.Value)
              ?? ArgumentValue.Format(argument.Type, argument.Value);

    private string GetFormattedArgumentText(MemoryFieldFormat format, TraceTreeArgument argument)
    {
        if (!ArgumentValue.IsPointer(argument.Type))
        {
            return format.GetText(Layout, argument.Value);
        }

        return IsArgumentPointer(argument) && ReadReferenced(argument.Value, format.Length) is { } value
            ? format.GetText(Layout, value)
            : ArgumentValue.Format(argument.Type, argument.Value);
    }

    private ulong? ReadReferenced(ulong address, int length)
    {
        var bytes = new byte[sizeof(ulong)];

        var size = Math.Min(length, bytes.Length);

        return Memory.Read(address, bytes.AsSpan(0, size)) == size ? BitConverter.ToUInt64(bytes) : null;
    }

    private string? GetLockResourceArgumentText(TraceTreeArgument argument)
        => IsArgumentPointer(argument)
           && Layout.LockResource is { } lockResource
           && ArgumentValue.GetPointeeClass(argument.Type) == lockResource.ClassName
            ? GetLockResourceText(argument.Value, GetKnownSize(lockResource.ClassName))
            : null;

    private string? GetLockResourceText(ulong address, int length)
    {
        var bytes = new byte[length];

        var count = Memory.Read(address, bytes);

        return LockResourceText.GetText(Layout, bytes.AsSpan(0, count), tree.Repository.Schema);
    }

    private void LinkCallArguments()
    {
        foreach (var item in Items.Values.Where(i => i is { Call: not null, IsEmpty: false }).ToList())
        {
            foreach (var (parameter, name) in GetSelectedParameters(item.ObjectPath, item.Call!.Function))
            {
                if (item.Call.GetArgument(parameter) is { } argument
                    && IsArgumentPointer(argument)
                    && FindNode(argument.Value, item) is { } node
                    && node != item
                    && !IsAncestor(node.Key, item.Key))
                {
                    AddLink(item, node.Key, name);
                }
            }
        }
    }

    private bool TryAddReleased(Item item,
                                ulong address,
                                string className,
                                IReadOnlyList<string> classes,
                                MemoryField field,
                                int depth,
                                int order)
        => field.Structure is null
           && TryAddReleasedSlot(address + (ulong)field.Offset, () => AddField(item, address, className, classes, field, depth, order));

    private bool TryAddReleasedPointer(ulong slot, Action add)
        => ReadPointer(slot) is var pointer && (pointer == 0 ? TryAddReleasedSlot(slot, add) : TryAddFreedBlock(slot, pointer, add));

    private bool TryAddFreedArray(Item item,
                                  ulong address,
                                  string className,
                                  IReadOnlyList<string> classes,
                                  MemoryField field,
                                  int depth,
                                  int order)
        => ReadFieldPointer(address, field) is > 0 and var array
           && TryAddFreedBlock(address + (ulong)field.Offset,
                               array,
                               () => AddField(item, address, className, classes, field, depth, order));

    private void AddHashTable(Item group, ulong address, int depth, int order)
    {
        var field = new MemoryField(PartitionsField, HashTableOffset, PointerSize) { Target = TraceHashTableLayout.PartitionClass };

        foreach (var partition in TraceHashTableReader.ReadPartitions(tree.Store, Memory, address, tree.HashPartitions))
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

        var pages = tree.SortPages.GetOrAdd(iterator, static (i, r) => r.GetSortPages(i), tree.Repository);

        var freed = new Dictionary<ulong, TracePosition>();

        foreach (var (pageBlock, _) in pages)
        {
            if (!tree.Store.IsLive(pageBlock, SnapshotPosition) && GetFreePosition(pageBlock) is { } position)
            {
                freed[tree.Store.Blocks[pageBlock].Address] = position;
            }
        }

        var comparePages = GetPages(TraceSortPartType.ComparePage).ToList();

        var untrackedPages = TraceSortTableReader.GetUntrackedRecordPages(Memory, comparePages);

        UntrackedRecordPages.UnionWith(untrackedPages);

        var recordPages = new List<long>();

        foreach (var (page, key) in AddPages(descriptor,
                                             RecordPagesField,
                                             SortTableOffset,
                                             GetPages(TraceSortPartType.RecordPage).Concat(untrackedPages),
                                             order,
                                             SortTablePageName))
        {
            RecordPages[page] = key;

            recordPages.Add(key);

            KeepFreed(page, key);
        }

        SortRecordPages[iterator] = (descriptor.Key, recordPages);

        foreach (var (page, key) in AddPages(descriptor,
                                             ComparePagesField,
                                             SortTableOffset + 1,
                                             comparePages,
                                             order,
                                             SortTablePageName))
        {
            ComparePages[page] = key;

            KeepFreed(page, key);
        }

        AddSortEntries(descriptor, address, order);

        return;

        IEnumerable<ulong> GetPages(TraceSortPartType type)
            => pages.Where(p => p.Type == type)
                .Where(p => tree.Store.IsLive(p.Block, SnapshotPosition) || freed.ContainsKey(tree.Store.Blocks[p.Block].Address))
                .Select(p => tree.Store.Blocks[p.Block].Address);

        void KeepFreed(ulong page, long key)
        {
            if (GetBlock(page) < 0 && freed.TryGetValue(page, out var position))
            {
                Released.TryAdd(key, position.Previous);
            }
        }
    }

    private void AddSortEntries(Item descriptor, ulong address, int order)
    {
        foreach (var field in Layout.SortDescriptor.RunHeadFields)
        {
            descriptor.ObjectFields.Add(field.Name);

            if (!IsSelected(descriptor, descriptor.LayoutClass, field.Name))
            {
                continue;
            }

            var entry = ReadPointer(address + (ulong)field.Offset);

            if (GetComparePage(entry) is not { } page)
            {
                descriptor.EmptyFields.Add(field.Name);

                continue;
            }

            var key = GetLinkKey(descriptor.Key, field.Offset * MaximumElements, 0);

            Edges.Add(new Edge(descriptor.Key, key, order + field.Offset * MaximumElements) { Field = field.Name, Offset = field.Offset });

            Items[key] = new Item(key,
                                  TraceTreeNodeType.EmbeddedObject,
                                  $"0x{entry:X}",
                                  SortTableEntryName,
                                  0,
                                  GetAllocated(page.Address),
                                  null)
            {
                Level = descriptor.Level,
                Owner = descriptor
            };

            SortEntries[key] = (field, entry);
        }
    }

    private (ulong Address, long Key)? GetComparePage(ulong pointer)
        => GetBlock(pointer) is >= 0 and var block && ComparePages.TryGetValue(tree.Store.Blocks[block].Address, out var key)
            ? (tree.Store.Blocks[block].Address, key)
            : null;

    private bool TryGetRecordPage(ulong pointer, out long key)
    {
        if (GetBlock(pointer) is >= 0 and var block)
        {
            return RecordPages.TryGetValue(tree.Store.Blocks[block].Address, out key);
        }

        var page = TraceSortTableReader.GetPage(pointer);

        key = 0;

        return UntrackedRecordPages.Contains(page) && RecordPages.TryGetValue(page, out key);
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
            var key = GetLinkKey(owner.Key, offset * MaximumElements, page);

            Edges.Add(new Edge(owner.Key, key, order + offset * MaximumElements + index) { Index = index, Field = field, Offset = offset });

            Items[key] = new Item(key, TraceTreeNodeType.EmbeddedObject, $"0x{page:X}", pageClass, 0, GetAllocated(page), null)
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

    /// <summary>
    /// Adds the prefetch buffer of a rowset scan iterator and a slot for each of its columns. The buffer hangs from the
    /// iterator's embedded prefetch manager, owner, and the iterator is at address.
    /// </summary>
    private void AddRowBuffer(Item owner, ulong address, int order)
    {
        var field = Layout.RowsetIterator.ManagerBufferField;

        if (TryAddReleasedPointer(address + (ulong)Layout.RowsetIterator.RowBindingsField.Offset, Add)
            || TryAddReleasedPointer(address + (ulong)Layout.RowsetIterator.RowBufferField.Offset, Add)
            || AccessorBindingLayout.ReadScan(Memory, address) is not { RowBuffer: > 0 and var buffer } scan
            || TryAddReleasedPointer(scan.Bindings + (ulong)Layout.RowBindings.ColumnBindingsField.Offset, Add)
            || AccessorBindingLayout.ReadHeader(Memory, scan.Bindings) is not { } header)
        {
            return;
        }

        var key = GetLinkKey(owner.Key, field.Offset * MaximumElements, buffer);

        if (Items.ContainsKey(key))
        {
            return;
        }

        Edges.Add(new Edge(owner.Key, key, order + field.Offset * MaximumElements) { Field = field.Name, Offset = field.Offset });

        Items[key] = new Item(key, TraceTreeNodeType.LinkedObject, RowBufferName, RowBufferName, buffer, GetAllocated(buffer), null)
        {
            Level = owner.Level,
            Owner = owner
        };

        foreach (var column in AccessorBindingLayout.ReadColumns(Memory, header.Columns, header.ColumnCount))
        {
            var slot = buffer + (ulong)column.StatusOffset;

            var slotKey = GetLinkKey(key, column.Index, slot);

            Edges.Add(new Edge(key, slotKey, column.Index) { Index = column.Index, Field = SlotsField, Offset = column.StatusOffset });

            var name = $"Column {column.Ordinal}";

            var value = ReadVariant(Memory, slot, column.Type, column.Precision, column.Scale);

            Items[slotKey] = new Item(slotKey, TraceTreeNodeType.EmbeddedObject, name, SlotName, 0, GetWritten(slot), null)
            {
                Level = owner.Level,
                Owner = Items[key],
                Value = value,
                IsData = value is not null,
                IsHeld = value is not null,
                Watch = GetWatch(slot, Layout.RowBuffer.EntryField.Length)
            };

            Slots[slot] = (key, slotKey, value);
        }

        return;

        void Add() => AddRowBuffer(owner, address, order);
    }

    private static string? ReadVariant(MemoryHistoryReader memory, ulong slot, byte type, byte precision, byte scale)
        => SqlTypeHelpers.TryGetSqlType(type, out var sqlType) && VariantLocator.Read(memory, -1, slot) is { } locator
            ? PlanOutputValueReader.ReadVariant(memory, new VariantLocator(locator), sqlType, precision, scale)
            : null;

    private void BindRunValues()
    {
        var children = GetEdgeChildren();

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

            LinkRowValues(values);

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
        var removed = GetSubtree([item], k => Items.Values.Where(i => i.Parent == k));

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

            PointerLinks.Add((executor, field, pointer, -1));
        }
    }

    private void LinkRowValues(List<(Item Item, Edge Edge)> values)
    {
        if (GetStartItem() is not { } start)
        {
            return;
        }

        foreach (var (value, _) in values)
        {
            if (Definition.GetRowValue(GetRuleClasses(value.LayoutClass)) is { } rule
                && ReadRowValue(start, value, rule) is > 0 and var address)
            {
                RowValueLinks.Add((value, rule.Label, address, rule.IndexField is null ? null : rule.ValueClass));
            }
        }
    }

    private Item? GetStartItem()
        => Definition.GetStart(RootStage) is { } type && Items.Values.Where(i => i.Type == type).ToList() is [var start] ? start : null;

    private ulong ReadRowValue(Item start, Item value, TraceTreeDefinition.RowValueRule rule)
    {
        if (FindField(start.LayoutClass, rule.RowsField) is not { } rowsField
            || ReadNumber(value, rule.SlotField) is not { } slot
            || ReadPointer(start.Address + (ulong)rowsField.Offset) is not (> 0 and var rows)
            || !IsSameBlock(rows + slot * PointerSize, rows)
            || ReadPointer(rows + slot * PointerSize) is not (> 0 and var row)
            || (rule.IndexField is { } indexField ? ReadNumber(value, indexField) : 0UL) is not { } index
            || GetKnownSize(rule.ValueClass) is not (> 0 and var size))
        {
            return 0;
        }

        var address = row + index * (ulong)size;

        return IsSameBlock(address, row) && IsSameBlock(address + (ulong)size - 1, row) ? address : 0;
    }

    private Item? FindRowValueTarget(Item value, ulong address, string? valueClass)
    {
        if (valueClass is not null && Items.Values.FirstOrDefault(i => i.Address == address && i.LayoutClass == valueClass) is { } element)
        {
            return element;
        }

        return Items.Values.FirstOrDefault(i => i.Address == address && i != value) is { } target
            ? target.Type == TraceTreeNodeType.EmbeddedObject ? GetOwnerNode(target) : target
            : null;
    }

    private ulong? ReadNumber(Item item, string fieldName)
        => FindField(item.LayoutClass, fieldName) is { } field
           && TryReadNumber(item.Address + (ulong)field.Offset, field.Length, out var number)
            ? number
            : null;

    private bool IsOwnStorage(Item item, ulong pointer)
        => item.Address != 0
           && GetLinkFields(item.LayoutClass).Exists(f => f.IsPointer && ReadPointer(item.Address + (ulong)f.Offset) == pointer);

    private bool IsReference(Item item) => Definition.GetReferences(GetRuleClasses(item.LayoutClass)).Count > 0;

    private bool IsSameBlock(ulong pointer, ulong address)
        => GetBlock(pointer) is >= 0 and var block && block == GetBlock(address);

    private ulong ReadElement(ulong array, int index) => array != 0 && index >= 0 ? ReadPointer(array + (ulong)(index * sizeof(ulong))) : 0;

    private void LinkPointers()
    {
        LinkCallArguments();

        var embedded = Items.Values.Where(i => i.Type == TraceTreeNodeType.EmbeddedObject)
                            .GroupBy(i => i.Address)
                            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var (item, field, pointer, index) in PointerLinks)
        {
            if (pointer != 0 && Items.ContainsKey(item.Key) && (FindNode(pointer, item) ?? FindBoundNode(pointer, item)) is { } node)
            {
                AddLink(item, node.Key, field, index);

                AddLinkMember(item, node, pointer, embedded);
            }
        }

        foreach (var (item, field, address) in FieldLinks.Where(f => Items.ContainsKey(f.Item.Key)))
        {
            if (FindFieldTarget(address, item) is { } found)
            {
                AddLink(item, found.Target.Key, field);

                item.LinkTargetFields[found.Target.Key] = found.Field;
            }
        }

        foreach (var (item, field, address, valueClass) in RowValueLinks)
        {
            if (Items.ContainsKey(item.Key) && FindRowValueTarget(item, address, valueClass) is { } node && node != item)
            {
                AddLink(item, node.Key, field);
            }
        }

        foreach (var (item, field, index, pointer, _) in CopyLinks.Where(c => Items.ContainsKey(c.Item.Key)))
        {
            if ((FindCopy(pointer) ?? FindNode(pointer, item)) is { } node)
            {
                AddLink(item, node.Key, field, index);
            }
            else
            {
                item.AddressFields.Add(new TraceTreeProperty(field, GetPointerText(pointer), Address: pointer, Index: index));
            }
        }
    }

    private (Item Target, string Field)? FindFieldTarget(ulong address, Item except)
        => Items.Values.Where(i => i.Address != 0 && i != except && i.Address <= address)
                       .Where(i => address - i.Address < (ulong)GetKnownSize(i.LayoutClass))
                       .Select(i => (Target: i, Field: GetFieldName(i.LayoutClass, (int)(address - i.Address))))
                       .Where(t => t.Field is not null)
                       .OrderBy(t => address - t.Target.Address)
                       .Select(t => ((Item Target, string Field)?)(t.Target, t.Field!))
                       .FirstOrDefault();

    private string? GetFieldName(string className, int offset)
        => GetFieldOffsets(className).Where(f => f.Value == offset).Select(f => f.Key).FirstOrDefault();

    private bool IsSent(Item item) => item.Edge is { Field: null } && Detached.Contains(item.Key);

    private bool IsFilledThroughSender(Item item, long target)
        => Items.TryGetValue(target, out var written) && IsSent(written) && item.Fills.Contains(written.Parent);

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

    private bool? IsPathTaken(Item item, TraceTreeDefinition.PathRule rule)
    {
        if (!GetRuleClasses(item.LayoutClass).Contains(rule.Class))
        {
            return null;
        }

        var (address, className) = FollowPath(item.Address, item.LayoutClass, rule.FieldPath[..^1]);

        return GetFieldText(address, className, rule.FieldPath[^1]) is { } text ? text == rule.Value : null;
    }

    private bool IsPathNotTaken(string? name) => name is not null && TakenPaths.TryGetValue(name, out var isTaken) && !isTaken;

    private static int GetElementIndex(Item item) => item.Edge?.Index ?? -1;

    private Item? FindBoundNode(ulong reference, Item item)
        => tree.GetBoundValue(reference, snapshotPosition) is > 0 and var value ? FindNode(value, item) : null;

    private Item? FindCopy(ulong pointer) => Items.Values.FirstOrDefault(i => i.Address == pointer && RunMap.SharedKeys.Contains(i.Key));

    private Item? FindNode(ulong pointer, Item? except)
    {
        if (Slots.TryGetValue(pointer, out var slot) && Items.TryGetValue(slot.Buffer, out var slotNode))
        {
            return slotNode;
        }

        var start = GetInterfaceStart(pointer) ?? pointer;

        var blockStart = GetBlock(pointer) is >= 0 and var block ? tree.Store.Blocks[block].Address : start;

        return Items.Values.FirstOrDefault(i => (i.Address == start || i.Address == blockStart) && i.Address != 0 && i != except)
                   is { } target
               && (target.Type == TraceTreeNodeType.EmbeddedObject ? GetOwnerNode(target) : target) is { } node
               && node != except
            ? node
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

    private TracePosition? GetStackEnd(ulong slot, ulong pointer)
        => GetBlock(slot) is >= 0 and var owner
           && FindLastWrite(owner, (int)(slot - tree.Store.Blocks[owner].Address), PointerSize) is { } write
           && tree.Store.GetBlock(pointer, write.Position) is >= 0 and var held
           && tree.Store.Blocks[held].IsStack
           && tree.Store.GetInstanceEnd(held, write.Position) is { } end
           && end <= SnapshotPosition
            ? end
            : null;

    private TracePosition GetLastWrite(int block, int offset, int length)
        => FindLastWrite(block, offset, length) is { } write ? write.Position : TracePosition.Unknown;

    private MemoryHistoryWrite? FindLastWrite(int block, int offset, int length)
    {
        MemoryHistoryWrite? last = null;

        foreach (var write in tree.Store.GetWrites(block))
        {
            if (write.Type != MemoryHistoryAccessType.Read
                && write.Position <= SnapshotPosition
                && write.Offset < offset + length
                && offset < write.Offset + write.Length
                && (last is not { } found || write.Position > found.Position))
            {
                last = write;
            }
        }

        return last;
    }

    private void AddWriterRole(Item item, IEnumerable<string> classes, MemoryField field, ulong element, int index)
    {
        if (Definition.GetWriterRoles(classes, field.Name) is not { Count: > 0 } rules
            || GetBlock(element) is not (>= 0 and var block)
            || FindLastWrite(block, (int)(element - tree.Store.Blocks[block].Address), field.Length) is not { } write
            || tree.Store.GetWriterSymbol(write) is not { Length: > 0 } writer
            || rules.Find(r => r.Writer.Matches(writer)) is not { } rule)
        {
            return;
        }

        item.LinkRoles[(field.Name, index)] = rule.Label;
    }

    private void AddElements(Item item, MemoryField field, List<(int Index, ulong Element)> elements, int depth, int order)
    {
        if (elements.Count == 0 && IsWalk && IsSelected(item, item.LayoutClass, field.Name))
        {
            item.EmptyFields.Add(field.Name);
        }

        foreach (var (index, element) in elements)
        {
            Follow(item, field, element, index, depth, order);
        }
    }

    private void Follow(Item owner, MemoryField field, ulong address, int index, int depth, int order, ulong slot = 0)
    {
        if (field.Structure is null && TryAddFreedBlock(slot, address, () => Follow(owner, field, address, index, depth, order, slot)))
        {
            return;
        }

        address = GetObjectStart(address, field);

        if (IsFramed && IsHeldElsewhere(address))
        {
            owner.EmptyFields.Add(field.Name);

            return;
        }

        var edgeOrder = order + field.Offset * MaximumElements + Math.Max(index, 0);

        if (!IsFramed && RunMap.CopySlots.TryGetValue((owner.Key, field.Name, index), out var isUnused))
        {
            CopyPointers.Add((owner, address));

            if (isUnused)
            {
                owner.UnusedFields.Add(field.Name);
            }
            else
            {
                CopyLinks.Add((owner, field.Name, index, address, edgeOrder));
            }

            return;
        }

        var staticClass = field switch
        {
            { Structure: not null } => field.Target,
            { Target: { } target } => GetStaticClass(address, target),
            _ => null
        };

        var className = (GetObjectClass(address) ?? staticClass) is { } objectClass
                        && (!field.IsObjectArray || Layout.IsClass(objectClass, field.Target!))
            ? field.Target is { } fieldTarget && IsLeadingMember(objectClass, fieldTarget) ? fieldTarget : objectClass
            : field.IsObjectArray || IsWalk ? field.Target : null;

        var targetClasses = GetRuleClasses(className ?? field.Target!);

        if ((Definition.IsHidden(RootStage, targetClasses) && !fields.IsShown(owner.ObjectPath, owner.LayoutClass, field.Name))
            || (Definition.GetWriterClass(targetClasses) is { } writerClass && !tree.IsWrittenBy(address, writerClass)))
        {
            return;
        }

        var nodeType = Definition.GetNodeType(className ?? field.Target) is { } found
                       and not (TraceTreeNodeType.Memo or TraceTreeNodeType.Group)
            ? found
            : (TraceTreeNodeType?)null;

        var isHiddenType = Definition.IsHiddenType(RootStage, className ?? field.Target);

        if (isHiddenType && !fields.IsShown(owner.ObjectPath, owner.LayoutClass, field.Name))
        {
            return;
        }

        if (!isHiddenType && nodeType is { } type && IsOwned(owner, type))
        {
            Edges.Add(new Edge(owner.Key, (long)address, edgeOrder) { Index = index, Field = field.Name, Offset = field.Offset });

            if (IsFramed)
            {
                PendingFrames.TryAdd(address, SnapshotPosition);
            }

            Pending.Enqueue((address, type, className ?? field.Target!));

            return;
        }

        if (field.Structure is null && GetOwners(owner).FirstOrDefault(o => o.Address == address) is { } ancestor)
        {
            if (ancestor.Type != TraceTreeNodeType.EmbeddedObject && ancestor != GetOwnerNode(owner))
            {
                AddLink(owner, ancestor.Key, field.Name, index);
            }

            return;
        }

        if (depth >= Definition.LinkDepth)
        {
            return;
        }

        if (className is null || (!IsWalk && nodeType is null && GetBlock(address) < 0 && staticClass is null))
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

        var layoutClass = GetLayoutClass(className, field.Target!);

        var from = field.IsObjectArray ? GetWritten(address) : GetAllocated(address);

        var isFieldEmbedded = IsEmbedded(owner.LayoutClass, field.Name, layoutClass);

        var isNested = IsNested(layoutClass);

        var isEmbedded = (IsEmbedded(layoutClass) || isFieldEmbedded || isNested) && !IsReferenceField(owner.LayoutClass, field.Name);

        var linkedType = isEmbedded && !isHiddenType
            ? TraceTreeNodeType.EmbeddedObject
            : TraceTreeNodeType.LinkedObject;

        var linked = new Item(key, linkedType, className, className, address, from, null)
        {
            Level = owner.Level,
            Owner = owner,
            LayoutClass = layoutClass,
            Copies = nodeType is null || isHiddenType ? null : (long)address,
            IsNested = linkedType == TraceTreeNodeType.EmbeddedObject && !IsTableRow(owner, field.Name, layoutClass, index),
            ObjectPath = GetObjectPath(owner, field.Name)
        };

        Items[key] = linked;

        linked.Value = tree.GetName(address) ?? GetSourceName(address, layoutClass);

        Describe(linked, address, layoutClass);

        if (nodeType is null || isHiddenType)
        {
            AddLinks(linked,
                     address,
                     layoutClass,
                     linkedType == TraceTreeNodeType.EmbeddedObject ? depth : depth + 1,
                     0,
                     isHiddenType ? f => !fields.IsShown(linked.ObjectPath, layoutClass, f.Name) : null);
        }
    }

    private void AddAddressField(Item owner, MemoryField field, ulong address, int index)
    {
        if (FindField(owner.LayoutClass, field.Name) is not { } found || found.Offset != field.Offset)
        {
            return;
        }

        owner.AddressFields.Add(new TraceTreeProperty(field.Name, GetPointerText(address), Address: address, Index: index));
    }

    private string? GetPointerClass(Item item,
                                    string className,
                                    IReadOnlyList<string> classes,
                                    MemoryField field,
                                    ulong pointer,
                                    ulong address)
    {
        if (field is not { Target: null, IsPointer: true, IsFunction: false, IsLiteral: false }
            || (Layout.IsClass(className, Layout.RowsetIterator.ManagerClassName) && field.Name == Layout.RowsetIterator.ManagerBufferField.Name)
            || !IsSelected(item, className, field.Name)
            || Definition.GetProperties(classes).Contains(field.Name))
        {
            return null;
        }

        var objectClass = pointer != 0 ? GetObjectClass(pointer) : GetEmptyPointerClass(item, field, address);

        return Layout.HasFields(objectClass) ? objectClass : null;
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
            || field.IsRepeated
            || field.NextField is not null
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

    private bool IsOwned(Item owner, TraceTreeNodeType type) => !IsLinked(owner) || Definition.GetLevel(type) > owner.Level;

    private IEnumerable<(int Index, ulong Element)> ReadArray(ulong owner, string className, MemoryField field)
    {
        var array = ReadPointer(owner + (ulong)field.Offset);

        if (array == 0)
        {
            yield break;
        }

        var countField = field.CountField is { } countName ? FindField(className, countName) : null;

        var isCounted = countField is not null;

        var capacity = GetCapacity(array);

        var count = countField is not null ? Math.Clamp(ReadCount(owner, countField), 0, MaximumElements) : capacity ?? MaximumElements;

        for (var index = 0; index < count; index++)
        {
            var element = ReadPointer(array + (ulong)(index * PointerSize));

            if (element == 0 && capacity is not null)
            {
                continue;
            }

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

    private IEnumerable<(int Index, ulong Element)> ReadList(ulong owner, MemoryField field)
    {
        if (FindField(field.Target!, field.NextField!) is not { } next)
        {
            yield break;
        }

        var head = owner + (ulong)field.Offset;

        var link = ReadPointer(head);

        for (var index = 0; index < MaximumElements && link > (ulong)next.Offset && link != head; index++)
        {
            yield return (index, link - (ulong)next.Offset);

            link = ReadPointer(link);
        }
    }

    private IEnumerable<(int Index, ulong Element)> ReadRepeated(ulong owner, MemoryField field)
    {
        if (GetBlock(owner) is not (>= 0 and var block) || field.Length <= 0)
        {
            yield break;
        }

        var end = tree.Store.Blocks[block].Address + (ulong)tree.Store.Blocks[block].Size;

        var first = owner + (ulong)field.Offset;

        for (var index = 0; index < MaximumElements && first + (ulong)((index + 1) * field.Length) <= end; index++)
        {
            var element = first + (ulong)(index * field.Length);

            if (field.Structure is null && ReadPointer(element) is > 0 and var pointer)
            {
                yield return (index, pointer);
            }
            else if (field.Structure is not null && GetWritten(element).IsKnown)
            {
                yield return (index, element);
            }
        }
    }

    private int? GetCapacity(ulong array)
        => GetBlock(array) is >= 0 and var block
           && tree.Store.Blocks[block] is { IsStack: false } found
           && found.Address == array
            ? Math.Min(found.Size / PointerSize, MaximumElements)
            : null;

    private bool IsElement(ulong address, string target)
        => (GetObjectClass(address) ?? GetStaticClass(address, target)) is { } className
           && (Layout.IsClass(className, target)
               || IsLeadingMember(className, target)
               || Definition.GetNodeType(className) is { } type && type == Definition.GetNodeType(target));

    private bool IsLeadingMember(string className, string target)
        => !Layout.IsClass(className, target)
           && GetFields(target).Exists(f => f is { Offset: 0, Structure: { } member } && Layout.IsClass(className, member));

    private List<MemoryField> GetLinkFields(string className)
        => LinkFieldsByClass.TryGetValue(className, out var fields)
            ? fields
            : LinkFieldsByClass[className] = [.. ReadLinkFields(className)];

    private IEnumerable<MemoryField> ReadLinkFields(string className)
    {
        var classes = GetRuleClasses(className);

        var names = new HashSet<string>();

        var offsets = new HashSet<int>();

        var end = 0;

        foreach (var structure in Layout.GetClassNames(className).Select(Layout.GetStructure))
        {
            foreach (var field in structure.Fields.Where(f => !names.Contains(f.Name) && !offsets.Contains(f.Offset)).ToList())
            {
                names.Add(field.Name);

                offsets.Add(field.Offset);

                end = Math.Max(end, field.Offset + field.Length);

                yield return Definition.GetLinkField(classes, field);
            }
        }

        var offset = (end + PointerSize - 1) / PointerSize * PointerSize;

        foreach (var local in Definition.GetLocals(classes).Where(l => names.Add(l.Field)))
        {
            yield return new MemoryField(local.Field, offset, PointerSize) { Target = local.ClassName };

            offset += PointerSize;
        }

        foreach (var call in tree.GetCallFields(className).Where(c => names.Add(c.Field)))
        {
            yield return new MemoryField(call.Field, offset, PointerSize) { Target = call.Function };

            offset += PointerSize;
        }
    }

    private string? GetStorageName(ulong address, string className, IReadOnlyList<string> classes)
    {
        if (Definition.GetHoBtNameField(classes) is { } hobtField
            && FindField(className, hobtField) is { } hobt
            && TryReadNumber(address + (ulong)hobt.Offset, hobt.Length, out var hobtId)
            && tree.Repository.Schema?.GetHoBt((long)hobtId)?.DisplayName is { } hobtName)
        {
            return hobtName;
        }

        return Definition.GetObjectNameField(classes) is { } objectField
               && FindField(className, objectField) is { } objectId
               && TryReadNumber(address + (ulong)objectId.Offset, objectId.Length, out var id)
            ? tree.Repository.Schema?.GetObjectName((int)id)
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

        if (ReadType(address, className) is not { } type)
        {
            return;
        }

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
        var children = GetEdgeChildren();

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

        return;

        string? Resolve(Item item, int depth)
        {
            if (item.Value is not null || depth > Definition.LinkDepth)
            {
                return item.Value;
            }

            foreach (var field in Definition.GetValueFields(GetRuleClasses(item.Name)))
            {
                var sources = children[item.Key].Where(c => c.Edge!.Field == field && IsInUse(item, field, c.Edge.Index))
                    .Select(c => (c.Edge!.Order, Item: c))
                    .Concat(GetCopySources(item, field))
                    .OrderBy(s => s.Order)
                    .Select(s => s.Item)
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
    }

    private IEnumerable<(int Order, Item Item)> GetCopySources(Item item, string field)
    {
        foreach (var copy in CopyLinks.Where(c => c.Item == item && c.Field == field && IsInUse(item, field, c.Index)))
        {
            if (FindCopy(copy.Pointer) is { } source)
            {
                yield return (copy.Order, source);
            }
        }
    }

    private static bool IsInUse(Item item, string field, int index) => item.CurrentList != field || index == item.CurrentIndex;

    private void ValueFromReferences()
    {
        var referenceClass = Definition.Binding.ReferenceClass;

        foreach (var item in Items.Values.Where(i => i.Value is null && i.Address != 0))
        {
            if (Definition.IsReferenceValue(GetRuleClasses(item.LayoutClass))
                && tree.GetBoundReference(item.Address, snapshotPosition) is > 0 and var reference)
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

                int? count = Memory.TryRead(instruction.Address, code.StackChangeField, out int found) ? found : null;

                var target = Memory.TryRead(instruction.Address, code.SecondParameterField, out ulong jump) ? jump : 0;

                instructions[index] = instruction;

                entries[index] = (count, target, handler == 0);

                handlers[index] = handler == 0 ? null : tree.Repository.GetSymbolText(handler);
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

        foreach (var write in tree.Store.GetChanges(block, offset, length, snapshotPosition, true))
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

        foreach (var write in tree.Store.GetChanges(block, offset, length, snapshotPosition, false))
        {
            if (later is { } candidate && !IsJump(ReadPointer(address, write.Position), candidate))
            {
                return tree.Store.GetPoint(candidate.Index);
            }

            later = write;
        }

        return later is { } first && !IsJump(0, first) ? tree.Store.GetPoint(first.Index) : null;
    }

    private ulong ReadPointer(ulong address, TracePosition position)
        => GetMemory(position).TryRead(address, out ulong value) ? value : 0;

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

        var writes = tree.Store.GetWrites(block);

        for (var index = writes.Count - 1; index >= 0 && latest is null; index--)
        {
            var write = writes[index];

            if (write.Position <= snapshotPosition
                && write.Offset <= current
                && current < write.Offset + write.Length
                && ReadWrittenPointer(write, field, current - write.Offset) == next)
            {
                latest = write.Position;
            }
        }

        if (latest is not { } position)
        {
            return null;
        }

        var memory = GetMemory(position);

        return memory.TryRead(executor, layout.StackField, out ulong stack) && stack != 0
            ? (memory, stack + (ulong)(slot * Layout.RowBuffer.EntryField.Length), position)
            : null;
    }

    private ulong ReadWrittenPointer(MemoryHistoryWrite write, ulong address, int start)
    {
        if (start + PointerSize > write.Length)
        {
            return ReadPointer(address, write.Position);
        }

        Span<byte> bytes = stackalloc byte[PointerSize];

        tree.Store.CopyBytes(write, start, bytes);

        return BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }

    private string? ReadLoadedValue(MemoryHistoryReader memory, ulong variant, SqlTypeInfo? operandType)
    {
        var type = memory.TryRead(variant, Layout.RowBuffer.TypeField, out byte own) && own != 0
            ? own
            : operandType?.TypeId ?? 0;

        var known = operandType is { } operand && operand.TypeId == type ? operand : default;

        return ReadVariant(memory, variant, type, known.Precision, known.Scale);
    }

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

        return GetVtableClass(start) is { } className ? ReadType(start, className) : null;
    }

    private SqlTypeInfo? ReadType(ulong address, string className)
    {
        if (Definition.GetTypeFields(GetRuleClasses(className)) is not { } names
            || FindField(className, names.Type) is not { } typeField
            || !Memory.TryRead(address, typeField, out ulong header))
        {
            return null;
        }

        var details = FindField(className, names.Details) is { } detailsField
                      && Memory.TryRead(address, detailsField, out ulong found)
            ? found
            : 0;

        return SqlTypeInfo.Create(header, details);
    }

    private string? ReadCachedValue(ulong address, string className, TraceTreeDefinition.CachedValueRule rule)
        => ReadCachedValue(Memory, address, className, rule);

    private string? ReadCachedValue(MemoryHistoryReader memory,
                                    ulong address,
                                    string className,
                                    TraceTreeDefinition.CachedValueRule rule)
    {
        if (FindField(className, rule.VariantField) is not { } variant)
        {
            return null;
        }

        var type = FindField(className, rule.TypeField) is { } typeField
            ? GetReferenceType(ReadPointer(address + (ulong)typeField.Offset))
            : null;

        return ReadLoadedValue(memory, address + (ulong)variant.Offset, type);
    }

    private static void SetLoadedValue(Item item, string value, bool isHeld)
    {
        item.Value = value;

        item.IsData = true;

        item.IsHeld = isHeld;

        item.ValueProperty = new TraceTreeProperty(ValuePropertyName, value, true, isHeld, true);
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

    private bool IsInUse(ulong address) => StageWriters.Contains(address) || IsRead(address);

    private List<(ulong Writer, ulong Target, TracePosition Position)> GetStageWrites()
    {
        if (root < 0)
        {
            return [];
        }

        var span = tree.Stages[root].Span;

        return [.. tree.Repository.Writers.Where(w => w.Position >= span.From.Position && w.Position <= span.To.Position)];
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

    private static Item? GetOwnerNode(Item item) => GetOwners(item).FirstOrDefault(o => o.Type != TraceTreeNodeType.EmbeddedObject);

    private protected void EmbedNodes()
    {
        foreach (var item in Items.Values.Where(i => (i.Type is not (TraceTreeNodeType.LinkedObject
                                                                  or TraceTreeNodeType.EmbeddedObject
                                                                  or TraceTreeNodeType.BoundValue)
                                                      || IsEmbeddedValue(i)
                                                      || IsNestedValue(i))
                                                    && i.Edge?.Field is not null
                                                    && Items.ContainsKey(i.Parent)))
        {
            var parent = Items[item.Parent];

            var field = item.Edge!.Field!;

            if ((IsEmbeddedValue(item) || IsNested(item.LayoutClass) || IsEmbedded(parent.LayoutClass, field, item.LayoutClass))
                && !IsReferenceField(parent.LayoutClass, field))
            {
                item.Type = TraceTreeNodeType.EmbeddedObject;

                item.IsNested = !IsTableRow(parent, field, item.LayoutClass, item.Edge.Index);
            }
        }
    }

    private void LinkReferences()
    {
        var children = GetEdgeChildren();

        var references = new List<(Item Item, TraceTreeDefinition.ReferenceRule Rule, int Index)>();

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

                PointerLinks.Add((item, rule.Field, pointer, -1));
            }
            else if (element is not null)
            {
                element.Parent = item.Key;

                if (element.Type == TraceTreeNodeType.LinkedObject
                    && IsEmbedded(item.LayoutClass, rule.ArrayField, element.LayoutClass))
                {
                    element.Type = TraceTreeNodeType.EmbeddedObject;
                }
            }
            else if (children[item.Parent].FirstOrDefault(c => c.Edge!.Field == rule.ArrayField && c.Edge.Index == position) is { } shared)
            {
                AddLink(item, shared.Key, rule.Field);
            }
        }
    }

    private List<int>? ReadMarks(long parent, TraceTreeDefinition.ReferenceRule rule, ILookup<long, Item> children)
    {
        if (!Items.TryGetValue(parent, out var owner)
            || FindField(owner.LayoutClass, rule.MarkField!) is not { } field
            || ReadPointer(owner.Address + (ulong)field.Offset) is not (> 0 and var bitmap))
        {
            return null;
        }

        var count = children[parent].Where(c => c.Edge!.Field == rule.ArrayField).Select(c => c.Edge!.Index + 1).DefaultIfEmpty(0).Max();

        return ExpressionOperandMap.ReadSetBits(Memory, bitmap, count);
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
        while (Items.Values.Where(i => IsLinked(i)
                                      && i.Address != 0
                                      && i.Copies is null
                                      && !i.IsToken
                                      && !Released.ContainsKey(i.Key)
                                      && i.Owner?.Address != i.Address)
                           .GroupBy(i => i.Address)
                           .Where(g => g.Count() > 1)
                           .OrderBy(g => g.Min(GetDepth))
                           .FirstOrDefault() is { } group)
        {
            var kept = group.OrderBy(IsUnderHiddenField)
                            .ThenBy(IsLocalMember)
                            .ThenBy(i => !IsEmbeddedMember(i) || IsPointerMember(i))
                            .ThenBy(i => !IsOrigin(i))
                            .ThenBy(i => !IsEmbeddedMember(i))
                            .ThenBy(i => !IsInContainer(i))
                            .ThenBy(GetDepth)
                            .First();

            var isEmbeddedMember = IsEmbeddedMember(kept);

            var isUncontained = Definition.IsShared(GetRuleClasses(kept.LayoutClass))
                                && group.Select(GetContainer).Distinct().Count(c => c is not null) > 1;

            SurveyMap?.SharedKeys.Add(kept.Key);

            if (kept.Type == TraceTreeNodeType.EmbeddedObject
                && kept.Edge is { Index: >= 0, Field: var field }
                && !(Items.TryGetValue(kept.Parent, out var owner) && Definition.IsEmbedded(GetRuleClasses(owner.LayoutClass), field!)))
            {
                foreach (var sibling in Items.Values.Where(i => i.Parent == kept.Parent
                                                                && i.Type == TraceTreeNodeType.EmbeddedObject
                                                                && i.Edge is { Index: >= 0 } edge
                                                                && edge.Field == field))
                {
                    sibling.Type = TraceTreeNodeType.LinkedObject;

                    SurveyMap?.LinkedKeys.Add(sibling.Key);
                }
            }

            if ((!isEmbeddedMember && !IsEmbeddedOriginElement(kept)) || isUncontained)
            {
                kept.Type = TraceTreeNodeType.LinkedObject;

                SurveyMap?.LinkedKeys.Add(kept.Key);
            }

            if (isUncontained)
            {
                Uncontained.Add(kept.Key);

                SurveyMap?.UncontainedKeys.Add(kept.Key);
            }

            var isOrigin = IsOrigin(kept) || (isEmbeddedMember && group.Any(i => i != kept && IsOrigin(i)));

            foreach (var duplicate in group.Where(i => i != kept))
            {
                if (Items.TryGetValue(duplicate.Parent, out var parent)
                    && isOrigin
                    && duplicate.Edge?.Field is { } copy
                    && !IsOrigin(duplicate)
                    && !IsOwnSlot(parent, duplicate, kept)
                    && !fields.IsShown(parent.ObjectPath, parent.LayoutClass, copy))
                {
                    parent.UnusedFields.Add(copy);

                    SurveyMap?.AddCopy(parent.Key, copy, duplicate.Edge.Index, true);
                }
                else if (parent is not null)
                {
                    AddLink(parent, kept.Key, duplicate.Edge?.Field, duplicate.Edge?.Index ?? -1);

                    if (duplicate.Edge?.Field is { } linked)
                    {
                        SurveyMap?.AddCopy(parent.Key, linked, duplicate.Edge.Index, false);
                    }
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

        foreach (var key in RunMap.LinkedKeys)
        {
            if (Items.TryGetValue(key, out var linked) && linked.Type == TraceTreeNodeType.EmbeddedObject)
            {
                linked.Type = TraceTreeNodeType.LinkedObject;
            }
        }

        Uncontained.UnionWith(RunMap.UncontainedKeys.Where(k => Items.ContainsKey(k) && !Released.ContainsKey(k)));
    }

    private bool IsOwnSlot(Item parent, Item duplicate, Item kept)
    {
        if (duplicate.Edge is not { Field: { } field, Index: -1, Offset: >= 0 } edge)
        {
            return false;
        }

        var slot = (parent.Key, field, edge.Index);

        if (RunMap.OwnSlots.Contains(slot) || SurveyMap?.OwnSlots.Contains(slot) == true)
        {
            return true;
        }

        if (kept.Edge is not { Index: -1, Offset: >= 0 } keptEdge || !Items.TryGetValue(kept.Parent, out var keptParent))
        {
            return false;
        }

        var duplicateSlot = parent.Address + (ulong)edge.Offset;

        var keptSlot = keptParent.Address + (ulong)keptEdge.Offset;

        if (ReadPointer(duplicateSlot) != duplicate.Address
            || ReadPointer(keptSlot) != kept.Address
            || !HoldsOtherObject(duplicateSlot, keptSlot))
        {
            return false;
        }

        SurveyMap?.OwnSlots.Add(slot);

        return true;
    }

    private static HashSet<long> GetSubtree(IEnumerable<Item> tops, Func<long, IEnumerable<Item>> getChildren)
    {
        var found = new HashSet<long>();

        var pending = new Stack<Item>(tops);

        while (pending.TryPop(out var item))
        {
            if (found.Add(item.Key))
            {
                foreach (var child in getChildren(item.Key))
                {
                    pending.Push(child);
                }
            }
        }

        return found;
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

    private void FoldValueSources()
    {
        foreach (var item in Items.Values.Where(i => i.Type == TraceTreeNodeType.EmbeddedObject).OrderByDescending(GetDepth).ToList())
        {
            var folded = item.ValueSources.Where(s => s.Type == TraceTreeNodeType.EmbeddedObject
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

    private List<TraceTreeSnapshotNode> Order()
    {
        var children = GetChildren();

        var holdingOnly = GetHoldingOnly();

        var linkedTo = Items.Values.SelectMany(i => i.Links).ToHashSet();

        var nodes = new List<TraceTreeSnapshotNode>();

        var roots = Items.Values.Where(i => i.Parent == NoParent)
                                .OrderBy(i => i.Type == TraceTreeNodeType.Stage ? i.Key : long.MaxValue)
                                .ToList();

        foreach (var root in roots)
        {
            Visit(root, null, false, null);
        }

        DropContainedFills(nodes);

        return nodes;

        void Visit(Item item, (TraceTreeDefinition.PanelRule Rule, long Root)? panel, bool isPanelEnd, long? container)
        {
            var text = Definition.GetText(item.Type, IsLinked(item) ? GetRuleClasses(item.LayoutClass) : []);

            var classes = GetRuleClasses(item.LayoutClass).Union(GetRuleClasses(item.Name)).ToList();

            var parentClasses = Items.TryGetValue(item.Parent, out var parent)
                ? GetRuleClasses(parent.LayoutClass).Union(GetRuleClasses(parent.Name)).ToList()
                : [];

            var field = item.Edge?.Field;

            IReadOnlyList<string> headings = IsTableRow(item) ? Definition.GetHeadings(classes) : [];

            var columns = GetColumns(item, headings);

            var stack = GetStack(item, classes);

            var third = stack
                        ?? (Definition.GetThirdText(classes) is { } template ? TraceTreeDefinition.Format(template, GetKey) : null);

            var stepRule = Definition.GetStep(classes);

            var step = GetStep(item, stepRule?.Field);

            var containerRule = Definition.GetContainer(classes);

            var title = TraceTreeDefinition.Format(text.Title, GetKey);

            var detail = RunMap.GetDetail(item.Key,
                IsHeadingShown(item, headings, DetailHeading)
                    ? TraceTreeDefinition.Format(text.Detail, GetKey)
                    : string.Empty,
                field);

            nodes.Add(new TraceTreeSnapshotNode(item.Key,
                item.Parent,
                item.Type,
                item.Name,
                item.PageAddress ?? item.Address,
                item.FromPosition)
            {
                Stage = item.Type == TraceTreeNodeType.Stage ? (int)item.Key : -1,
                Index = item.Edge?.Index ?? -1,
                Field = item.Edge?.Field,
                Offset = item.Edge?.Offset ?? -1,
                FieldOffsets = GetFieldOffsets(item.LayoutClass),
                ObjectSize = GetKnownSize(item.LayoutClass),
                FieldAddress = GetFieldAddress(item, parent),
                FieldLengths = GetFieldLengths(item.LayoutClass),
                Watch = item.Watch ?? GetWatch(item.Address, GetKnownSize(item.LayoutClass), Released.GetValueOrDefault(item.Key, SnapshotPosition)),
                FrameWatch = field is not null && parent is not null && IsFrameField(item, parentClasses, field)
                    ? new TraceTreeFrameWatch(field, GetFrameOwners(parent))
                    {
                        Function = item.Call?.Function,
                        ReturnField = item.Call is { } call
                            ? Tree.GetParameterName(call.Function, TraceCallArgumentReader.ReturnParameter)
                            : null
                    }
                    : null,
                GroupId = item.GroupId,
                ChildGroups = item.ChildGroups,
                ValueType = item.ValueType ?? GetKeyValueType(item),
                Value = item.Value,
                ValueName = item.ValueName,
                IsData = item.IsData,
                IsHeld = item.IsHeld,
                IsFed = item.IsFed,
                IsHoldingOnly = holdingOnly.Contains(item.Key),
                IsUpdated = UpdatedNodes.Contains(item.Key) && !IdleNodes.ContainsKey(item.Key),
                IdleRoot = IdleNodes.TryGetValue(item.Key, out var idleRoot) ? idleRoot : null,
                ObjectClass = item.ObjectClass,
                LayoutClass = item.LayoutClass,
                ObjectPath = item.ObjectPath,
                PathRoot = GetPathRoot(item),
                IsCall = item.Call is not null,
                CallReplayNodeIndex = item.Call?.ReplayNodeIndex ?? -1,
                CurrentCallReturn = GetCurrentCallReturn(item),
                CurrentCallWatch = GetCurrentCallWatch(item),
                NamingAddress = item.NamingAddress,
                Links = [.. item.Links.Distinct()],
                Fills = [.. item.Fills.Distinct().Where(t => !IsFilledThroughSender(item, t))],
                Sources = GetSources(item),
                Via = [.. item.Via.Where(v => v != item.Key && Items.ContainsKey(v) && !IdleNodes.ContainsKey(v)).Distinct()],
                LinkFields = item.LinkFields,
                LinkTargetFields = item.LinkTargetFields,
                LinkIndexes = item.LinkIndexes,
                LinkMembers = item.LinkMembers,
                LinkRoles = item.LinkRoles,
                LinkRoleLengths = Definition.GetWriterRoleLengths(classes),
                LinkValues = item.LinkValues,
                Properties = RunMap.GetProperties(item.Key,
                        [.. new[] { item.ValueProperty, item.ProbeProperty }.OfType<TraceTreeProperty>(),
                            .. GetProperties(item, classes),
                            .. GetAddressFields(item, classes, children),
                            .. new[] { item.ReadProperty, item.CurrentProperty }
                                .OfType<TraceTreeProperty>()
                                .Where(p => !fields.IsHidden(item.ObjectPath, item.LayoutClass, p.Name))],
                        item.UnusedFields)
                    .Where(p => !item.ObjectFields.Contains(p.Name))
                    .Select(p => ClearIfNotLive(item, p))
                    .ToList(),
                UnusedFields = [.. item.UnusedFields.Distinct()],
                EmptyFields = [.. GetEmptyFields(item, classes, children)],
                IsList =item.Type != TraceTreeNodeType.EmbeddedObject && Definition.IsList(classes),
                IsNested = item.IsNested,
                IsDeclaredClass = IsDeclaredClass(item, parent),
                IsEmpty = item.IsEmpty,
                Headings = GetHeadings(item, headings, columns),
                Cells = [.. RunMap.GetCells(item.Key, GetCells(item, headings, columns, third, children))
                    .Select(c => ClearIfNotLive(item, c))],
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
                IsLeft = field is not null && Definition.IsLeft(parentClasses, field),
                IsCollapsed = field is not null
                              && (Definition.IsCollapsed(parentClasses, field) || Definition.IsCollapsed(classes))
                              && !IsExpanded(classes, parentClasses),
                IsContainerCollapsed = item.Edge is { Field: { } name } edge
                                       && CollapsedFields.Contains((edge.Parent, name))
                                       && !IsExpanded(classes, parentClasses),
                IsFromHeader = field is not null && Definition.IsFromHeader(parentClasses, field),
                IsObjectLink = field is not null && Definition.IsObjectLink(parentClasses, field),
                IsBottomRight = field is not null
                                && (Definition.IsBottomRight(parentClasses, field) || Definition.IsBottomRight(classes)),
                NodePosition = GetNodePosition(item, parentClasses),
                IsOutput = item.IsOutput,
                IsExpression = item.IsExpression,
                IsDetached = Detached.Contains(item.Key),
                FillLabels = item.FillLabels,
                IdleFills = [.. item.FillLabels.Where(f => IsPathNotTaken(f.Value)).Select(f => f.Key).Union(item.PendingFills)],
                Title = title,
                Detail = detail,
                MaximumTitleLength = RunMap.GetTitleLength(item.Key, title),
                MaximumDetailLength = RunMap.GetDetailLength(item.Key, detail, field),
                Panel = panel?.Rule.Name,
                Align = Definition.GetAlign(classes),
                Stack = stack,
                Container = containerRule is not null ? item.Key : container,
                ContainerTitle = containerRule?.Title is { } containerTitle ? TraceTreeDefinition.Format(containerTitle, GetKey) : null,
                ContainerColour = containerRule?.Colour,
                ContainerIcon = containerRule?.Icon,
                ContainerBadge = containerRule?.Badge,
                PanelRoot = panel?.Root
            });

            var ordered = item.Type == TraceTreeNodeType.Stage
                ? children[item.Key].OrderBy(c => c.FromPosition)
                : children[item.Key].OrderBy(c => c.Edge?.Order ?? int.MaxValue).ThenBy(c => c.FromPosition);

            foreach (var child in ordered)
            {
                var childPanel = GetChildPanel(child);

                var own = Definition.IsContainer(classes) ? item.Key : container;

                var childContainer = own is not null
                                     && !Uncontained.Contains(child.Key)
                                     && !Definition.IsOutside(GetRuleClasses(child.LayoutClass))
                                     && child.Edge?.Field is { } through
                                     && (Definition.IsContainerField(classes, through)
                                         || (Definition.HasContainerFields(classes) && !linkedTo.Contains(child.Key)))
                    ? own
                    : null;

                Visit(child,
                    childPanel,
                    childPanel is { } entered && (child.Edge?.Field == entered.Rule.EndField || IsSent(child)),
                    childContainer);
            }

            return;

            string? GetKey(string key) => GetText(item, key);

            (TraceTreeDefinition.PanelRule Rule, long Root)? GetChildPanel(Item child)
            {
                if (panel is { } current && (!isPanelEnd || IsSent(child)))
                {
                    return current;
                }

                return child.Edge?.Field is { } name && Definition.GetPanel(classes, name) is { } rule ? (rule, child.Key) : null;
            }
        }
    }

    internal static void DropContainedFills(List<TraceTreeSnapshotNode> nodes)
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

    private void AddLinkMember(Item item, Item target, ulong pointer, Dictionary<ulong, List<Item>> embedded)
    {
        var member = Slots.TryGetValue(pointer, out var slot) && slot.Buffer == target.Key
            ? slot.Key
            : GetEmbeddedMember(target, pointer, embedded);

        if (member is not { } key)
        {
            return;
        }

        if (!item.LinkMembers.TryGetValue(target.Key, out var members))
        {
            members = [];

            item.LinkMembers[target.Key] = members;
        }

        if (!members.Contains(key))
        {
            members.Add(key);
        }
    }

    private long? GetEmbeddedMember(Item target, ulong pointer, Dictionary<ulong, List<Item>> embedded)
        => pointer != target.Address && embedded.TryGetValue(pointer, out var members)
            ? members.Where(m => GetOwnerNode(m) == target).MinBy(GetDepth)?.Key
            : null;

    private List<TraceTreeProperty> GetProperties(Item item, IReadOnlyList<string> classes)
        => item.Call is { } call ? GetCallProperties(item, call, classes)
           : item.Type == TraceTreeNodeType.Stage || item is { Type: TraceTreeNodeType.EmbeddedObject, IsNested: false }
            ? []
            : [.. Definition.GetProperties(classes).Concat(fields.GetShown(item.ObjectPath, item.LayoutClass)
                                                                 .Where(f => FindField(item.LayoutClass, f) is { Target: null }
                                                                             && !IsFollowedMember(item, f)
                                                                             && !item.ObjectFields.Contains(f)
                                                                             && !Definition.IsLinkOnly(classes, f)))
                                                   .Distinct()
                                                   .Where(f => !fields.IsHidden(item.ObjectPath, item.LayoutClass, f)
                                                               && (!item.UnusedFields.Contains(f)
                                                                   || fields.IsShown(item.ObjectPath, item.LayoutClass, f))
                                                               && IsListed(item, classes, f)
                                                               && !Definition.IsEvaluationStack(classes, f))
                                                   .Select(f => (Name: f, Value: GetPropertyText(item, f)))
                                                   .Where(p => p.Value is { Length: > 0 }
                                                               || fields.IsShown(item.ObjectPath, item.LayoutClass, p.Name)
                                                               || ((item.Address != 0 || IsWalk)
                                                                   && FindField(item.LayoutClass, p.Name) is not null))
                                                   .SelectMany(p => GetFieldProperties(item, classes, p.Name, p.Value))];

    private List<TraceTreeProperty> GetFieldProperties(Item item, IReadOnlyList<string> classes, string field, string? value)
        => GetPointerArrayProperties(item, field)
           ?? [new TraceTreeProperty(field,
                                     value ?? string.Empty,
                                     Address: GetPointerAddress(item, field),
                                     IsId: GetIdField(item, field) is not null,
                                     Page: GetPage(item, field))
               {
                   IsMember = FindField(item.LayoutClass, field) is { Structure: not null },
                   IsDisplay = Definition.IsDisplay(classes, field),
                   ValueType = IsPageField(item, field) ? TraceTreeValueType.Page : TraceTreeValueType.Text
               }];

    private bool IsFollowedMember(Item item, string field)
        => GetLinkFields(item.LayoutClass).Exists(f => f.Name == field && f is { Structure: not null, Target: not null });

    private List<TraceTreeProperty>? GetPointerArrayProperties(Item item, string field)
    {
        if (FindField(item.LayoutClass, field) is not { IsPointerArray: true } arrayField
            || item.Address == 0
            || !Memory.TryRead(item.Address, arrayField, out ulong pointer)
            || labels.GetPointerArray(pointer, snapshotPosition) is not { } elements)
        {
            return null;
        }

        return [.. elements.Select(e => new TraceTreeProperty(field,
                                                               GetPointerText(e.Value),
                                                               Address: e.Value,
                                                               Index: e.Offset / PointerSize)
                                        {
                                            Watch = GetWatch(pointer + (ulong)e.Offset, PointerSize)
                                        })];
    }

    private string? GetPropertyText(Item item, string field)
    {
        if (GetPointerField(item, field) is { } pointerField)
        {
            if (item.Address == 0 || !Memory.TryRead(item.Address, pointerField, out ulong pointer) || pointer == 0)
            {
                return null;
            }

            if (Definition.GetKeyValue(GetRuleClasses(item.LayoutClass), field) is { LengthField: not null } key)
            {
                if (!HasKeyColumns(item, key))
                {
                    return null;
                }

                if (ReadKeyValue(item, pointer, key, 0) is { } keyValue)
                {
                    return keyValue;
                }
            }

            if (pointerField.Target is { } target
                && Definition.GetCachedValue(GetRuleClasses(target)) is { } rule
                && GetStackEnd(item.Address + (ulong)pointerField.Offset, pointer) is null
                && ReadCachedValue(pointer, target, rule) is { } value)
            {
                return value;
            }

            return GetPointerText(pointer);
        }

        if (FindField(item.LayoutClass, field) is { Structure: { } structure } embedded
            && Definition.GetCachedValue(GetRuleClasses(structure)) is { } cached)
        {
            return item.Address == 0 ? null : ReadCachedValue(item.Address + (ulong)embedded.Offset, structure, cached);
        }

        if (GetIdField(item, field) is { } idField)
        {
            return GetIdText(item.Address, idField);
        }

        if (item.Address != 0
            && Definition.GetKeyValue(GetRuleClasses(item.LayoutClass), field) is { LengthField: null } inlineKey
            && FindField(item.LayoutClass, field) is { } keyField
            && ReadKeyValue(item, item.Address + (ulong)keyField.Offset, inlineKey, keyField.Length) is { } inlineValue)
        {
            return inlineValue;
        }

        return field != ValueKey && FindField(item.LayoutClass, field) is not null
            ? GetFieldText(item.Address, item.LayoutClass, field)
            : GetText(item, field);
    }

    private bool HasKeyColumns(Item item, TraceTreeDefinition.KeyValueRule rule)
        => rule.CountField is null
           || FindField(item.LayoutClass, rule.CountField) is not { } countField
           || (TryReadNumber(item.Address + (ulong)countField.Offset, countField.Length, out var count) && count > 0);

    private (TypeInfo Type, ulong HoBtId)? GetKeyType(Item item, TraceTreeDefinition.KeyValueRule rule)
        => FindOwner(item, rule.OwnerClass) is { } owner
           && FindField(owner.LayoutClass, rule.HoBtField) is { } hobtField
           && TryReadNumber(owner.Address + (ulong)hobtField.Offset, hobtField.Length, out var hobt)
           && tree.Repository.Schema?.GetKeyType((long)hobt, FirstKeyOrdinal) is { } keyType
            ? (keyType, hobt)
            : null;

    private ulong? GetKeyLength(Item item, TraceTreeDefinition.KeyValueRule rule, TypeInfo keyType, int inlineLength)
    {
        if (rule.LengthField is null)
        {
            return SqlTypeHelpers.IsFixedLength(keyType.DataType) && keyType.MaxLength > 0 && keyType.MaxLength <= inlineLength
                ? (ulong)keyType.MaxLength
                : null;
        }

        return FindField(item.LayoutClass, rule.LengthField) is { } lengthField
               && TryReadNumber(item.Address + (ulong)lengthField.Offset, lengthField.Length, out var length)
               && length <= (ulong)keyType.MaxLength
            ? length
            : null;
    }

    private string? GetKeyValueType(Item item)
        => item.Address != 0
           && Definition.GetPointerKeyValue(GetRuleClasses(item.LayoutClass)) is { } rule
           && HasKeyColumns(item, rule)
           && GetKeyType(item, rule) is ({ } keyType, _)
           && SqlTypeHelpers.TryGetTypeId(keyType.DataType, out var typeId)
            ? new SqlTypeInfo(typeId, 0, (ushort)keyType.MaxLength, keyType.Precision, keyType.Scale, 0).ToString()
            : null;

    private string? ReadKeyValue(Item item, ulong address, TraceTreeDefinition.KeyValueRule rule, int inlineLength)
    {
        if (GetKeyType(item, rule) is not ({ } keyType, var hobt))
        {
            return null;
        }

        var isCompressed = tree.Repository.Schema?.IsCompressed((long)hobt) == true;

        if ((rule.LengthField is null && isCompressed)
            || GetKeyLength(item, rule, keyType, inlineLength) is not { } length
            || (length == 0 && !isCompressed))
        {
            return null;
        }

        var data = new byte[length];

        if (Memory.Read(address, data) != data.Length)
        {
            return null;
        }

        return isCompressed
            ? CompressedDataConverter.CompressedBinaryToString(data, keyType.DataType, keyType.Precision, keyType.Scale)
            : DataConverter.BinaryToString(data, keyType.DataType, keyType.Precision, keyType.Scale);
    }

    private string GetPointerText(ulong pointer)
    {
        var address = MemoryValueText.GetAddressText(pointer);

        return labels.GetPointerDescription(pointer, snapshotPosition) is { } description ? $"{address} {description}" : address;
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
            || format.GetId(value, format.IsHoBtId ? null : tree.Repository.Schema) is not (var id, var name))
        {
            return null;
        }

        return name is null ? id : $"{id} {name}";
    }

    private bool IsPageField(Item item, string field) => FindField(item.LayoutClass, field) is { IsBytes: false, Format.IsPage: true };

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
        => !IsTableRow(item)
            ? []
            : [.. GetSelectedFields(item)
                        .Where(f => f != TraceTreeFields.ValueField && !headings.Contains(f))
                        .Select(f => (Name: f, Field: FindField(item.LayoutClass, f)))
                        .Where(f => f.Field is not null)
                        .OrderBy(f => f.Field!.Offset)
                        .Select(f => f.Name)];

    private bool IsHeadingShown(Item item, IReadOnlyList<string> headings, int heading)
        => heading >= headings.Count || !fields.IsHidden(item.ObjectPath, item.LayoutClass, headings[heading]);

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

    private List<TraceTreeProperty> GetCells(Item item,
                                             IReadOnlyList<string> headings,
                                             List<string> columns,
                                             string? third,
                                             ILookup<long, Item> children)
    {
        List<TraceTreeProperty> cells = headings.Count > ThirdHeading && IsHeadingShown(item, headings, ThirdHeading)
            ? [new TraceTreeProperty(headings[ThirdHeading], third ?? string.Empty)]
            : [];

        return [.. cells,
                .. columns.Select(c => GetLinkedName(item, c, children) is { } name
                                      ? new TraceTreeProperty(c, name)
                                      : new TraceTreeProperty(c,
                                                              GetPropertyText(item, c) ?? string.Empty,
                                                              Address: GetPointerAddress(item, c),
                                                              IsId: GetIdField(item, c) is not null))];
    }

    private string? GetLinkedName(Item item, string field, ILookup<long, Item> children)
        => children[item.Key].FirstOrDefault(c => c.Edge?.Field == field)?.Name
           ?? item.LinkFields.Where(l => l.Value == field && Items.ContainsKey(l.Key)).Select(l => Items[l.Key].Name).FirstOrDefault();

    private bool IsSelected(Item item, string className, string field)
        => tree.GetCallFunction(className, field) is { } function
            ? IsCallSelected(GetObjectPath(item, field), function)
            : IsSelected(item.ObjectPath, className, field);

    private bool IsSelected(string objectPath, string className, string field)
        => fields.IsShown(objectPath, className, field)
           || (GetDefaultFields(className).Contains(field) && !fields.IsHidden(objectPath, className, field));

    private IEnumerable<string> GetSelectedFields(Item item)
        => GetDefaultFields(item.LayoutClass).Where(f => !item.UnusedFields.Contains(f)
                                                         && !fields.IsHidden(item.ObjectPath, item.LayoutClass, f))
                                             .Concat(fields.GetShown(item.ObjectPath, item.LayoutClass))
                                             .Distinct();

    private HashSet<string> GetDefaultFields(string className) => tree.GetDefaultFields(className, root);

    private bool IsColumn(IReadOnlyList<string> classes, Item item, string className, string field)
        => IsTableRow(item) && fields.IsShown(item.ObjectPath, className, field) && Definition.GetHeadings(classes).Count > 0;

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

            item.Value = tree.Repository.Schema?.GetColumnName((long)hobt, (int)ordinal);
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

    private HashSet<long> GetHoldingOnly()
    {
        var holders = RowHolders.Where(k => Items.TryGetValue(k, out var item) && item is { IsData: false, IsHeld: false }).ToHashSet();

        if (holders.Count == 0)
        {
            return holders;
        }

        var users = Items.Values.SelectMany(i => GetSources(i).Concat(i.Via).Select(s => (Source: s, User: i.Key)))
                                .ToLookup(p => p.Source, p => p.User);

        int removed;

        do
        {
            removed = holders.RemoveWhere(h => users[h].Any(u => u != h && !holders.Contains(u)));
        }
        while (removed > 0);

        return holders;
    }

    private IEnumerable<TraceTreeProperty> GetAddressFields(Item item, IReadOnlyList<string> classes, ILookup<long, Item> children)
        => item.AddressFields.Distinct()
                             .Where(p => !Definition.GetProperties(classes).Contains(p.Name)
                                         && !IsHiddenField(item, p.Name)
                                         && !item.LinkFields.ContainsValue(p.Name)
                                         && !children[item.Key].Any(c => c.Edge?.Field == p.Name));

    private TraceTreeProperty ClearIfNotLive(Item item, TraceTreeProperty property)
        => IsLive(item) ? property : property with { Value = string.Empty, Address = null, Page = null };

    private bool IsLive(Item item) => !Released.ContainsKey(item.Key) && !Uncreated.Contains(item.Key);

    private IEnumerable<string> GetEmptyFields(Item item, IReadOnlyList<string> classes, ILookup<long, Item> children)
        => item.EmptyFields.Distinct()
                           .Where(f => !Definition.GetProperties(classes).Contains(f)
                                       && !item.LinkFields.ContainsValue(f)
                                       && !children[item.Key].Any(c => c.Edge?.Field == f));

    private void HideFields()
    {
        foreach (var item in Items.Values.Where(i => fields.IsHidden(i.ObjectPath, i.LayoutClass, TraceTreeFields.ValueField)))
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
            item.Links.RemoveAll(t => item.LinkFields.TryGetValue(t, out var field) ? IsHiddenField(item, field) : IsWalk);

            foreach (var target in item.LinkFields.Keys.Where(t => !item.Links.Contains(t)).ToList())
            {
                item.LinkFields.Remove(target);
            }
        }

        bool IsHidden(long owner, string field) => Items.TryGetValue(owner, out var parent) && IsHiddenField(parent, field);
    }

    private bool IsHiddenField(Item parent, string field)
        => GetRuleClasses(parent.LayoutClass) is var classes
           && (fields.IsHidden(parent.ObjectPath, parent.LayoutClass, field)
               || IsColumn(classes, parent, parent.LayoutClass, field)
               || (Definition.IsOptional(classes, field) && !fields.IsShown(parent.ObjectPath, parent.LayoutClass, field))
               || (FindField(parent.LayoutClass, field) is not null
                   && Definition.IsStartedOff(RootStage, classes, field)
                   && !fields.IsShown(parent.ObjectPath, parent.LayoutClass, field)));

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

    private bool IsEmbeddedMember(Item item)
        => item.Call is not null
           || (item is { Type: TraceTreeNodeType.EmbeddedObject, Edge: { Index: < 0, Field: { } field } }
               && Items.TryGetValue(item.Parent, out var owner)
               && Definition.IsEmbedded(GetRuleClasses(owner.LayoutClass), field));

    private bool IsEmbeddedOriginElement(Item item)
        => item is { Type: TraceTreeNodeType.EmbeddedObject, Edge: { Index: >= 0, Field: { } field } }
           && Items.TryGetValue(item.Parent, out var owner)
           && GetRuleClasses(owner.LayoutClass) is var classes
           && Definition.IsEmbedded(classes, field)
           && Definition.IsOrigin(classes, field);

    private bool IsPointerMember(Item item)
        => item is { Call: null, Edge.Field: { } field }
           && Items.TryGetValue(item.Parent, out var owner)
           && GetPointerField(owner, field) is not null;

    private bool IsLocalMember(Item item)
        => item is { Call: null, Edge.Field: { } field }
           && Items.TryGetValue(item.Parent, out var owner)
           && Definition.GetLocal(GetRuleClasses(owner.LayoutClass), field) is not null;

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

    private TraceTreeNodePosition GetNodePosition(Item item, List<string> parentClasses)
    {
        var position = item.Edge?.Field is { } field ? Definition.GetNodePosition(parentClasses, field) : TraceTreeNodePosition.Bottom;

        return position is TraceTreeNodePosition.Bottom or TraceTreeNodePosition.Split && Uncontained.Contains(item.Key)
            ? TraceTreeNodePosition.Right
            : position;
    }

    private long? GetContainer(Item item)
    {
        var depth = 0;

        for (var current = item; depth <= Items.Count; depth++)
        {
            if (Definition.IsContainer(GetRuleClasses(current.LayoutClass)))
            {
                return current.Key;
            }

            if (current.Edge?.Field is not { } field || !Items.TryGetValue(current.Parent, out var parent))
            {
                return null;
            }

            var parentClasses = GetRuleClasses(parent.LayoutClass);

            if (current.Type != TraceTreeNodeType.EmbeddedObject
                && Definition.GetNest(parentClasses, field) is null
                && !Definition.IsContainerField(parentClasses, field))
            {
                return null;
            }

            current = parent;
        }

        return null;
    }

    private TracePosition? GetLastFill(ulong address)
        => GetBlock(address) is >= 0 and var block && LastFills.TryGetValue(block, out var position) ? position : null;

    private Dictionary<int, TracePosition> GetLastFills()
    {
        var lastFills = new Dictionary<int, TracePosition>();

        foreach (var fill in tree.Repository.Fills.Where(f => f.Position <= snapshotPosition))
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
        => field.Structure is null
           && GetLastFill(address) is { } filled
           && ReadPointer(address + (ulong)field.Offset, filled) is >= MinimumAddress and <= MaximumAddress and var row
           && GetObjectClass(row) is { } className
           && HoldsRecord(className)
            ? row
            : ReadLink(address, field);

    private ulong ReadLink(ulong address, MemoryField field)
    {
        if (field.Structure is not null)
        {
            return address + (ulong)field.Offset;
        }

        var pointer = ReadPointer(address + (ulong)field.Offset);

        return IsEmptyListHead(address, pointer) ? 0 : pointer;
    }

    private bool IsEmptyListHead(ulong owner, ulong pointer)
        => pointer != 0
           && GetBlock(pointer) is >= 0 and var block
           && block == GetBlock(owner)
           && ReadPointer(pointer) == pointer;

    private bool HoldsRecord(string className)
        => Definition.GetRecord(GetRuleClasses(className)) is not null
           || GetLinkFields(className).Exists(f => f is { Structure: not null, Target: { } target } && HoldsRecord(target));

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

        LinkWrittenColumns(columns);

        foreach (var column in columns.GroupBy(c => (c.HoBt, c.Ordinal)))
        {
            var writer = column.MaxBy(c => counts[c.Owner.Key]);

            if (counts[writer.Owner.Key] <= 1 || GetOwnerNode(writer.Item) is not { } node)
            {
                continue;
            }

            foreach (var reader in column.Where(c => counts[c.Owner.Key] == 1))
            {
                AddLink(reader.Item, node.Key, SameColumnField);
            }
        }
    }

    private Item? FindOwner(Item item, string ownerClass)
        => GetParentChain(item.Parent).Take(MaximumOwnerSteps).FirstOrDefault(o => Layout.IsClass(o.LayoutClass, ownerClass));

    private string? GetElementName(Item item)
        => item.Edge is { Index: >= 0, Field: { } field } edge && Items.TryGetValue(edge.Parent, out var owner)
            ? Definition.GetElementName(GetRuleClasses(owner.LayoutClass), field)
            : null;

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
        FieldKey => GetElementName(item) ?? item.Edge?.Field,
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
            return ReadPointer(fieldAddress) is > 0 and var code ? tree.Repository.GetSymbolText(code) : null;
        }

        if (field.Target is not null && !field.IsArray && !field.IsObjectArray)
        {
            return GetTargetText(ReadPointer(fieldAddress), field.Target);
        }

        if (field.IsText)
        {
            return WideTextReader.Read(Memory, ReadPointer(fieldAddress));
        }

        if (field.Decoder == MemoryFieldDecoder.LockResource)
        {
            return GetLockResourceText(fieldAddress, field.Length);
        }

        if (!field.IsNumber || !TryReadNumber(fieldAddress, field.Length, out var value))
        {
            return null;
        }

        return MemoryValueText.GetText(Layout, field, value, tree.Repository.Schema);
    }

    private string? GetTargetText(ulong address, string target)
    {
        if (address == 0 || !Visiting.Add(address))
        {
            return null;
        }

        var className = GetLayoutClass(GetObjectClass(address), target);

        var text = tree.GetName(address) ?? Definition.GetValueText(GetRuleClasses(className), k => GetFieldText(address, className, k));

        Visiting.Remove(address);

        return text;
    }

    private Item Add(ulong address, TraceTreeNodeType type, string name, string objectClass)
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

    private bool IsExpanded(IReadOnlyList<string> classes, IReadOnlyList<string> parentClasses)
        => fields.Templates.IsExpanded(classes) || fields.Templates.IsExpanded(parentClasses);

    private bool IsEmbedded(string className)
        => GetRuleClasses(className) is var classes && Definition.IsEmbedded(classes) && !IsNotEmbedded(classes);

    private bool IsEmbedded(string ownerClass, string field, string className)
        => Definition.IsEmbedded(GetRuleClasses(ownerClass), field) && !IsNotEmbedded(GetRuleClasses(className));

    private bool IsNotEmbedded(IReadOnlyList<string> classes) => fields.Templates.IsNotEmbedded(classes) || Definition.IsOutside(classes);

    private static bool IsTableRow(Item item) => item is { Type: TraceTreeNodeType.EmbeddedObject, IsNested: false };

    private protected bool IsReferenceField(string ownerClass, string field)
        => Definition.GetDisplayType(GetRuleClasses(ownerClass), field) == TraceTreeFieldDisplayType.Reference;

    private protected bool IsTableRow(Item owner, string field, string className, int index)
        => index >= 0
           && (Definition.GetDisplayType(GetRuleClasses(owner.LayoutClass), field) is { } displayType
               ? displayType == TraceTreeFieldDisplayType.Table
               : Definition.GetHeadings(GetRuleClasses(className)).Count > 0);

    private bool IsEmbeddedValue(Item item) => item.Type == TraceTreeNodeType.BoundValue && IsEmbedded(item.LayoutClass);

    private bool IsNested(string className)
        => GetRuleClasses(className) is var classes && Definition.IsNested(classes) && !IsNotEmbedded(classes);

    private bool IsNestedValue(Item item) => item.Type == TraceTreeNodeType.BoundValue && IsNested(item.LayoutClass);

    private MemoryField? FindField(string className, string name) => GetFields(className).Find(f => f.Name == name);

    private List<MemoryField> GetFields(string className)
        => FieldsByClass.TryGetValue(className, out var fields) ? fields : FieldsByClass[className] = Layout.GetFields(className);

    private Dictionary<string, int> GetFieldOffsets(string className)
        => FieldOffsetsByClass.TryGetValue(className, out var offsets)
            ? offsets
            : FieldOffsetsByClass[className] = GetFields(className).DistinctBy(f => f.Name).ToDictionary(f => f.Name, f => f.Offset);

    private Dictionary<string, int> GetFieldLengths(string className)
        => FieldLengthsByClass.TryGetValue(className, out var lengths)
            ? lengths
            : FieldLengthsByClass[className] = GetFields(className).DistinctBy(f => f.Name).ToDictionary(f => f.Name, f => f.Length);

    private TraceTreeWatch? GetWatch(ulong address, int length)
        => address != 0 && GetBlock(address) is >= 0 and var block
            ? new TraceTreeWatch(block, (int)(address - tree.Store.Blocks[block].Address), length)
            : null;

    private TraceTreeWatch? GetWatch(ulong address, int length, TracePosition position)
        => position == SnapshotPosition
            ? GetWatch(address, length)
            : address != 0 && tree.Store.GetBlock(address, position) is >= 0 and var block
                ? new TraceTreeWatch(block, (int)(address - tree.Store.Blocks[block].Address), length)
                : null;

    private ulong GetFieldAddress(Item item, Item? parent)
        => item.Edge is { Index: < 0, Offset: >= 0, Field: { } field } edge
           && parent is { Address: not 0 }
           && GetFieldOffsets(parent.LayoutClass).TryGetValue(field, out var offset)
           && offset == edge.Offset
            ? parent.Address + (ulong)offset
            : 0;

    private bool IsDeclaredClass(Item item, Item? parent)
        => parent is not null
           && item.Edge is { Field: { } field }
           && GetDeclaredClass(parent, field) == item.ObjectClass;

    private string? GetDeclaredClass(Item parent, string field)
        => FindField(parent.LayoutClass, field) is { } declared
            ? declared.Target ?? declared.Structure
            : Definition.GetLocal(GetRuleClasses(parent.LayoutClass), field)?.ClassName;

    private int GetKnownSize(string className)
        => className.Length == 0
            ? 0
            : SizesByClass.TryGetValue(className, out var size)
                ? size
                : SizesByClass[className] = Layout.GetKnownSize(className);

    private int GetBlock(ulong address) => Memory.GetBlock(address);

    private static long GetFieldKey(long owner, MemoryField field, int index)
        => GetLinkKey(owner, field.Offset * MaximumElements + Math.Max(index, 0), 0);

    private string GetObjectPath(Item owner, string field) => tree.GetObjectPath(owner.ObjectPath, field);

    private static long GetPathRoot(Item item)
    {
        var root = item;

        while (root.Owner is { } owner)
        {
            root = owner;
        }

        return root.Key;
    }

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

        var found = tree.Repository.GetFirstWrite(block, (int)(address - tree.Store.Blocks[block].Address));

        return found.IsKnown && found <= SnapshotPosition ? found : TracePosition.Unknown;
    }

    private int GetDepth(Item item) => GetParentChain(item.Parent).Count();

    private IEnumerable<Item> GetParentChain(long key)
    {
        var steps = 0;

        for (var current = key;
             current != NoParent && Items.TryGetValue(current, out var item) && steps <= Items.Count;
             current = item.Parent)
        {
            yield return item;

            steps++;
        }
    }

    private static IEnumerable<Item> GetOwners(Item item)
    {
        for (var current = item; current is not null; current = current.Owner)
        {
            yield return current;
        }
    }

    private ILookup<long, Item> GetChildren() => Items.Values.Where(i => i.Parent != NoParent).ToLookup(i => i.Parent);

    private ILookup<long, Item> GetEdgeChildren()
        => Items.Values.Where(i => i.Parent != NoParent && i.Edge is not null).ToLookup(i => i.Parent);

    private static bool IsLinked(Item item) => item.Type is TraceTreeNodeType.LinkedObject or TraceTreeNodeType.EmbeddedObject;

    private TracePosition GetAllocated(ulong address)
        => GetBlock(address) is >= 0 and var block && tree.Store.Blocks[block].Address == address
            ? tree.Store.Blocks[block].FromPosition
            : TracePosition.Unknown;

    private bool IsAncestor(long node, long of) => GetParentChain(of).Any(i => i.Key == node);

    private static bool IsPreferred(Item parent, Item currentParent)
        => parent.FromPosition.IsKnown && (!currentParent.FromPosition.IsKnown || parent.FromPosition > currentParent.FromPosition);

    private string GetClassName(ulong address, string fallback) => address == 0 ? fallback : GetObjectClass(address) ?? fallback;

    private string GetLayoutClass(string? className, string target)
        => className is not null && Layout.IsClass(className, target) ? className : target;

    private string? GetObjectClass(ulong address)
    {
        if (!ClassesByAddress.TryGetValue(address, out var className))
        {
            className = Known.TryGetValue(address, out var item) && !IsReused(address, item)
                ? item.ClassName
                : tree.Repository.IteratorWrappers.TryGetValue(address, out var wrapper) && wrapper.From <= SnapshotPosition
                    ? wrapper.ClassName
                    : tree.Repository.GetClass(address, SnapshotPosition);

            ClassesByAddress[address] = className;
        }

        return className;
    }

    private string? GetStaticClass(ulong address, string target)
        => GetBlock(address) < 0 && tree.Repository.GetStaticClass(address) is { } className && Layout.IsClass(className, target)
            ? className
            : null;

    private bool IsReused(ulong address, TraceTreeObject item)
        => GetBlock(address) is >= 0 and var block && tree.Store.Blocks[block].FromPosition > item.FromPosition;

    private ulong ReadPointer(ulong address)
        => Memory.TryRead(address, out ulong value) && value is >= MinimumAddress and <= MaximumAddress ? value : 0;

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

    private protected sealed record Edge(long Parent, long Child, int Order)
    {
        public int Index { get; init; } = -1;

        public string? Field { get; init; }

        public int Offset { get; init; } = -1;
    }

    private protected sealed class Item(long key,
                                        TraceTreeNodeType type,
                                        string name,
                                        string objectClass,
                                        ulong address,
                                        TracePosition fromPosition,
                                        TraceTreeObject? item)
    {
        public long Key { get; } = key;

        public TraceTreeNodeType Type { get; set; } = type;

        public bool IsExpression { get; } = type == TraceTreeNodeType.CompiledExpression;

        public string Name { get; } = name;

        public string ObjectClass { get; } = objectClass;

        public ulong Address { get; } = address;

        public TracePosition FromPosition { get; } = fromPosition;

        public TraceTreeObject? Object { get; } = item;

        public int? Level { get; init; }

        public Item? Owner { get; init; }

        public string LayoutClass { get; init; } = objectClass;

        public string ObjectPath
        {
            get => field ?? LayoutClass;
            init;
        }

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

        public Dictionary<long, string> LinkTargetFields { get; } = [];

        public Dictionary<long, List<int>> LinkIndexes { get; } = [];

        public Dictionary<long, List<long>> LinkMembers { get; } = [];

        public Dictionary<(string Field, int Index), string> LinkRoles { get; } = [];

        public List<string> EmptyFields { get; } = [];

        public List<TraceTreeProperty> AddressFields { get; } = [];

        public HashSet<string> ObjectFields { get; } = [];

        public List<string> UnusedFields { get; } = [];

        public Dictionary<string, string> LinkValues { get; } = [];

        public string? ReferenceField { get; set; }

        public int ReferenceIndex { get; set; } = -1;

        public ulong DirectValues { get; set; }

        public ulong NamingAddress { get; set; }

        public ulong? PageAddress { get; init; }

        public bool IsNested { get; set; }

        public bool IsEmpty { get; init; }

        public List<(TracePosition Position, ulong Address)> RunAddresses { get; init; } = [];

        public bool IsCurrent { get; set; }

        public bool IsOutput { get; set; }

        public TraceTreeProperty? CurrentProperty { get; set; }

        public string? CurrentList { get; set; }

        public int CurrentIndex { get; set; } = -1;

        public TraceTreeProperty? ReadProperty { get; set; }

        public TraceTreeProperty? ValueProperty { get; set; }

        public TraceTreeProperty? ProbeProperty { get; set; }

        public long? Written { get; set; }

        public TraceTreeWatch? Watch { get; init; }

        public TraceTreeCall? Call { get; init; }

        public Dictionary<long, string> FillLabels { get; } = [];

        public HashSet<long> PendingFills { get; } = [];

        public ExpressionStackDepth? Depth { get; set; }

        public string? Role { get; set; }
    }}
