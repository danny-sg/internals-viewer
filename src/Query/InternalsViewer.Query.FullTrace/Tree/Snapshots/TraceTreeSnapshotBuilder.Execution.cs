using System.Globalization;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Locators.Values;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal abstract partial class TraceTreeSnapshotBuilder
{
    internal sealed class ExecutionBuilder(TraceTree tree,
                                           TracePosition snapshotPosition,
                                           int root,
                                           TraceTreeFields fields,
                                           MemoryHistoryLabelResolver labels,
                                           TraceTreeRunMap runMap,
                                           TracePosition? flowsAfter = null,
                                           TraceTreeRunMap? survey = null,
                                           TracePosition? playhead = null,
                                           MemoryHistoryImageCache? images = null,
                                           MemoryHistoryImageCache? frameImages = null)
        : TraceTreeSnapshotBuilder(tree, snapshotPosition, root, fields, labels, images, frameImages)
    {
        private const string StackSlotName = "Evaluation Stack Slot";

        private const string RecordName = "Record";

        private const string ProbeName = "Probe";

        private protected override bool IsWalk => true;

        private protected override TraceTreeRunMap RunMap { get; } = runMap;

        private protected override TraceTreeRunMap? SurveyMap => survey;

        private HashSet<long> TimedNodes { get; } = [];

        private HashSet<long> FillTargets { get; } = [];

        private HashSet<long> RunNodes { get; } = [];

        private Dictionary<long, List<long>> InsertedColumns { get; } = [];

        private Queue<(TracePosition Position, Action Add)> Releases { get; } = new();

        private HashSet<ulong> LiveAddresses { get; set; } = [];

        public void Survey()
        {
            var snapshot = Build();

            foreach (var item in Items.Values.Where(i => i.Address != 0))
            {
                SurveyMap!.Classes.TryAdd(item.Key, item.LayoutClass);
            }

            SurveyMap!.Add(snapshot.Nodes);
        }

        private protected override void BuildTree()
        {
            AddRoots();

            AddPending();

            AddReleased();

            Link();

            AttachBoundValues();

            AddPending();

            AddReleased();

            Link();

            BindRunValues();

            LinkReferences();

            ReadSlotValues();

            ReadCachedValues();

            ReadRowRecords();

            ReadProbes();

            MarkOutputs();

            NameFromOwners();

            ValueFromReferences();

            ReadCurrentIndexes();

            ResolveValues();

            FoldValueSources();

            DetachNodes();

            ArrangeRoots();

            LinkPointers();

            EmbedNodes();

            DropCopiedEmpties();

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

            LinkSortEntries();

            ValueFromPaths();

            MarkHolders();

            MarkUnusedProperties();

            HideFields();

            MarkUncreated();

            MarkIdle();

            MarkFlows();
        }

        private protected override bool IsHeldElsewhere(ulong address) => LiveAddresses.Contains(address);

        private protected override bool TryAddReleasedSlot(ulong slot, Action add)
        {
            if (Tree.GetReleasePosition(Root, slot, SnapshotPosition) is not { } released)
            {
                return false;
            }

            Releases.Enqueue((released.Previous, add));

            return true;
        }

        private protected override bool TryAddReleasedLocal(ulong owner, string field, Action add)
        {
            if (Tree.GetLocalRelease(Root, owner, field, SnapshotPosition) is not { } released)
            {
                return false;
            }

            Releases.Enqueue((released.Previous, add));

            return true;
        }

        private protected override bool TryAddReleasedCall(Item item,
                                                           ulong address,
                                                           string className,
                                                           string function,
                                                           MemoryField field,
                                                           int order)
        {
            if (address == 0 || Tree.GetCallRelease(Root, address, function, SnapshotPosition) is not { } released)
            {
                return false;
            }

            Releases.Enqueue((released, GetAddCall(item, address, className, function, field, order)));

            return true;
        }

        private protected override TraceTreeCall? GetEmptyCall(Item owner, string function, ulong ownerAddress)
            => GetRunCalls(owner, function, ownerAddress).FirstOrDefault();

        private protected override List<ulong> GetFrameOwners(Item owner)
        {
            var addresses = owner.RunAddresses.Select(a => a.Address).ToHashSet();

            if (owner.Address != 0)
            {
                addresses.Add(owner.Address);
            }

            if (owner.Edge is { Field: { } name }
                && Items.TryGetValue(owner.Parent, out var holder)
                && GetLinkFields(holder.LayoutClass).Find(f => f.Name == name) is { Target: not null, Structure: null } holderField)
            {
                addresses.UnionWith(GetRunAddresses(holder, holderField, holder.Address).Select(a => a.Address));
            }

            return [.. addresses];
        }

        private protected override bool TryAddFreedBlock(ulong slot, ulong address, Action add)
        {
            if ((GetStackEnd(slot, address) ?? Tree.GetFreePosition(Root, address, SnapshotPosition)) is not { } freed)
            {
                return false;
            }

            Releases.Enqueue((freed.Previous, add));

            return true;
        }

        private protected override TracePosition? GetFreePosition(int block) => Tree.GetFreePosition(Root, block, SnapshotPosition);

        private protected override bool HoldsOtherObject(ulong slot, ulong originSlot)
            => Tree.HoldsOtherObject(Root, slot, originSlot, SnapshotPosition);

        private protected override void AddListPositions(ulong head, int nextOffset)
        {
            if (SurveyMap is { } survey)
            {
                survey.ListPositions.UnionWith(Tree.GetLongestListPositions(Root, head, nextOffset, SnapshotPosition));
            }
        }

        private protected override string? GetEmptyPointerClass(Item item, MemoryField field, ulong address)
            => GetRunClass(GetRunAddresses(item, field, address), null)
               ?? RunMap.Classes.GetValueOrDefault(GetFieldKey(item.Key, field, -1));

        private protected override bool IsUnusedInRun(Item owner, MemoryField field, ulong ownerAddress)
        {
            if (field.IsText
                || Fields.IsShown(owner.ObjectPath, owner.LayoutClass, field.Name)
                || Definition.GetProperties(GetRuleClasses(owner.LayoutClass)).Contains(field.Name))
            {
                return false;
            }

            if (Tree.GetCallFunction(owner.LayoutClass, field.Name) is { } function)
            {
                return GetRunCalls(owner, function, ownerAddress).Count == 0;
            }

            if (field.IsArray || field.IsObjectArray)
            {
                return !Tree.Repository.IteratorWrappers.ContainsKey(ownerAddress)
                       && GetRunAddresses(owner, field, ownerAddress).Count == 0;
            }

            var path = GetObjectPath(owner, field.Name);

            var objects = GetRunObjects(owner, field, ownerAddress);

            return objects.Count > 0 && objects.TrueForAll(o => !IsUsedObject(path, o.ClassName, o.Address, o.Position, 0));
        }

        private protected override bool IsEmptyNode(Item owner, IReadOnlyList<string> classes, MemoryField field)
            => field is { IsArray: false, IsObjectArray: false, IsText: false }
               && !Definition.IsLinkOnly(classes, field.Name)
               && !RunMap.CopySlots.ContainsKey((owner.Key, field.Name, -1));

        private protected override void AddEmpty(Item owner, MemoryField field, ulong ownerAddress, int depth, int order)
        {
            var key = GetFieldKey(owner.Key, field, -1);

            if (Items.ContainsKey(key) || depth >= Definition.LinkDepth)
            {
                return;
            }

            var addresses = GetRunAddresses(owner, field, ownerAddress);

            if (addresses.Count == 0 && !RunMap.Classes.ContainsKey(key))
            {
                owner.UnusedFields.Add(field.Name);

                if (Fields.IsShown(owner.ObjectPath, owner.LayoutClass, field.Name))
                {
                    owner.EmptyFields.Add(field.Name);
                }

                return;
            }

            var className = GetRunClass(addresses, field.Target) ?? RunMap.Classes.GetValueOrDefault(key) ?? field.Target!;

            if (GetOwners(owner).Any(o => o.LayoutClass == className))
            {
                owner.EmptyFields.Add(field.Name);

                return;
            }

            var classes = GetRuleClasses(className);

            var isHiddenType = Definition.IsHiddenType(RootStage, className);

            if (((Definition.IsHidden(RootStage, classes) || isHiddenType)
                 && !Fields.IsShown(owner.ObjectPath, owner.LayoutClass, field.Name))
                || Definition.GetWriterClass(classes) is not null)
            {
                return;
            }

            var nodeType = Definition.GetNodeType(className) is { } found
                           and not (TraceTreeNodeType.Memo or TraceTreeNodeType.Group)
                           && !isHiddenType
                ? found
                : (TraceTreeNodeType?)null;

            var isFieldEmbedded = IsEmbedded(owner.LayoutClass, field.Name, className);

            var isNested = IsNested(className);

            var isEmbedded = (IsEmbedded(className) || isFieldEmbedded || isNested) && !IsReferenceField(owner.LayoutClass, field.Name);

            var type = nodeType ?? (isEmbedded ? TraceTreeNodeType.EmbeddedObject : TraceTreeNodeType.LinkedObject);

            Items[key] = new Item(key, type, className, className, 0, TracePosition.Unknown, null)
            {
                Level = nodeType is { } level ? Definition.GetLevel(level) : owner.Level,
                Owner = owner,
                LayoutClass = className,
                IsNested = isEmbedded && nodeType is null,
                ObjectPath = GetObjectPath(owner, field.Name),
                RunAddresses = addresses,
                IsEmpty = true
            };

            Edges.Add(new Edge(owner.Key, key, order + field.Offset * MaximumElements) { Field = field.Name, Offset = field.Offset });

            AddEmptyLinks(Items[key], className, depth + 1);
        }

        private protected override void AddTaken(Item instruction, Item?[] instructions, ExpressionStackDepth[] depths, int index)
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

        private protected override void LinkWrittenColumns(List<(Item Item, Item Owner, ulong HoBt, ulong Ordinal)> columns)
        {
            var operands = Items.Values.Where(i => i.Taken.Count > 0)
                                       .SelectMany(i => Items.Values.Where(o => o.Parent == i.Key)
                                                                    .Select(o => (Operand: o.Key, Instruction: i)))
                                       .ToLookup(o => o.Operand, o => o.Instruction);

            foreach (var column in columns)
            {
                LinkWrittenColumn(column.Item, operands);
            }
        }

        private void AddReleased()
        {
            LiveAddresses = [.. Items.Values.Where(i => i.Address != 0 && !Released.ContainsKey(i.Key)).Select(i => i.Address)];

            while (Releases.TryDequeue(out var release))
            {
                InFrame(release.Position, release.Add);

                AddPending();
            }
        }

        private long GetIdleRoot(Item item)
        {
            while (Items.TryGetValue(item.Parent, out var parent) && !IsLive(parent))
            {
                item = parent;
            }

            return item.Key;
        }

        private void AddRoots()
        {
            foreach (var start in Tree.GetStarts(Root))
            {
                Pending.Enqueue((start.Address, start.Type, start.ClassName));
            }
        }

        private void ArrangeRoots()
        {
            var starts = Tree.GetStarts(Root).Select(s => (long)s.Address).ToHashSet();

            var statement = Tree.GetStarts(Root).Find(s => s.Type == Definition.GetStart(RootStage)) is { } found
                ? (long)found.Address
                : NoParent;

            foreach (var item in Items.Values.Where(i => i.Parent == NoParent && !Detached.Contains(i.Key)).ToList())
            {
                if (!starts.Contains(item.Key))
                {
                    RemoveTree(item);
                }
                else if (statement != NoParent && item.Key != statement)
                {
                    item.Parent = statement;
                }
            }
        }

        private List<(TracePosition Position, ulong Address)> GetRunAddresses(Item owner, MemoryField field, ulong ownerAddress)
            => [.. (IsLocal(GetRuleClasses(owner.LayoutClass), field)
                        ? GetLocalRunAddresses(owner, field, ownerAddress)
                        : ownerAddress != 0
                            ? Tree.GetRunAddresses(Root, ownerAddress + (ulong)field.Offset, SnapshotPosition)
                            : owner.RunAddresses.SelectMany(a => Tree.GetRunAddresses(Root, a.Address + (ulong)field.Offset, a.Position)))
                   .Where(a => a.Address is >= MinimumAddress and <= MaximumAddress)
                   .DistinctBy(a => a.Address)];

        private List<TraceTreeCall> GetRunCalls(Item owner, string function, ulong ownerAddress)
        {
            List<TraceTreeCall> calls = [.. (ownerAddress != 0 ? [ownerAddress] : owner.RunAddresses.Select(a => a.Address).Distinct())
                                            .SelectMany(a => Tree.GetRunCalls(Root, a, function))
                                            .OrderBy(c => c.From.Position)];

            if (SurveyMap is { } survey)
            {
                survey.CallPositions.UnionWith(calls.SelectMany(c => new[] { c.From.Position, c.To.Position }));
            }

            return calls;
        }

        private IEnumerable<(TracePosition Position, ulong Address)> GetLocalRunAddresses(Item owner, MemoryField field, ulong ownerAddress)
            => ownerAddress != 0
                ? Tree.GetLocalRunAddresses(Root, ownerAddress, field.Name)
                : owner.RunAddresses.SelectMany(a => Tree.GetLocalRunAddresses(Root, a.Address, field.Name));

        private string? GetRunClass(List<(TracePosition Position, ulong Address)> addresses, string? target)
            => addresses.Select(a => Tree.Repository.GetClass(a.Address, a.Position))
                        .FirstOrDefault(c => c is not null && (target is null ? Layout.HasFields(c) : Layout.IsClass(c, target)));

        private List<(TracePosition Position, ulong Address, string ClassName)> GetRunObjects(Item owner,
                                                                                             MemoryField field,
                                                                                             ulong ownerAddress)
        {
            if (field.Structure is { } structure)
            {
                if ((field.Target ?? structure) is not { } target || !Layout.HasFields(target))
                {
                    return [];
                }

                return ownerAddress != 0
                    ? [(SnapshotPosition, ownerAddress + (ulong)field.Offset, target)]
                    : [.. owner.RunAddresses.Select(a => (a.Position, a.Address + (ulong)field.Offset, target))];
            }

            if (!field.IsPointer || field.IsFunction || field.IsLiteral)
            {
                return [];
            }

            var objects = new List<(TracePosition Position, ulong Address, string ClassName)>();

            foreach (var (position, address) in GetRunAddresses(owner, field, ownerAddress))
            {
                if (GetRunObject(address, position, field.Target) is not (var start, { } className))
                {
                    return [];
                }

                objects.Add((position, start, className));
            }

            return objects;
        }

        private (ulong Address, string? ClassName) GetRunObject(ulong address, TracePosition position, string? target)
            => Tree.GetRunObject(address,
                                 position,
                                 target,
                                 Known.ContainsKey(address),
                                 k => FindRunObject(k.Address, k.Position, k.Target, k.IsKnown));

        private (ulong Address, string? ClassName) FindRunObject(ulong address, TracePosition position, string? target, bool isKnown)
        {
            var memory = Tree.Repository.At(position);

            string? ReadVtableClass(ulong slot)
                => memory.TryRead(slot, out ulong vtable) && vtable != 0 ? Tree.GetVtableClass(vtable) : null;

            if (ReadVtableClass(address) is { } vtableClass && ReadVtableClass(address - PointerSize) == vtableClass)
            {
                var first = address - PointerSize;

                for (var index = 0; index < MaximumInterfaces && ReadVtableClass(first - PointerSize) == vtableClass; index++)
                {
                    first -= PointerSize;
                }

                return (first, Tree.Repository.GetClass(first, position) ?? vtableClass);
            }

            if (target is not null
                && !isKnown
                && Tree.Store.GetBlock(address, position) is >= 0 and var block
                && Tree.Store.Blocks[block].Address is var start
                && start < address
                && Tree.Repository.GetClass(start, position) is { } startClass
                && Layout.IsClass(startClass, target))
            {
                return (start, startClass);
            }

            return (address, Tree.Repository.GetClass(address, position) ?? target);
        }

        private bool IsUsedObject(string path, string className, ulong address, TracePosition position, int depth)
        {
            if (depth >= Definition.LinkDepth || Definition.GetNodeType(className) is not null)
            {
                return true;
            }

            return Tree.TryGetUsedInRun(Root, Fields, path, className, address, out var isUsed)
                ? isUsed
                : Tree.SetUsedInRun(Root, Fields, path, className, address, FindUse(path, className, address, position, depth));
        }

        private bool FindUse(string path, string className, ulong address, TracePosition position, int depth)
        {
            var record = Definition.GetRecord(GetRuleClasses(className))?.Field;

            var candidates = GetFields(className).Where(f => !f.IsText && (f.Name == record || IsSelected(path, className, f.Name)))
                                                 .ToList();

            return candidates.Count == 0
                   || candidates.Exists(f => Fields.IsShown(path, className, f.Name))
                   || candidates.Exists(f => IsUsedField(path, f, address, position, depth));
        }

        private bool IsUsedField(string path, MemoryField field, ulong address, TracePosition position, int depth)
        {
            var slot = address + (ulong)field.Offset;

            var fieldPath = Tree.GetObjectPath(path, field.Name);

            if (field.Structure is { } structure && (field.Target ?? structure) is var target && Layout.HasFields(target))
            {
                return IsUsedObject(fieldPath, target, slot, position, depth + 1);
            }

            if (field is { Target: { } pointed, IsArray: false, IsObjectArray: false })
            {
                return Tree.GetRunAddresses(Root, slot, position)
                           .Exists(a => a.Address is >= MinimumAddress and <= MaximumAddress
                                        && GetRunObject(a.Address, a.Position, pointed) is var (start, className)
                                        && IsUsedObject(fieldPath, className ?? pointed, start, a.Position, depth + 1));
            }

            return Tree.HasRunValue(Root, slot, field, position);
        }

        private void MarkUnusedProperties()
        {
            foreach (var item in Items.Values)
            {
                foreach (var name in Definition.GetProperties(GetRuleClasses(item.LayoutClass)))
                {
                    if (!Fields.IsShown(item.ObjectPath, item.LayoutClass, name) && IsUnusedProperty(item, name))
                    {
                        item.UnusedFields.Add(name);
                    }
                }
            }
        }

        private bool IsUnusedProperty(Item item, string name)
        {
            if (FindField(item.LayoutClass, name) is not { IsArray: false, IsObjectArray: false, IsPointerArray: false } field)
            {
                return false;
            }

            return item.Address != 0
                ? !HasRunValue(item.Address + (ulong)field.Offset, field, Released.GetValueOrDefault(item.Key, SnapshotPosition))
                : item.RunAddresses.Count > 0
                  && !item.RunAddresses.Exists(a => HasRunValue(a.Address + (ulong)field.Offset, field, a.Position));
        }

        private bool HasRunValue(ulong slot, MemoryField field, TracePosition at)
        {
            if (field.Structure is not { } structure)
            {
                return Tree.HasRunValue(Root, slot, field, at);
            }

            return Definition.GetCachedValue(GetRuleClasses(structure)) is not { } rule
                   || Tree.HasRunValue(Root, slot, field.Length, at, m => ReadCachedValue(m, slot, structure, rule) is { Length: > 0 });
        }

        private void AddEmptyLinks(Item item, string className, int depth)
        {
            var classes = GetRuleClasses(className);

            foreach (var field in GetLinkFields(className))
            {
                var target = field.Target ?? GetPointerClass(item, className, classes, field, 0, 0);

                if (target is null
                    || !IsSelected(item, className, field.Name)
                    || (Definition.IsSkipped(RootStage, classes, field.Name) && !Fields.IsShown(item.ObjectPath, className, field.Name)))
                {
                    continue;
                }

                if (field.Target is null)
                {
                    item.ObjectFields.Add(field.Name);
                }

                if (Tree.GetCallFunction(className, field.Name) is { } function)
                {
                    AddCall(item, 0, className, function, field, 0);

                    continue;
                }

                if (IsUnusedInRun(item, field.Target is null ? field with { Target = target } : field, 0))
                {
                    item.UnusedFields.Add(field.Name);

                    continue;
                }

                if (IsEmptyNode(item, classes, field))
                {
                    AddEmpty(item, field.Target is null ? field with { Target = target } : field, 0, depth, 0);
                }
                else
                {
                    item.EmptyFields.Add(field.Name);
                }
            }
        }

        private void ReadSlotValues()
        {
            foreach (var (item, field, pointer, _) in PointerLinks)
            {
                if (Slots.TryGetValue(pointer, out var slot) && slot.Value is { } value)
                {
                    if (item.Value is null)
                    {
                        item.Value = value;

                        item.IsData = true;
                    }

                    item.LinkValues.TryAdd(field, value);

                    item.Sources.Add(slot.Key);
                }
            }
        }

        private void DropCopiedEmpties()
        {
            var addresses = Items.Values.Where(i => i is { IsEmpty: false, Address: not 0 }).Select(i => i.Address).ToHashSet();

            var copies = Items.Values.Where(i => i is { IsEmpty: true, RunAddresses.Count: > 0 }
                                                 && i.RunAddresses.TrueForAll(a => addresses.Contains(a.Address)))
                                     .ToList();

            foreach (var copy in copies)
            {
                if (Items.TryGetValue(copy.Parent, out var owner) && copy.Edge?.Field is { } field)
                {
                    if (Fields.IsShown(owner.ObjectPath, owner.LayoutClass, field))
                    {
                        owner.EmptyFields.Add(field);
                    }
                    else
                    {
                        owner.UnusedFields.Add(field);
                    }
                }

                RemoveTree(copy);
            }
        }

        private void LinkFills()
        {
            var latest = new Dictionary<long, (ulong Source, TracePosition Position, Item? Node, string? Label)>();

            var found = new Dictionary<(ulong Pointer, long Except), Item?>();

            var end = Tree.Stages[Root].Span.To.Position;

            var done = new HashSet<(long Node, long Filled)>();

            var hidden = new Dictionary<long, bool>();

            var members = Items.Values.Where(i => i.Type == TraceTreeNodeType.EmbeddedObject
                                                  && i.Address != 0
                                                  && GetOwnerNode(i) is { } owner
                                                  && owner.Address != i.Address)
                                      .DistinctBy(i => i.Address)
                                      .ToDictionary(i => i.Address);

            foreach (var (source, target, position, label) in Tree.Repository.Fills.Where(f => f.Position <= end))
            {
                var node = members.GetValueOrDefault(source) ?? Find(source, null);

                if (Find(target, node) is not { } filled)
                {
                    continue;
                }

                FillTargets.Add(filled.Key);

                var isLineShown = !IsFillLineHidden(filled);

                if (node is not null && isLineShown && !node.Fills.Contains(filled.Key))
                {
                    node.Fills.Add(filled.Key);
                }

                if (node is not null && isLineShown && label is not null)
                {
                    node.FillLabels[filled.Key] = label;
                }

                if (position > SnapshotPosition)
                {
                    node?.PendingFills.Add(filled.Key);

                    continue;
                }

                AddFlow(filled, position);

                if (node is not null)
                {
                    done.Add((node.Key, filled.Key));
                }

                latest[filled.Key] = (source, position, node, label);
            }

            foreach (var (node, filled) in done)
            {
                Items[node].PendingFills.Remove(filled);
            }

            foreach (var (key, (source, position, node, label)) in latest)
            {
                if (!ReadFillValues(Items[key], source, position) && node is not null)
                {
                    CopyElementValues(node, Items[key]);
                }

                if (node is not null && !IsPathNotTaken(label))
                {
                    Items[key].Sources.Add(node.Key);

                    foreach (var element in GetElements(Items[key]).Where(e => e.Sources.Count == 0))
                    {
                        element.Sources.Add(node.Key);
                    }
                }
            }

            bool IsFillLineHidden(Item filled)
            {
                if (!hidden.TryGetValue(filled.Key, out var isHidden))
                {
                    isHidden = filled.Edge?.Field is { } field
                               && Items.TryGetValue(filled.Parent, out var parent)
                               && Definition.IsFillLineHidden(GetRuleClasses(parent.LayoutClass), field);

                    hidden[filled.Key] = isHidden;
                }

                return isHidden;
            }

            Item? Find(ulong pointer, Item? except)
            {
                var key = (pointer, except?.Key ?? long.MinValue);

                if (!found.TryGetValue(key, out var node))
                {
                    node = FindNode(pointer, except);

                    found[key] = node;
                }

                return node;
            }
        }

        private void LinkWriters()
        {
            var children = GetChildren();

            var lastWrites = new OrderedDictionary<(ulong Writer, ulong Target), TracePosition>();

            AddLastWrites(lastWrites, Tree.Repository.Writers, SnapshotPosition);

            AddLastWrites(lastWrites, StageWrites.Writes);

            var sent = new List<(Item Sender, Item Written)>();

            foreach (var ((writer, target), position) in lastWrites)
            {
                if (FindNode(writer, null) is { } node && FindNode(target, node) is { } written)
                {
                    node.Written = written.Key;

                    AddFlow(written, position);

                    sent.Add((GetSender(node, children), written));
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

        private void AddFlow(Item item, TracePosition position)
        {
            TimedNodes.Add(item.Key);

            if (IsFlow(position))
            {
                UpdatedNodes.Add(item.Key);
            }
        }

        private bool IsFlow(TracePosition position) => flowsAfter is { } after && after < position && position <= SnapshotPosition;

        private void MarkUncreated()
        {
            if (playhead is not { } position || position >= SnapshotPosition)
            {
                return;
            }

            foreach (var item in Items.Values.Where(i => !IsCreated(i, position)))
            {
                Uncreated.Add(item.Key);
            }
        }

        private bool IsCreated(Item item, TracePosition position)
            => item.Address != 0 && Tree.Store.GetBlock(item.Address, SnapshotPosition) is >= 0 and var block
                ? Tree.Store.Blocks[block].FromPosition <= position
                : item.FromPosition.IsKnown && item.FromPosition <= position;

        private void MarkIdle()
        {
            foreach (var key in Released.Keys.Concat(Uncreated).Where(Items.ContainsKey))
            {
                IdleNodes.TryAdd(key, GetIdleRoot(Items[key]));
            }

            var children = GetChildren();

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

                item.ProbeProperty = item.ProbeProperty is { } probe ? probe with { Value = string.Empty } : null;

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

        private void MarkFlows()
        {
            var children = GetEdgeChildren();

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

            MarkStoredOperands(children);

            var produced = Items.Values.Where(i => !TimedNodes.Contains(i.Key)
                                                   && GetSources(i).Any(s => RunNodes.Contains(s) && UpdatedNodes.Contains(s)))
                                       .Select(i => i.Key)
                                       .ToList();

            UpdatedNodes.UnionWith(produced);
        }

        private void MarkStoredOperands(ILookup<long, Item> children)
        {
            foreach (var store in Items.Values.Where(i => i.IsOutput && UpdatedNodes.Contains(i.Key)).ToList())
            {
                foreach (var rule in Definition.GetReferences(GetRuleClasses(store.LayoutClass)))
                {
                    UpdatedNodes.UnionWith(children[store.Key].Where(c => c.Edge!.Field == rule.ArrayField).Select(c => c.Key));

                    UpdatedNodes.UnionWith(store.Links.Where(t => store.LinkFields.GetValueOrDefault(t) == rule.Field));
                }
            }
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

                var offset = (int)(address - Tree.Store.Blocks[block].Address);

                if (!Tree.Store.IsChanged(block, offset, field.Length))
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
            if (flowsAfter is not { } after || after >= SnapshotPosition)
            {
                return;
            }

            var current = ReadPointer(address, after);

            var remaining = instructions.Count;

            foreach (var write in Tree.Store.GetChanges(block, offset, length, after, true))
            {
                if (write.Position > SnapshotPosition)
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

            var memory = GetMemory(position);

            for (var index = 0; index < elements.Count; index++)
            {
                var slot = source + (ulong)(index * rule.Stride);

                var details = GetTypeDetails(elements[index], rule.DetailsField);

                if (Slots.TryGetValue(slot, out var buffered))
                {
                    elements[index].Sources.Add(buffered.Key);
                }

                if (TryReadNumber(elements[index].Address + (ulong)typeField.Offset, typeField.Length, out var type)
                    && ReadVariant(memory, slot, (byte)type, details.Precision, details.Scale) is { } value)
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
            var children = Items.Values.Where(i => i.Parent != NoParent && i.Edge?.Field is not null)
                                       .ToLookup(i => (i.Parent, i.Edge!.Field));

            foreach (var item in Items.Values.Where(i => i.Value is null))
            {
                if (Definition.GetValuePath(GetNodeClasses(item)) is { } path && FindSource(item, path, 0, children) is { } source)
                {
                    item.Value = source.Value;

                    item.IsData = source.IsData;

                    item.Sources.Add(source.Key);
                }
            }
        }

        private static Item? FindSource(Item item,
                                        IReadOnlyList<string> path,
                                        int step,
                                        ILookup<(long Parent, string? Field), Item> children)
            => step == path.Count
                ? item.Value is null ? null : item
                : children[(item.Key, path[step])].OrderBy(c => c.Edge!.Index)
                                                  .Select(c => FindSource(c, path, step + 1, children))
                                                  .FirstOrDefault(v => v is not null);

        private void LinkWrittenSources()
        {
            var children = GetChildren();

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

                    if (taken?.Value is { } value && !FillTargets.Contains(written.Key))
                    {
                        elements[index].Value = value;

                        elements[index].IsData = taken.IsData;

                        elements[index].IsHeld = taken.IsData;
                    }
                }
            }
        }

        private void ReadRecords()
        {
            var code = Layout.CodeInstruction;

            var children = GetEdgeChildren();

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

                    if ((label is null && !isLoaded)
                        || FindPushed(executor.Address, next, instruction.Depth!.Value.Before) is not { } pushed)
                    {
                        continue;
                    }

                    if (label is not null && ReadRecord(pushed.Memory, pushed.Variant, pushed.Position) is { } record)
                    {
                        value.ReadProperty = new TraceTreeProperty(label, record, IsId: true)
                        {
                            ValueType = TraceTreeValueType.Record
                        };
                    }

                    if (isLoaded
                        && ReadLoadedValue(pushed.Memory, pushed.Variant, GetOperandType(program.Address, instruction)) is { } loaded)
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
            var children = GetEdgeChildren();

            foreach (var executor in Items.Values.Where(i => i.Address != 0).ToList())
            {
                if (Definition.GetEvaluationStack(GetRuleClasses(executor.LayoutClass)) is not { } rule
                    || !Fields.IsShown(executor.ObjectPath, executor.LayoutClass, rule.StackField)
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
                    var address = stack == 0 ? 0 : stack + (ulong)(slot * Layout.RowBuffer.EntryField.Length);

                    var variant = slot < live ? address : 0;

                    var producer = variant != 0 && current >= 0 && GetProducer(depths, current, slot) is { } index
                        ? instructions[index]
                        : null;

                    AddStackSlot(executor, field, slot, address, variant, program, producer);
                }
            }
        }

        private Item?[] GetInstructions(IEnumerable<Item> children)
        {
            var found = children.Where(c => c is { Address: not 0, Edge.Index: >= 0 }
                                            && Layout.IsClass(c.LayoutClass, Layout.CodeInstruction.Name))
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

        private void AddStackSlot(Item executor,
                                  MemoryField field,
                                  int slot,
                                  ulong address,
                                  ulong variant,
                                  Item program,
                                  Item? producer)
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

            var item = new Item(key,
                                TraceTreeNodeType.EmbeddedObject,
                                GetStatusText(locator),
                                StackSlotName,
                                0,
                                TracePosition.Unknown,
                                null)
            {
                Level = executor.Level,
                Owner = executor,
                Parent = executor.Key,
                Edge = edge,
                Value = value,
                ValueType = type?.ToString(),
                IsData = value is not null,
                IsHeld = locator is { Length: 0 },
                Watch = GetWatch(address, Layout.RowBuffer.EntryField.Length)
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
            var own = Memory.TryRead(variant, Layout.RowBuffer.TypeField, out byte found) ? found : (byte)0;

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
                var page = Tree.Store.Blocks[block].Address;

                foreach (var ((_, workfilePage), key) in WorkfilePages)
                {
                    if (workfilePage == page && Items.TryGetValue(key, out var found))
                    {
                        return found;
                    }
                }
            }

            return FindNode(pointer, null);
        }

        private Item? GetOperand(ILookup<long, Item> children, Item instruction, string field)
            => children[instruction.Key].FirstOrDefault(c => c.Edge!.Field == field)
               ?? instruction.Links.Where(t => instruction.LinkFields.GetValueOrDefault(t) == field)
                                   .Select(t => Items.GetValueOrDefault(t))
                                   .FirstOrDefault(i => i is not null);

        private string? ReadRecord(MemoryHistoryReader memory, ulong variant, TracePosition position)
            => VariantLocator.Read(memory, -1, variant) is { } locator
               && new VariantLocator(locator) is { Status: VariantStatus.Value, Value: > 0 } pushed
                ? Tree.Repository.GetRecordText(pushed.Value, position)
                : null;

        private SqlTypeInfo? GetOperandType(ulong program, Item instruction)
            => Memory.TryRead(instruction.Address, Layout.CodeInstruction.FirstParameterField, out int index)
               && ReadElement(ReadPointer(program + (ulong)Layout.Expression.OperandsField.Offset), index) is > 0 and var operand
                ? GetReferenceType(operand)
                : null;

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
                    : Items.Values.FirstOrDefault(i => i.Address == pointer && i.Type == TraceTreeNodeType.EmbeddedObject);

                if (current is null)
                {
                    item.CurrentProperty = new TraceTreeProperty(name, string.Empty);

                    continue;
                }

                current.IsCurrent = true;

                item.CurrentProperty = new TraceTreeProperty(name, (current.Edge?.Index ?? -1).ToString(CultureInfo.InvariantCulture));
            }
        }

        private void ReadCurrentIndexes()
        {
            var children = Items.Values.Where(i => i.Edge is not null).ToLookup(i => i.Parent);

            foreach (var item in Items.Values.Where(i => i.Address != 0).ToList())
            {
                var classes = GetRuleClasses(item.LayoutClass);

                if (Definition.GetCurrentRule(classes) is not { List: not null } rule
                    || FindField(item.LayoutClass, rule.Field) is not { } field
                    || GetListOwner(item, rule.ListPath, children) is not { } owner)
                {
                    continue;
                }

                var list = rule.ListPath[^1];

                owner.CurrentList = list;

                var isProperty = Definition.GetProperties(classes).Contains(rule.Field);

                var address = field.IsPointer ? ReadPointer(item.Address + (ulong)field.Offset) : item.Address + (ulong)field.Offset;

                if (address == 0 || !Memory.TryRead(address, out int number))
                {
                    item.CurrentProperty = isProperty ? null : new TraceTreeProperty(rule.Field, string.Empty);

                    continue;
                }

                owner.CurrentIndex = rule.StartField is { } startField
                    ? GetCoveringIndex(children[owner.Key].Where(c => c.Edge!.Field == list), startField, number)
                    : number;

                item.CurrentProperty = isProperty
                    ? null
                    : new TraceTreeProperty(rule.Field, number.ToString(CultureInfo.InvariantCulture))
                    {
                        Watch = GetWatch(address, sizeof(int))
                    };

                if (field.IsPointer)
                {
                    FieldLinks.Add((item, rule.Field, address));
                }
            }
        }

        private Item? GetListOwner(Item item, string[] path, ILookup<long, Item> children)
        {
            if (path.Length == 1)
            {
                return item;
            }

            var (address, _) = FollowPath(item.Address, item.LayoutClass, path[..^1]);

            return address == 0
                ? null
                : Items.Values.FirstOrDefault(i => i.Address == address && children[i.Key].Any(c => c.Edge!.Field == path[^1]));
        }

        private int GetCoveringIndex(IEnumerable<Item> elements, string startField, int number)
            => elements.Where(e => e.Edge!.Index >= 0)
                       .Select(e => (e.Edge!.Index, Start: ReadStart(e, startField)))
                       .Where(e => e.Start >= 0 && e.Start <= number)
                       .OrderBy(e => e.Start)
                       .ThenBy(e => e.Index)
                       .Select(e => e.Index)
                       .DefaultIfEmpty(-1)
                       .Last();

        private int ReadStart(Item element, string startField)
            => FindField(element.LayoutClass, startField) is { } field
               && Memory.TryRead(element.Address, field, out int start)
                ? start
                : -1;

        private void NestWrapped()
        {
            foreach (var item in Items.Values.Where(i => i.Edge?.Field is not null && Items.ContainsKey(i.Parent)).ToList())
            {
                var parent = Items[item.Parent];

                if (Definition.GetNest(GetRuleClasses(parent.LayoutClass), item.Edge!.Field!) is { } label)
                {
                    item.Type = TraceTreeNodeType.EmbeddedObject;

                    item.IsNested = true;

                    item.Edge = item.Edge with { Index = -1, Field = label };
                }
            }
        }

        private void DetachNodes()
        {
            var detached = Items.Values.Where(i => i.Parent != NoParent && Definition.IsDetached(GetRuleClasses(i.LayoutClass))).ToList();

            foreach (var item in detached)
            {
                if (Items.TryGetValue(item.Parent, out var parent) && !StageWrites.Targets.Contains(item.Address))
                {
                    AddLink(parent, item.Key, item.Edge?.Field);
                }

                item.Parent = NoParent;

                item.Edge = null;

                Detached.Add(item.Key);
            }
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

                var readAt = item.ReadAt ?? SnapshotPosition;

                if (!rows.TryGetValue((partition, readAt), out var row))
                {
                    row = TraceHashTableReader.GetCurrentRow(Tree.Store, partition, readAt);

                    rows[(partition, readAt)] = row;
                }

                if (row == 0
                    || GetBlock(row) is not (>= 0 and var block)
                    || !WorkfilePages.TryGetValue((partition, Tree.Store.Blocks[block].Address), out var key)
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

        private void MarkHolders()
        {
            foreach (var item in Items.Values.Where(i => i.IsData && Definition.IsHolder(GetRuleClasses(i.LayoutClass))))
            {
                item.IsHeld = true;
            }
        }

        private void ReadRowRecords()
        {
            foreach (var item in Items.Values.Where(i => i.Value is null))
            {
                if (Definition.GetRecord(GetRuleClasses(item.LayoutClass)) is not { } rule
                    || FindField(item.LayoutClass, rule.Field) is not { } field)
                {
                    continue;
                }

                item.ValueProperty ??= new TraceTreeProperty(rule.Name ?? RecordName, string.Empty, true, IsId: true)
                {
                    ValueType = TraceTreeValueType.Record
                };

                if (item.Address == 0)
                {
                    continue;
                }

                var watch = GetRecordWatch(item, rule, field);

                var readAt = Tree.GetRecordPosition(watch, SnapshotPosition);

                var memory = readAt == SnapshotPosition ? Memory : GetMemory(readAt);

                if (!memory.TryRead(item.Address, field, out ulong pointer)
                    || pointer is < MinimumAddress or > MaximumAddress)
                {
                    continue;
                }

                if (ReadRecord(item, rule, pointer, memory, readAt) is not { } record)
                {
                    MarkRecordPage(item, pointer);

                    continue;
                }

                item.Value = record;

                item.IsData = true;

                item.ValueProperty = new TraceTreeProperty(rule.Name ?? RecordName, record, true, IsId: true)
                {
                    ValueType = TraceTreeValueType.Record,
                    RecordWatch = watch
                };

                if (Items.TryGetValue(item.Parent, out var owner))
                {
                    AddRowSource(owner, item);

                    if (IsEmbeddedMember(item) && !CopyPointers.Exists(c => c.Pointer == item.Address))
                    {
                        if (!IsEmbeddedMember(owner) && Items.TryGetValue(owner.Parent, out var holder))
                        {
                            AddRowSource(holder, owner);
                        }

                        AddCopySources(owner);
                    }
                }

                AddCopySources(item);

                MarkRecordPage(item, pointer);
            }
        }

        private TraceTreeRecordWatch GetRecordWatch(Item item, TraceTreeDefinition.RecordRule rule, MemoryField field)
        {
            var slot = rule.SlotField is null ? null : FindField(item.LayoutClass, rule.SlotField);

            var owner = Items.TryGetValue(item.Parent, out var parent) ? parent.Address : 0;

            int[] blocks = [.. new[] { item.Address, owner }.Where(a => a != 0).Select(GetBlock).Where(b => b >= 0).Distinct()];

            return new TraceTreeRecordWatch(item.Address, GetBlock(item.Address), field, slot, blocks);
        }

        private void MarkRecordPage(Item item, ulong pointer)
        {
            if (!TryGetRecordPage(pointer, out var pageKey) || !Items.TryGetValue(pageKey, out var page))
            {
                return;
            }

            item.Sources.Add(pageKey);

            page.IsCurrent = true;

            page.IsHeld = true;
        }

        private void ReadProbes()
        {
            foreach (var item in Items.Values)
            {
                if (Definition.GetProbe(GetRuleClasses(item.LayoutClass)) is not { } rule)
                {
                    continue;
                }

                var owners = GetFrameOwners(item);

                if (!owners.Exists(o => Array.Exists(Tree.GetProbes(o, item.LayoutClass), p => p.Row is not null)))
                {
                    continue;
                }

                var probe = item.Address == 0 ? null : Tree.GetProbe(item.Address, item.LayoutClass, SnapshotPosition);

                var text = probe is null ? string.Empty : RowIdentifierText.GetText(probe);

                var name = rule.Name ?? ProbeName;

                item.ProbeProperty = new TraceTreeProperty(name, text, IsId: true)
                {
                    ValueType = TraceTreeValueType.Record,
                    FrameWatch = owners.Count == 0 ? null : new TraceTreeFrameWatch(name, owners) { ProbeClass = item.LayoutClass }
                };
            }
        }

        private void AddCopySources(Item row)
        {
            foreach (var (holder, _) in CopyPointers.Where(c => c.Pointer == row.Address))
            {
                AddRowSource(holder, row);
            }
        }

        private void AddRowSource(Item holder, Item row)
        {
            holder.Sources.Add(row.Key);

            RowHolders.Add(holder.Key);
        }

        private string? ReadRecord(Item item,
                                   TraceTreeDefinition.RecordRule rule,
                                   ulong pointer,
                                   MemoryHistoryReader memory,
                                   TracePosition readAt)
        {
            if (rule.SlotField is null)
            {
                return Tree.Repository.GetRecordText(pointer, readAt);
            }

            return FindField(item.LayoutClass, rule.SlotField) is { } slotField
                   && memory.TryRead(item.Address, slotField, out int slot)
                ? Tree.Repository.GetBufferRecordText(pointer, slot, readAt)
                : null;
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
                    || !SortRecordPages.TryGetValue(Tree.Store.Blocks[block].Iterator, out var sort)
                    || !Items.ContainsKey(sort.Descriptor))
                {
                    continue;
                }

                List<long> columns = InsertedColumns.TryGetValue(item.Key, out var inserted) ? inserted : [item.Key];

                foreach (var page in sort.Pages.Select(p => Items.GetValueOrDefault(p)).OfType<Item>())
                {
                    page.Sources.AddRange(columns);

                    page.IsFed = true;
                }
            }
        }

        private void LinkSortEntries()
        {
            foreach (var (key, (field, entry)) in SortEntries)
            {
                if (!Items.TryGetValue(key, out var head)
                    || !Items.TryGetValue(head.Parent, out var descriptor)
                    || GetComparePage(entry) is not { } page
                    || !Items.TryGetValue(page.Key, out var comparePage))
                {
                    continue;
                }

                head.Sources.Add(comparePage.Key);

                AddLink(head, descriptor.Key, field.Name);

                if (field != Layout.SortDescriptor.CursorField)
                {
                    continue;
                }

                comparePage.IsCurrent = true;

                var recordField = Layout.SortEntry.RecordField;

                if (Memory.TryRead(entry, recordField, out ulong record)
                    && TryGetRecordPage(record, out var recordPage)
                    && Items.ContainsKey(recordPage))
                {
                    comparePage.Sources.Add(recordPage);

                    AddLink(comparePage, descriptor.Key, recordField.Name);
                }
            }
        }
    }
}
