using InternalsViewer.Query.FullTrace.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal sealed class TraceTreeRunStructure(TraceTreeFields fields)
{
    private List<long> Keys { get; } = [];

    private Dictionary<long, Template> Templates { get; } = [];

    private Dictionary<long, long> Aliases { get; } = [];

    private Dictionary<(long Parent, string Field, int Index), long> Slots { get; } = [];

    private List<TraceTreeSnapshotNode>? Nodes { get; set; }

    public void Add(List<TraceTreeSnapshotNode> nodes)
    {
        Nodes = null;

        AddAliases(nodes, Aliases, true);

        var previous = -1;

        foreach (var node in nodes.Select(n => Map(n, Aliases)))
        {
            if (Templates.TryGetValue(node.Key, out var template))
            {
                template.Add(node);

                previous = Keys.IndexOf(node.Key);

                continue;
            }

            Templates[node.Key] = new Template(node);

            Templates[node.Key].Add(node);

            Keys.Insert(previous + 1, node.Key);

            previous++;
        }
    }

    internal void Measure(List<TraceTreeSnapshotNode> nodes)
    {
        Nodes = null;

        var aliases = new Dictionary<long, long>(Aliases);

        AddAliases(nodes, aliases, false);

        foreach (var node in nodes.Select(n => Map(n, aliases)))
        {
            if (Templates.TryGetValue(node.Key, out var template))
            {
                template.Measure(node);
            }
        }
    }

    public List<TraceTreeSnapshotNode> Apply(List<TraceTreeSnapshotNode> nodes)
    {
        var found = new Dictionary<long, TraceTreeSnapshotNode>();

        var aliases = new Dictionary<long, long>(Aliases);

        AddAliases(nodes, aliases, false);

        foreach (var node in nodes.Select(n => Map(n, aliases)))
        {
            found.TryAdd(node.Key, node);
        }

        Nodes ??= Order();

        return [.. Nodes.Select(n => found.TryGetValue(n.Key, out var node) ? Fill(n, node) : Copy(n))];
    }

    private void AddAliases(List<TraceTreeSnapshotNode> nodes, Dictionary<long, long> aliases, bool isMapping)
    {
        var claimed = new HashSet<(long Parent, string Field, int Index)>();

        var present = nodes.Select(n => Map(n.Key, aliases)).ToHashSet();

        foreach (var node in nodes)
        {
            if (node.Field is not { } field)
            {
                continue;
            }

            var slot = (Map(node.Parent, aliases), field, node.Index);

            var key = Map(node.Key, aliases);

            if (!Templates.ContainsKey(key)
                && !claimed.Contains(slot)
                && Slots.TryGetValue(slot, out var existing)
                && present.Add(existing))
            {
                aliases[node.Key] = existing;
            }
            else if (isMapping)
            {
                Slots.TryAdd(slot, key);
            }

            claimed.Add(slot);
        }
    }

    private static long Map(long key, Dictionary<long, long> aliases) => aliases.TryGetValue(key, out var alias) ? alias : key;

    private static TraceTreeSnapshotNode Map(TraceTreeSnapshotNode node, Dictionary<long, long> aliases)
        => aliases.Count == 0
            ? node
            : node with
            {
                Key = Map(node.Key, aliases),
                Parent = Map(node.Parent, aliases),
                Links = [.. node.Links.Select(l => Map(l, aliases)).Distinct()],
                Fills = [.. node.Fills.Select(f => Map(f, aliases)).Distinct()],
                IdleFills = [.. node.IdleFills.Select(f => Map(f, aliases)).Distinct()],
                Sources = [.. node.Sources.Select(s => Map(s, aliases)).Distinct()],
                Via = [.. node.Via.Select(v => Map(v, aliases)).Distinct()],
                IdleRoot = node.IdleRoot is { } idle ? Map(idle, aliases) : null,
                Container = node.Container is { } container ? Map(container, aliases) : null,
                PanelRoot = node.PanelRoot is { } panel ? Map(panel, aliases) : null,
                LinkFields = Map(node.LinkFields, v => v, aliases),
                LinkTargetFields = Map(node.LinkTargetFields, v => v, aliases),
                LinkIndexes = Map(node.LinkIndexes, v => v, aliases),
                LinkMembers = Map(node.LinkMembers, v => [.. v.Select(m => Map(m, aliases))], aliases),
                FillLabels = Map(node.FillLabels, v => v, aliases)
            };

    private static Dictionary<long, T> Map<T>(IReadOnlyDictionary<long, T> values, Func<T, T> map, Dictionary<long, long> aliases)
    {
        var mapped = new Dictionary<long, T>();

        foreach (var (key, value) in values)
        {
            mapped.TryAdd(Map(key, aliases), map(value));
        }

        return mapped;
    }

    private List<TraceTreeSnapshotNode> Order()
    {
        var nodeFields = Keys.Select(k => Templates[k]).Where(t => t.Field is not null).ToLookup(t => t.Parent, t => t.Field!);

        var dropped = Keys.Where(k => Templates[k] is { IsLive: false, Field: { } field } copy
                                      && Templates.TryGetValue(copy.Parent, out var parent)
                                      && parent.IsLinkedThrough(field, k))
                          .ToHashSet();

        while (Keys.Where(k => !dropped.Contains(k) && dropped.Contains(Templates[k].Parent)).ToList() is { Count: > 0 } below)
        {
            dropped.UnionWith(below);
        }

        var ranks = Keys.Select((k, i) => (Key: k, Rank: i)).ToDictionary(k => k.Key, k => k.Rank);

        var nodes = Keys.Where(k => !dropped.Contains(k))
                        .Select(k => Templates[k].GetNode(fields, [.. nodeFields[k]]))
                        .Select(n => n with
                        {
                            Links = [.. n.Links.Where(l => !dropped.Contains(l)).OrderBy(l => ranks.GetValueOrDefault(l, int.MaxValue))],
                            Fills = [.. n.Fills.Where(f => !dropped.Contains(f))],
                            IdleFills = [.. n.IdleFills.Where(f => !dropped.Contains(f))]
                        })
                        .ToList();

        var children = nodes.Where(n => Templates.ContainsKey(n.Parent)).ToLookup(n => n.Parent);

        var ordered = new List<TraceTreeSnapshotNode>();

        var visited = new HashSet<long>();

        foreach (var root in nodes.Where(n => !Templates.ContainsKey(n.Parent)))
        {
            Visit(root);
        }

        foreach (var node in nodes)
        {
            Visit(node);
        }

        return ordered;

        void Visit(TraceTreeSnapshotNode node)
        {
            if (!visited.Add(node.Key))
            {
                return;
            }

            ordered.Add(node);

            foreach (var child in children[node.Key])
            {
                Visit(child);
            }
        }
    }

    private static TraceTreeSnapshotNode Copy(TraceTreeSnapshotNode node)
        => node with
        {
            Properties = [.. node.Properties],
            EmptyFields = [.. node.EmptyFields],
            Links = [.. node.Links],
            Fills = [.. node.Fills],
            IdleFills = [.. node.IdleFills]
        };

    private static TraceTreeSnapshotNode Fill(TraceTreeSnapshotNode structure, TraceTreeSnapshotNode node)
        => structure with
        {
            Name = node.Name,
            Address = node.Address,
            FromPosition = node.FromPosition,
            FieldOffsets = node.FieldOffsets,
            ObjectSize = node.ObjectSize,
            FieldAddress = node.FieldAddress,
            FieldLengths = node.FieldLengths,
            Watch = node.Watch,
            FrameWatch = node.FrameWatch ?? structure.FrameWatch,
            Sources = node.Sources,
            Via = node.Via,
            LinkValues = node.LinkValues,
            LinkRoles = node.LinkRoles,
            Properties = Fill(structure.Properties, node.Properties),
            Cells = Fill(structure.Cells, node.Cells),
            EmptyFields = [.. structure.EmptyFields],
            Links = [.. structure.Links],
            Fills = [.. structure.Fills],
            IsEmpty = node.IsEmpty,
            IsCurrent = node.IsCurrent,
            CurrentList = node.CurrentList,
            CurrentIndex = node.CurrentIndex,
            IsSteppable = node.IsSteppable,
            PreviousStep = node.PreviousStep,
            NextStep = node.NextStep,
            StepTurnsOn = node.StepTurnsOn,
            ValueType = node.ValueType ?? structure.ValueType,
            IsData = node.IsData,
            IsHeld = node.IsHeld,
            IsFed = node.IsFed,
            IsHoldingOnly = node.IsHoldingOnly,
            IsUpdated = node.IsUpdated,
            IdleRoot = node.IdleRoot,
            CurrentCallReturn = node.CurrentCallReturn,
            CurrentCallWatch = node.CurrentCallWatch ?? structure.CurrentCallWatch,
            IdleFills = GetIdleFills(structure, node),
            Value = node.Value,
            ValueName = node.ValueName,
            NamingAddress = node.NamingAddress,
            ObjectClass = node.ObjectClass,
            Title = node.Title,
            Detail = node.Detail,
            MaximumTitleLength = Math.Max(structure.MaximumTitleLength, node.MaximumTitleLength),
            MaximumDetailLength = Math.Max(structure.MaximumDetailLength, node.MaximumDetailLength)
        };

    private static List<TraceTreeProperty> Fill(List<TraceTreeProperty> structure, List<TraceTreeProperty> properties)
    {
        var filled = new List<TraceTreeProperty>(structure.Count);

        foreach (var row in structure)
        {
            filled.Add(Fill(row, properties));
        }

        return filled;
    }

    private static TraceTreeProperty Fill(TraceTreeProperty row, List<TraceTreeProperty> properties)
    {
        foreach (var property in properties)
        {
            if (property.Name == row.Name && property.Index == row.Index)
            {
                return property.MaximumLength >= row.MaximumLength ? property : property with { MaximumLength = row.MaximumLength };
            }
        }

        return row;
    }

    private static List<long> GetIdleFills(TraceTreeSnapshotNode structure, TraceTreeSnapshotNode node)
    {
        List<long> idle = [.. node.IdleFills];

        foreach (var fill in structure.Fills)
        {
            if (!node.Fills.Contains(fill) && !idle.Contains(fill))
            {
                idle.Add(fill);
            }
        }

        return idle;
    }

    private static int GetLength(string text) => text.AsSpan().TrimEnd().Length;

    private sealed class Template(TraceTreeSnapshotNode node)
    {
        private TraceTreeSnapshotNode Node { get; set; } = node;

        private int Rank { get; set; } = GetRank(node);

        private List<TraceTreeProperty> Properties { get; } = [];

        private List<TraceTreeProperty> Cells { get; } = [];

        private List<string> EmptyFields { get; } = [];

        private HashSet<string> UnusedFields { get; } = [.. node.UnusedFields];

        private List<string> Headings { get; } = [];

        private List<long> Links { get; } = [];

        private List<long> Fills { get; } = [];

        private Dictionary<long, string> LinkFields { get; } = [];

        private Dictionary<long, string> LinkTargetFields { get; } = [];

        private Dictionary<long, List<int>> LinkIndexes { get; } = [];

        private Dictionary<long, List<long>> LinkMembers { get; } = [];

        private Dictionary<long, string> FillLabels { get; } = [];

        private int TitleLength { get; set; }

        private int DetailLength { get; set; }

        private bool IsAdded { get; set; }

        public long Parent => Node.Parent;

        public string? Field => Node.Field;

        internal bool IsLive => Rank == 2;

        public void Add(TraceTreeSnapshotNode added)
        {
            if (IsAdded && GetRank(added) > Rank)
            {
                Node = added;

                Rank = GetRank(added);
            }

            if (IsAdded)
            {
                UnusedFields.IntersectWith(added.UnusedFields);
            }

            IsAdded = true;

            AddProperties(Properties, added.Properties, true);

            AddProperties(Cells, added.Cells, true);

            AddRange(EmptyFields, added.EmptyFields);

            AddRange(Headings, added.Headings);

            AddRange(Links, added.Links);

            AddRange(Fills, added.Fills);

            foreach (var (target, name) in added.LinkFields)
            {
                LinkFields.TryAdd(target, name);
            }

            foreach (var (target, name) in added.LinkTargetFields)
            {
                LinkTargetFields.TryAdd(target, name);
            }

            foreach (var (target, indexes) in added.LinkIndexes)
            {
                AddRange(GetList(LinkIndexes, target), indexes);
            }

            foreach (var (target, members) in added.LinkMembers)
            {
                AddRange(GetList(LinkMembers, target), members);
            }

            foreach (var (target, label) in added.FillLabels)
            {
                FillLabels.TryAdd(target, label);
            }

            Measure(added);
        }

        internal void Measure(TraceTreeSnapshotNode measured)
        {
            AddProperties(Properties, measured.Properties, false);

            AddProperties(Cells, measured.Cells, false);

            TitleLength = Math.Max(TitleLength, Math.Max(measured.MaximumTitleLength, GetLength(measured.Title)));

            var detail = measured.Detail == measured.Field ? 0 : GetLength(measured.Detail);

            DetailLength = Math.Max(DetailLength, Math.Max(measured.MaximumDetailLength, detail));
        }

        internal bool IsLinkedThrough(string field, long except) => LinkFields.Any(l => l.Value == field && l.Key != except);

        internal TraceTreeSnapshotNode GetNode(TraceTreeFields fields, HashSet<string> nodeFields)
        {
            var shown = Properties.Select(p => p.Name).Concat(LinkFields.Values).Concat(nodeFields).ToHashSet();

            var empty = EmptyFields.Where(f => !shown.Contains(f)).ToList();

            var kept = empty.Where(f => fields.IsShown(Node.ObjectPath, Node.LayoutClass, f)).ToList();

            return Node with
            {
                Address = 0,
                FieldAddress = 0,
                Watch = null,
                Sources = [],
                Via = [],
                LinkValues = new Dictionary<string, string>(),
                Properties = Properties,
                Cells = Cells,
                EmptyFields = kept,
                UnusedFields = [.. UnusedFields.Where(f => !shown.Contains(f)).Union(empty.Except(kept))],
                Headings = Headings,
                Links = Links,
                Fills = Fills,
                LinkFields = LinkFields,
                LinkTargetFields = LinkTargetFields,
                LinkIndexes = LinkIndexes,
                LinkMembers = LinkMembers,
                FillLabels = FillLabels,
                IdleFills = Fills,
                IsEmpty = true,
                IsCurrent = false,
                CurrentList = null,
                CurrentIndex = -1,
                IsSteppable = false,
                PreviousStep = null,
                NextStep = null,
                IsData = false,
                IsHeld = false,
                IsFed = false,
                IsHoldingOnly = false,
                IsUpdated = false,
                IdleRoot = null,
                CurrentCallReturn = Node.CurrentCallReturn is null ? null : string.Empty,
                Value = null,
                ValueName = null,
                NamingAddress = 0,
                MaximumTitleLength = TitleLength,
                MaximumDetailLength = DetailLength
            };
        }

        private static int GetRank(TraceTreeSnapshotNode node) => node.IsEmpty ? 0 : node.IdleRoot is null ? 2 : 1;

        private static void AddProperties(List<TraceTreeProperty> templates, List<TraceTreeProperty> properties, bool isAdding)
        {
            var previous = -1;

            foreach (var property in properties)
            {
                var found = templates.FindIndex(t => t.Name == property.Name && t.Index == property.Index);

                var length = Math.Max(property.MaximumLength, GetLength(property.Value));

                if (found < 0 && !isAdding)
                {
                    continue;
                }

                if (found < 0)
                {
                    found = previous + 1;

                    templates.Insert(found, property with { Value = string.Empty, Address = null, Page = null, Watch = null });
                }

                templates[found] = templates[found] with { MaximumLength = Math.Max(templates[found].MaximumLength, length) };

                previous = found;
            }
        }

        private static void AddRange<T>(List<T> list, IEnumerable<T> items)
        {
            foreach (var item in items.Where(i => !list.Contains(i)))
            {
                list.Add(item);
            }
        }

        private static List<T> GetList<T>(Dictionary<long, List<T>> lists, long key)
        {
            if (!lists.TryGetValue(key, out var list))
            {
                list = [];

                lists[key] = list;
            }

            return list;
        }
    }
}
