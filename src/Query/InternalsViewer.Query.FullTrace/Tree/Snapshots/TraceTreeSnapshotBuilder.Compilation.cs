using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal abstract partial class TraceTreeSnapshotBuilder
{
    internal sealed class CompilationBuilder(TraceTree tree,
                                             TracePosition snapshotPosition,
                                             int root,
                                             TraceTreeFields fields,
                                             MemoryHistoryLabelResolver labels)
        : TraceTreeSnapshotBuilder(tree, snapshotPosition, root, fields, labels)
    {
        private const int GroupIdSize = sizeof(int);

        private const long TokensKey = -2;

        private protected override bool IsWalk => false;

        private HashSet<ulong> Replaced { get; } = [];

        private protected override void BuildTree()
        {
            var values = AddRoots();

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

            MarkOutputs();

            ValueFromReferences();

            ResolveValues();

            FoldValueSources();

            ArrangeRoots();

            LinkPointers();

            EmbedNodes();

            ShareDuplicates();

            LinkCopies();

            MapStack();

            NameColumns();

            LinkSameColumns();

            HideFields();
        }

        private List<(Item Value, ulong Reference)> AddRoots()
        {
            var live = Tree.Objects.Where(o => o.IsLive(SnapshotPosition) && Definition.IsShown(RootStage, o.Type)).ToList();

            foreach (var item in live.Where(o => o.Type is not (TraceTreeNodeType.Memo
                                                                 or TraceTreeNodeType.Group
                                                                 or TraceTreeNodeType.BoundValue)))
            {
                Pending.Enqueue((item.Address, item.Type, item.ClassName));
            }

            AddPending();

            if (Definition.IsShown(RootStage, TraceTreeNodeType.Memo))
            {
                AddMemo(live);
            }

            return AddValues(live.Where(o => o.Type == TraceTreeNodeType.BoundValue));
        }

        private void AddTokens()
        {
            if (Definition.GetTokensTitle(RootStage) is not { } title || Tree.Repository.GetCompilation().Tokens.Count == 0)
            {
                return;
            }

            var span = Tree.Stages[Root].Span;

            var text = Tree.Repository.GetCompilation().Text;

            var textNode = new Item(TokensKey, TraceTreeNodeType.LinkedObject, title, title, text?.Address ?? 0, span.From.Position, null)
            {
                IsToken = true
            };

            Items[textNode.Key] = textNode;

            var tokens = Tree.Repository.GetCompilation().Tokens.Where(t => t.Position <= SnapshotPosition).ToList();

            var rows = new List<Item>();

            for (var index = 0; index < tokens.Count; index++)
            {
                var token = tokens[index];

                var address = text is null ? 0 : text.Address + (ulong)token.Offset;

                var key = TokensKey - 1 - index;

                var row = new Item(key,
                                   TraceTreeNodeType.EmbeddedObject,
                                   token.TokenTypeName,
                                   token.TokenTypeName,
                                   address,
                                   token.Position,
                                   null)
                {
                    Parent = textNode.Key,
                    Edge = new Edge(textNode.Key, key, index) { Index = index },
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

        private void ArrangeRoots()
        {
            var children = GetChildren();

            void Remove(Item item)
            {
                Items.Remove(item.Key);

                foreach (var child in children[item.Key].Where(c => c.Parent == item.Key))
                {
                    Remove(child);
                }
            }

            var orphans = Items.Values.Where(i => i.Parent == NoParent
                                                  && !Definition.IsRoot(RootStage, i.Type)
                                                  && !Detached.Contains(i.Key))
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

            var unused = Items.Values.Where(i => i.Parent == NoParent && Definition.IsUsedOnly(RootStage, i.Type) && !IsUsed(i)).ToList();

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

                found = item.Object?.GetLastWrite(SnapshotPosition) ?? default;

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
                var stage = Tree.GetLatestStage(GetActivity(item));

                if (stage < 0)
                {
                    continue;
                }

                item.Parent = Tree.IsWithin(stage, Root) ? stage : Root;

                stages.Add((int)item.Parent);
            }

            if (Root != TraceTree.AllStages)
            {
                stages.Add(Root);
            }

            for (var index = 0; index < Tree.Stages.Count; index++)
            {
                var span = Tree.Stages[index].Span;

                if (span.From.Position <= SnapshotPosition && SnapshotPosition < span.To.Position && Tree.IsWithin(index, Root) && !Tree.Stages[index].IsSection)
                {
                    stages.Add(index);
                }
            }

            foreach (var stage in stages.ToList())
            {
                for (var parent = Tree.GetStageParent(stage); stage != Root && parent >= 0; parent = Tree.GetStageParent(parent))
                {
                    stages.Add(parent);

                    if (parent == Root)
                    {
                        break;
                    }
                }
            }

            foreach (var stage in stages)
            {
                var span = Tree.Stages[stage].Span;

                var name = Tree.Stages[stage].Name;

                Items[stage] = new Item(stage, TraceTreeNodeType.Stage, name, name, 0, span.From.Position, null)
                {
                    Parent = stage == Root ? NoParent : Tree.GetStageParent(stage)
                };
            }
        }

        private protected override bool TryReplace(ulong address, string className, IReadOnlyList<string> classes, MemoryField field)
        {
            if (Definition.GetReplacement(classes, field.Name) is not { } replacement
                || !IsWorkedOut(address, className, replacement, field))
            {
                return false;
            }

            if (field is { Target: not null, IsArray: false, IsObjectArray: false })
            {
                Replace(ReadLink(address, field), field.Target, 0);
            }

            return true;
        }

        private void AddMemo(List<TraceTreeObject> live)
        {
            var memos = Tree.Objects.Where(o => o.Type == TraceTreeNodeType.Memo && o.FromPosition <= SnapshotPosition).ToList();

            var groups = new Dictionary<(ulong Memo, int Id), ulong>();

            var memoOfGroup = new Dictionary<int, TraceTreeObject>();

            foreach (var group in Tree.Objects.Where(o => o.Type == TraceTreeNodeType.Group && o.FromPosition <= SnapshotPosition))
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

                if (!group.IsLive(SnapshotPosition))
                {
                    continue;
                }

                Add(group.Address, TraceTreeNodeType.Group, group.ClassName, group.ClassName).GroupId = id;

                if (!Items.ContainsKey((long)memo.Address))
                {
                    Add(memo.Address, TraceTreeNodeType.Memo, memo.ClassName, memo.ClassName);
                }

                Edges.Add(new Edge((long)memo.Address, (long)group.Address, id));
            }

            var layout = Layout.GroupExpression;

            foreach (var expression in live.Where(o => o.Type == TraceTreeNodeType.GroupExpression))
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

        private List<(Item Value, ulong Reference)> AddValues(IEnumerable<TraceTreeObject> values)
        {
            var added = new List<(Item Value, ulong Reference)>();

            foreach (var value in values)
            {
                var item = AddNode(value.Address, TraceTreeNodeType.BoundValue, value.ClassName, IsBindingReference);

                var reference = Tree.GetReference(value.Address) is > 0 and var created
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

            var layoutClass = GetLayoutClass(className, target);

            foreach (var field in GetLinkFields(layoutClass).Where(f => f is { Target: not null, IsArray: false, IsObjectArray: false }))
            {
                if (!Layout.IsPresent(layoutClass, field, Memory, address))
                {
                    continue;
                }

                Replace(ReadLink(address, field), field.Target!, depth + 1);
            }
        }

        private bool IsUsed(Item item) => IsInUse(item.Address);

        private void Rehome(List<Item> orphans, ILookup<long, Item> children)
        {
            var removed = GetSubtree(orphans, k => children[k]);

            foreach (var child in orphans.SelectMany(o => children[o.Key]))
            {
                if (Edges.FindLast(e => e.Child == child.Key && !removed.Contains(e.Parent) && Items.ContainsKey(e.Parent)) is { } edge)
                {
                    child.Parent = edge.Parent;

                    child.Edge = edge;
                }
            }
        }

        private int ReadInt(ulong address) => Memory.TryRead(address, out int value) ? value : -1;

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

                    var layoutClass = GetLayoutClass(className, binding.ReferenceClass);

                    owner = new Item(key, TraceTreeNodeType.LinkedObject, className, className, reference, GetAllocated(reference), null)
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
    }
}
