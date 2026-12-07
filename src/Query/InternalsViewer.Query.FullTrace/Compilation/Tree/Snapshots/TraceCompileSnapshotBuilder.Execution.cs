using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

internal abstract partial class TraceCompileSnapshotBuilder
{
    internal sealed class ExecutionBuilder(TraceCompileTree tree,
                                           TracePosition at,
                                           int root,
                                           TraceCompileFields fields,
                                           MemoryHistoryLabelResolver labels,
                                           TracePosition? flowsAfter = null,
                                           TraceCompileRunMap? survey = null)
        : TraceCompileSnapshotBuilder(tree, at, root, fields, labels, flowsAfter, survey)
    {
        private protected override bool IsWalk => true;

        private protected override TraceCompileRunMap RunMap
            => field ??= SurveyMap is null ? Tree.GetRunMap(Root, Fields) : TraceCompileRunMap.Empty;

        public void Survey()
        {
            var snapshot = Build();

            foreach (var item in Items.Values.Where(i => i.Address != 0))
            {
                SurveyMap!.Classes.TryAdd(item.Key, item.LayoutClass);
            }

            SurveyMap!.Add(snapshot.Nodes);
        }

        private protected override List<(Item Value, ulong Reference)> AddRoots()
        {
            foreach (var start in Tree.GetStarts(Root))
            {
                Pending.Enqueue((start.Address, start.Type, start.ClassName));
            }

            return [];
        }

        private protected override void ArrangeRoots()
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

        private protected override string? GetEmptyPointerClass(Item item, MemoryField field, ulong address)
            => GetRunClass(GetRunAddresses(item, field, address), null)
               ?? RunMap.Classes.GetValueOrDefault(GetFieldKey(item.Key, field, -1));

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
                           and not (TraceCompileNodeType.Memo or TraceCompileNodeType.Group)
                           && !isHiddenType
                ? found
                : (TraceCompileNodeType?)null;

            var isFieldEmbedded = Definition.IsEmbedded(GetRuleClasses(owner.LayoutClass), field.Name);

            var isEmbedded = Definition.IsEmbedded(classes) || isFieldEmbedded;

            var type = nodeType ?? (isEmbedded ? TraceCompileNodeType.EmbeddedObject : TraceCompileNodeType.LinkedObject);

            Items[key] = new Item(key, type, className, className, 0, TracePosition.Unknown, null)
            {
                Level = nodeType is { } level ? Definition.GetLevel(level) : owner.Level,
                Owner = owner,
                LayoutClass = className,
                IsNested = isFieldEmbedded && nodeType is null,
                ObjectPath = GetObjectPath(owner, field.Name),
                RunAddresses = addresses,
                IsEmpty = true
            };

            Edges.Add(new Edge(owner.Key, key, order + field.Offset * MaximumElements) { Field = field.Name, Offset = field.Offset });

            AddEmptyLinks(Items[key], className, depth + 1);
        }

        private List<(TracePosition Position, ulong Address)> GetRunAddresses(Item owner, MemoryField field, ulong ownerAddress)
            => [.. (ownerAddress != 0
                        ? Tree.GetRunAddresses(Root, ownerAddress + (ulong)field.Offset, At)
                        : owner.RunAddresses.SelectMany(a => Tree.GetRunAddresses(Root, a.Address + (ulong)field.Offset, a.Position)))
                   .Where(a => a.Address is >= MinimumAddress and <= MaximumAddress)
                   .DistinctBy(a => a.Address)];

        private string? GetRunClass(List<(TracePosition Position, ulong Address)> addresses, string? target)
            => addresses.Select(a => Tree.GetClass(a.Address, a.Position))
                        .FirstOrDefault(c => c is not null && (target is null ? Layout.HasFields(c) : Layout.IsClass(c, target)));

        private void AddEmptyLinks(Item item, string className, int depth)
        {
            var classes = GetRuleClasses(className);

            foreach (var field in GetLinkFields(className))
            {
                var target = field.Target ?? GetPointerClass(item, className, classes, field, 0, 0);

                if (target is null
                    || !IsTicked(item, className, field.Name)
                    || (Definition.IsSkipped(RootStage, classes, field.Name) && !Fields.IsShown(item.ObjectPath, className, field.Name)))
                {
                    continue;
                }

                if (field.Target is null)
                {
                    item.ObjectFields.Add(field.Name);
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
    }
}
