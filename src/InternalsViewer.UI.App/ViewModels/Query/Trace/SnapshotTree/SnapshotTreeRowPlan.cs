using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using Windows.UI;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

internal sealed class SnapshotTreeRowPlan
{
    private const int HeaderRow = -1;

    private SnapshotTreeRowPlan(IReadOnlyList<TraceTreeSnapshotNode> snapshots, RowContext context)
    {
        Context = context;

        Snapshots = snapshots.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

        Children = snapshots.Where(n => n.Parent != n.Key).ToLookup(n => n.Parent);

        Titles = snapshots.DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Title);

        Expressions = [.. snapshots.Where(n => n.IsExpression).SelectMany(n => n.IsOwned ? [n.Key, n.Parent] : new[] { n.Key })];

        OuterLabels = [];
    }

    private SnapshotTreeRowPlan(SnapshotTreeRowPlan owner)
    {
        Context = owner.Context;

        Snapshots = owner.Snapshots;

        Children = owner.Children;

        Titles = owner.Titles;

        Expressions = owner.Expressions;

        OuterLabels = owner.OuterLabels;
    }

    public Dictionary<long, List<QueryTreeRow>> Rows { get; } = [];

    public Dictionary<long, int> Anchors { get; } = [];

    public Dictionary<(long Source, long Target), int> LinkAnchors { get; } = [];

    public Dictionary<long, int> EmbeddedRows { get; } = [];

    public Dictionary<(long Node, string Field), int> FieldRows { get; } = [];

    public Dictionary<long, QueryTreeOuterLabel> OuterLabels { get; }

    private RowContext Context { get; }

    private Dictionary<long, TraceTreeSnapshotNode> Snapshots { get; }

    private ILookup<long, TraceTreeSnapshotNode> Children { get; }

    private Dictionary<long, string> Titles { get; }

    private HashSet<long> Expressions { get; }

    public static SnapshotTreeRowPlan Build(IReadOnlyList<TraceTreeSnapshotNode> snapshots,
                                            Func<TraceTreeSnapshotNode, int, string?, string?, QueryTreeRow> createRow,
                                            Func<TraceTreeSnapshotNode, string?>? getOperatorName = null,
                                            IReadOnlySet<(long Owner, string Field)>? toggledLists = null,
                                            Action<long, string>? toggleList = null,
                                            Func<ulong, Action?>? getOpen = null,
                                            bool isOffsetVisible = false,
                                            Func<PageAddress, Action?>? getOpenPage = null,
                                            Func<string, string, Action?>? getEmbed = null,
                                            Func<string, string, Action?>? getClearEmbed = null,
                                            Func<TraceTreeSnapshotNode, string, int, QueryTreeWatch?>? getWatch = null,
                                            Func<TraceTreeSnapshotNode, QueryTreeCurrentCall?>? getCurrentCall = null,
                                            Func<string, string, bool>? isCopy = null,
                                            Func<TraceTreeSnapshotNode, Color?>? getCallColour = null,
                                            Func<string, string, bool>? isRight = null,
                                            Func<string, string, int?>? getOrdinal = null,
                                            Func<string, string, bool>? isLeft = null)
    {
        var context = new RowContext(createRow,
                                     getOperatorName ?? (_ => null),
                                     toggledLists ?? new HashSet<(long Owner, string Field)>(),
                                     toggleList,
                                     getOpen ?? (_ => null),
                                     isOffsetVisible,
                                     getOpenPage ?? (_ => null),
                                     getEmbed ?? ((_, _) => null),
                                     getClearEmbed ?? ((_, _) => null),
                                     getWatch ?? ((_, _, _) => null),
                                     getCurrentCall ?? (_ => null),
                                     isCopy ?? ((_, _) => false),
                                     getCallColour ?? (_ => null),
                                     isRight ?? ((_, _) => false),
                                     getOrdinal ?? ((_, _) => null),
                                     isLeft ?? ((_, _) => false));

        var plan = new SnapshotTreeRowPlan(snapshots, context);

        foreach (var snapshot in snapshots.Where(n => !n.IsEmbedded))
        {
            var rows = new List<QueryTreeRow>();

            plan.Rows[snapshot.Key] = rows;

            plan.AddRows(snapshot, rows, 0, HeaderRow);
        }

        return plan;
    }

    public bool HasEmbeddedExpression(long key)
        => Children[key].Any(c => c.IsEmbedded && (c.IsExpression || HasEmbeddedExpression(c.Key)));

    internal static bool IsData(TraceTreeSnapshotNode snapshot) => snapshot.IsData && snapshot.Detail == snapshot.Value;

    internal static bool IsHeld(TraceTreeSnapshotNode snapshot) => snapshot.IsHeld && (IsData(snapshot) || !snapshot.IsData);

    internal static double GetMinimumValueWidth(TraceTreeValueType valueType)
        => valueType switch
        {
            TraceTreeValueType.Page => QueryTreeNode.PageValueWidth,
            TraceTreeValueType.Record => QueryTreeNode.RecordValueWidth,
            _ => 0
        };

    internal static string GetCountText(string field, int count)
    {
        var noun = field[(field.LastIndexOf(' ') + 1)..];

        if (count == 1)
        {
            noun = noun.EndsWith("ies", StringComparison.Ordinal) ? $"{noun[..^3]}y"
                : noun.EndsWith('s') ? noun[..^1]
                : noun;
        }

        return $"{count.ToString(CultureInfo.InvariantCulture)} {noun}";
    }

    private int? GetFieldOffset(TraceTreeSnapshotNode owner, string? field)
        => Context.IsOffsetVisible && field is not null && owner.FieldOffsets.TryGetValue(field, out var offset) ? offset : null;

    private int? GetMemberFieldOffset(TraceTreeSnapshotNode member, string? field)
        => Snapshots.TryGetValue(member.Parent, out var owner) ? GetFieldOffset(owner, field) : null;

    private static bool IsAfter(TraceTreeSnapshotNode owner, string? field, string empty)
        => field is not null
           && owner.FieldOffsets.TryGetValue(field, out var offset)
           && owner.FieldOffsets.TryGetValue(empty, out var emptyOffset)
           && offset > emptyOffset;

    private static bool IsContainerField(TraceTreeSnapshotNode owner, List<TraceTreeSnapshotNode> children, string? field)
        => owner.Container is { } container && children.Exists(c => c.Field == field && c.Container == container);

    private bool IsBottomRightField(TraceTreeSnapshotNode owner, List<TraceTreeSnapshotNode> children, string? field)
        => children.Exists(c => c.Field == field && c.IsBottomRight)
           || owner.Links.Exists(t => owner.LinkFields.GetValueOrDefault(t) == field
                                      && Snapshots.TryGetValue(t, out var target)
                                      && target.IsBottomRight);

    private static string? GetIndex(TraceTreeSnapshotNode snapshot)
        => snapshot.Index >= 0 ? snapshot.Index.ToString(CultureInfo.InvariantCulture) : null;

    private static string GetListDetail(TraceTreeSnapshotNode item) => item.Detail == item.Field ? string.Empty : item.Detail;

    private QueryTreeRow CreateObjectRow(TraceTreeSnapshotNode snapshot, int depth, string? index, string? name)
    {
        var row = Context.CreateRow(snapshot, depth, index, name);

        if (snapshot.IsEmpty && row.Detail != row.Name)
        {
            row.Detail = string.Empty;
        }

        return row;
    }

    private static List<string> GetHeadings(List<TraceTreeSnapshotNode> items)
    {
        if (items[0].Headings.Count > 0)
        {
            return [.. items[0].Headings];
        }

        var cells = items.SelectMany(i => i.Cells.Select(c => c.Name)).Distinct().ToList();

        if (cells.Count == 0 || !items.TrueForAll(i => i is { IsEmbedded: true, IsNested: false }))
        {
            return [];
        }

        var isValue = items.Exists(i => i.Value is not null && i.Detail == i.Value);

        return [string.Empty, isValue ? TraceTreeFields.ValueField : string.Empty, .. cells];
    }

    private static void ClearRepeatedField(List<QueryTreeRow> rows, int first, string field)
    {
        for (var index = first; index < rows.Count; index++)
        {
            if (rows[index].Depth == rows[first].Depth && rows[index].Detail == field)
            {
                rows[index].Detail = string.Empty;
            }
        }
    }

    private static void AlignCells(List<QueryTreeRow> rows, int first, List<TraceTreeSnapshotNode> items, List<string> headings)
    {
        var columns = headings.Skip(QueryTreeRow.FirstCellHeading).ToList();

        var keyed = items.DistinctBy(i => i.Key).ToDictionary(i => i.Key);

        for (var index = first; index < rows.Count; index++)
        {
            if (rows[index].Depth != rows[first].Depth || rows[index].Node is not { } key || !keyed.TryGetValue(key, out var item))
            {
                continue;
            }

            var names = item.Cells.Select(c => c.Name).ToList();

            if (names.SequenceEqual(columns))
            {
                continue;
            }

            var cells = rows[index].Cells;

            rows[index].Cells = [.. columns.Select(c => names.IndexOf(c) is >= 0 and var cell && cell < cells.Count
                                                        ? cells[cell]
                                                        : new QueryTreeCell(string.Empty))];
        }
    }

    private void AddRows(TraceTreeSnapshotNode snapshot, List<QueryTreeRow> rows, int depth, int anchor)
    {
        AddCalls(snapshot, rows, depth);

        var children = Children[snapshot.Key].Where(c => !c.IsCall).ToList();

        var fields = GetFields(snapshot, children);

        var ordered = GetOrdinalFields(snapshot, fields);

        foreach (var field in ordered)
        {
            AddProperties(snapshot, [.. snapshot.Properties.Where(p => p.Name == field)], rows, depth);

            if (fields.Contains(field))
            {
                AddField(snapshot, field, children, rows, depth, anchor);
            }
        }

        AddProperties(snapshot, [.. snapshot.Properties.Where(p => !ordered.Contains(p.Name))], rows, depth);

        foreach (var field in fields.Where(f => f is null || !ordered.Contains(f)))
        {
            AddField(snapshot, field, children, rows, depth, anchor);
        }
    }

    private List<string> GetOrdinalFields(TraceTreeSnapshotNode owner, List<string?> fields)
        => [.. owner.Properties.Select(p => p.Name)
                    .Concat(fields.OfType<string>())
                    .Distinct()
                    .Select(f => (Field: f, Ordinal: Context.GetOrdinal(owner.LayoutClass, f)))
                    .Where(f => f.Ordinal is not null)
                    .OrderBy(f => f.Ordinal)
                    .Select(f => f.Field)];

    private void AddCalls(TraceTreeSnapshotNode snapshot, List<QueryTreeRow> rows, int depth)
    {
        if (Context.GetCurrentCall(snapshot) is { } call)
        {
            rows.Add(new QueryTreeRow
            {
                Name = string.Empty,
                Depth = depth,
                Node = snapshot.Key,
                CurrentCall = call,
                Watch = call.Return is null ? null : Context.GetWatch(snapshot, TraceTreeFields.CurrentCallReturnField, -1)
            });
        }

        foreach (var child in Children[snapshot.Key].Where(c => c.IsCall))
        {
            AddCall(child, depth, rows);
        }
    }

    private void AddProperties(TraceTreeSnapshotNode snapshot, List<TraceTreeProperty> properties, List<QueryTreeRow> rows, int depth)
    {
        string? list = null;

        foreach (var property in properties)
        {
            var isElement = property.Index >= 0;

            var isFirst = isElement && list != property.Name;

            list = isElement ? property.Name : null;

            if (!isElement)
            {
                AddPropertyAnchors(snapshot, property.Name, rows.Count);
            }

            rows.Add(new QueryTreeRow
            {
                Index = isElement ? property.Index.ToString(CultureInfo.InvariantCulture) : string.Empty,
                Label = isFirst ? property.Name : string.Empty,
                Name = property.IsValue || isElement ? string.Empty : property.Name,
                Detail = property.Value,
                MaximumDetailLength = property.MaximumLength,
                MinimumValueWidth = GetMinimumValueWidth(property.ValueType),
                Depth = isElement ? depth + 1 : depth,
                IsData = property.IsData,
                IsHeld = property.IsHeld,
                IsValue = property.IsValue,
                IsAddress = property.Address is not null,
                IsId = property.IsId || property.Page is not null,
                Open = property.Address is > 0 and var address ? Context.GetOpen(address)
                    : property.Page is { } page ? Context.GetOpenPage(page)
                    : null,
                Node = snapshot.Key,
                Field = property.IsMember ? new QueryTreeRowField(snapshot.Key, property.Name) : null,
                Offset = isElement && !isFirst ? null : GetFieldOffset(snapshot, property.Name),
                Embed = property.IsMember ? Context.GetEmbed(snapshot.LayoutClass, property.Name) : null,
                Watch = Context.GetWatch(snapshot, property.Name, property.Index)
            });
        }
    }

    private void AddPropertyAnchors(TraceTreeSnapshotNode snapshot, string field, int row)
    {
        FieldRows.TryAdd((snapshot.Key, field), row);

        foreach (var target in snapshot.Links.Where(t => snapshot.LinkFields.GetValueOrDefault(t) == field && IsPropertyLink(snapshot, t)))
        {
            LinkAnchors[(snapshot.Key, target)] = row;
        }
    }

    private static bool IsPropertyLink(TraceTreeSnapshotNode owner, long target)
        => owner.LinkTargetFields.ContainsKey(target)
           && owner.LinkFields.GetValueOrDefault(target) is { } field
           && owner.Properties.Exists(p => p.Name == field && p.Index < 0);

    private List<string?> GetFields(TraceTreeSnapshotNode owner, List<TraceTreeSnapshotNode> children)
    {
        var fields = children.Select(c => c.Field)
                             .Concat(owner.Links.Where(t => !IsPropertyLink(owner, t)).Select(t => owner.LinkFields.GetValueOrDefault(t)))
                             .Distinct()
                             .OrderBy(f => IsBottomRightField(owner, children, f) ? 2 : IsContainerField(owner, children, f) ? 1 : 0)
                             .ToList();

        foreach (var empty in owner.EmptyFields.Where(f => !fields.Contains(f)))
        {
            var after = fields.FindIndex(f => IsContainerField(owner, children, f)
                                              || IsBottomRightField(owner, children, f)
                                              || IsAfter(owner, f, empty));

            fields.Insert(after < 0 ? fields.Count : after, empty);
        }

        return fields;
    }

    private void AddField(TraceTreeSnapshotNode owner,
                          string? field,
                          List<TraceTreeSnapshotNode> children,
                          List<QueryTreeRow> rows,
                          int depth,
                          int anchor)
    {
        var members = children.Where(c => c.Field == field).ToList();

        var targets = owner.Links.Where(t => owner.LinkFields.GetValueOrDefault(t) == field && !IsPropertyLink(owner, t)).ToList();

        if (field is null)
        {
            AddUnnamed(owner, members, targets, rows, depth, anchor);
        }
        else if (members.Count == 0 && targets.Count == 0)
        {
            AddEmpty(owner, field, rows, depth);
        }
        else if (owner.IsList && members.Count > 0 && members.TrueForAll(m => m.Index >= 0))
        {
            if (members.TrueForAll(m => m.IsEmbedded) && GetHeadings(members) is { Count: > 0 } headings)
            {
                AddTable(string.Empty, members, headings, depth, rows);
            }
            else
            {
                AddItems(members.OrderBy(m => m.Index), depth, rows);
            }

            AddTargets(owner, field, [], targets, rows, depth);
        }
        else if (IsMixedList(owner, members, targets))
        {
            AddTargets(owner, field, members, targets, rows, depth);
        }
        else
        {
            var embedded = members.Where(m => m.IsEmbedded).ToList();

            if (embedded is [{ Index: < 0 } single])
            {
                AddEmbedded(single, depth, null, field, rows);
            }
            else if (embedded.Count > 0 && !IsListCollapsed(owner, field, embedded) && GetHeadings(embedded) is { Count: > 0 } headings)
            {
                var first = rows.Count + 1;

                AddTable(field, embedded, headings, depth, rows);

                rows[first].ToggleList = Context.ToggleList is { } toggle ? () => toggle(owner.Key, field) : null;
            }
            else if (embedded.Count > 0)
            {
                AddLabelledItems(owner, field, embedded, depth, rows);
            }

            AddTargets(owner, field, [.. members.Where(m => !m.IsEmbedded)], targets, rows, depth);
        }
    }

    private void AddEmpty(TraceTreeSnapshotNode owner, string field, List<QueryTreeRow> rows, int depth)
        => rows.Add(new QueryTreeRow
        {
            Name = field,
            Detail = string.Empty,
            Depth = depth,
            Node = owner.Key,
            Field = new QueryTreeRowField(owner.Key, field),
            Offset = GetFieldOffset(owner, field),
            Watch = Context.GetWatch(owner, field, -1)
        });

    private void AddUnnamed(TraceTreeSnapshotNode owner,
                            List<TraceTreeSnapshotNode> members,
                            List<long> targets,
                            List<QueryTreeRow> rows,
                            int depth,
                            int anchor)
    {
        foreach (var member in members)
        {
            if (member.IsEmbedded)
            {
                AddEmbedded(member, depth, GetIndex(member), null, rows);
            }
            else
            {
                Anchors[member.Key] = anchor;
            }
        }

        foreach (var target in targets)
        {
            LinkAnchors[(owner.Key, target)] = anchor;
        }
    }

    private void AddItems(IEnumerable<TraceTreeSnapshotNode> items, int depth, List<QueryTreeRow> rows, bool isTable = false)
    {
        foreach (var item in items)
        {
            if (item.IsEmbedded)
            {
                AddEmbedded(item, depth, GetIndex(item), null, rows, isTable);
            }
            else
            {
                Anchors[item.Key] = rows.Count;

                rows.Add(new QueryTreeRow
                {
                    Index = GetIndex(item) ?? string.Empty,
                    Name = item.Title,
                    Detail = item.Detail,
                    MaximumNameLength = item.MaximumTitleLength,
                    MaximumDetailLength = item.MaximumDetailLength,
                    Depth = depth,
                    IsData = IsData(item),
                    IsHeld = IsHeld(item),
                    IsRight = item.IsRight,
                    IsLeft = item.IsLeft,
                    IsCurrent = IsCurrent(item),
                    Node = item.Key
                });
            }
        }
    }

    private bool IsListCollapsed(TraceTreeSnapshotNode owner, string field, List<TraceTreeSnapshotNode> items)
        => items[0].IsCollapsed != Context.ToggledLists.Contains((owner.Key, field));

    private void AddTable(string name, List<TraceTreeSnapshotNode> items, List<string> headings, int depth, List<QueryTreeRow> rows)
    {
        rows.Add(new QueryTreeRow
        {
            Name = name,
            Depth = depth,
            Headings = headings,
            Field = name.Length > 0 ? new QueryTreeRowField(items[0].Parent, name) : null,
            FieldMenu = Context.CreateRow(items[0], depth + 1, null, null).FieldMenu,
            ClearEmbed = GetClearEmbedAction(items[0]),
            Offset = name.Length > 0 ? GetMemberFieldOffset(items[0], name) : null
        });

        var first = rows.Count;

        AddItems(items.OrderBy(m => m.Index), depth + 1, rows, true);

        ClearRepeatedField(rows, first, items[0].Field ?? string.Empty);

        foreach (var item in items)
        {
            if (EmbeddedRows.TryGetValue(item.Key, out var row) && row >= first)
            {
                rows[row].FieldMenu = null;

                rows[row].Embed = GetLinkField(item, row) is { } field ? Context.GetEmbed(item.LayoutClass, field) : null;
            }
        }

        if (items[0].Headings.Count == 0)
        {
            AlignCells(rows, first, items, headings);
        }
    }

    private void AddLabelledItems(TraceTreeSnapshotNode owner,
                                  string field,
                                  List<TraceTreeSnapshotNode> items,
                                  int depth,
                                  List<QueryTreeRow> rows)
    {
        var first = rows.Count;

        var isCollapsed = IsListCollapsed(owner, field, items);

        if (isCollapsed)
        {
            var count = GetCountText(field, items.Count);

            rows.Add(new QueryTreeRow { Name = count, Detail = count, Depth = depth + 1 });
        }
        else
        {
            AddItems(items.OrderBy(m => m.Index), depth + 1, rows);

            ClearRepeatedField(rows, first, field);
        }

        var toggleList = Context.ToggleList is { } toggle ? () => toggle(owner.Key, field) : (Action?)null;

        if (rows[first].Label.Length > 0)
        {
            rows[first].OuterLabels = [.. rows[first].OuterLabels,
                                       new QueryTreeOuterLabel(field)
                                       {
                                           Field = new QueryTreeRowField(owner.Key, field),
                                           ToggleList = toggleList,
                                           IsListCollapsed = isCollapsed
                                       }];

            return;
        }

        rows[first].Label = field;

        rows[first].Field = new QueryTreeRowField(owner.Key, field);

        rows[first].Offset ??= GetFieldOffset(owner, field);

        rows[first].IsListCollapsed = isCollapsed;

        rows[first].ToggleList = toggleList;
    }

    private bool IsRightField(TraceTreeSnapshotNode owner, string field, List<TraceTreeSnapshotNode> members)
        => members.Count > 0 ? members.Exists(m => m.IsRight) : Context.IsRight(owner.LayoutClass, field);

    private bool IsLeftField(TraceTreeSnapshotNode owner, string field, List<TraceTreeSnapshotNode> members)
        => members.Count > 0 ? members.Exists(m => m.IsLeft) : Context.IsLeft(owner.LayoutClass, field);

    private void AddTargets(TraceTreeSnapshotNode owner,
                            string field,
                            List<TraceTreeSnapshotNode> members,
                            List<long> targets,
                            List<QueryTreeRow> rows,
                            int depth)
    {
        foreach (var header in members.Where(m => m.IsFromHeader))
        {
            Anchors[header.Key] = HeaderRow;
        }

        members = [.. members.Where(m => !m.IsFromHeader)];

        var count = members.Count + targets.Sum(t => GetLinkIndexes(owner, t).Count);

        if (count == 0)
        {
            return;
        }

        if (count > 1)
        {
            AddList(owner, field, members, targets, rows, depth);

            return;
        }

        var row = rows.Count;

        var linkValue = members.Count == 0 ? owner.LinkValues.GetValueOrDefault(field) : null;

        var detail = members.FirstOrDefault() is { } first
            ? first.IsEmpty ? string.Empty : first.Title
            : linkValue ?? Titles.GetValueOrDefault(targets[0], string.Empty);

        rows.Add(new QueryTreeRow
        {
            Name = field,
            Detail = detail,
            MaximumDetailLength = members.FirstOrDefault()?.MaximumTitleLength ?? 0,
            Depth = depth,
            IsExpression = members.Exists(m => Expressions.Contains(m.Key)) || targets.Exists(Expressions.Contains),
            IsData = linkValue is not null && detail == linkValue,
            IsRight = IsRightField(owner, field, members),
            IsLeft = IsLeftField(owner, field, members),
            Node = members.FirstOrDefault()?.Key ?? (linkValue is not null ? owner.Key : null),
            Field = new QueryTreeRowField(owner.Key, field),
            Offset = GetFieldOffset(owner, field),
            Embed = Context.GetEmbed(owner.LayoutClass, field),
            Watch = Context.GetWatch(owner, field, -1),
            IsCopy = Context.IsCopy(owner.LayoutClass, field)
        });

        foreach (var member in members)
        {
            Anchors[member.Key] = row;
        }

        foreach (var target in targets)
        {
            LinkAnchors[(owner.Key, target)] = row;
        }
    }

    private void AddList(TraceTreeSnapshotNode owner,
                         string field,
                         List<TraceTreeSnapshotNode> members,
                         List<long> targets,
                         List<QueryTreeRow> rows,
                         int depth)
    {
        var entries = members.Select(m => new ListEntry(m.Index, m.Key, false))
                             .Concat(targets.SelectMany(t => GetLinkIndexes(owner, t).Select(i => new ListEntry(i, t, true))))
                             .OrderBy(e => e.Index < 0 ? int.MaxValue : e.Index)
                             .ToList();

        var isRight = IsRightField(owner, field, members);

        var isLeft = IsLeftField(owner, field, members);

        for (var position = 0; position < entries.Count; position++)
        {
            var entry = entries[position];

            var index = entry.Index >= 0 ? entry.Index : position;

            var node = Snapshots.GetValueOrDefault(entry.Key);

            if (!entry.IsLink && node is not null && node.IsEmbedded)
            {
                var row = rows.Count;

                AddEmbedded(node, depth + 1, index.ToString(CultureInfo.InvariantCulture), null, rows);

                if (position == 0)
                {
                    rows[row].Label = field;

                    rows[row].Offset = GetFieldOffset(owner, field);
                }

                continue;
            }

            if (entry.IsLink)
            {
                LinkAnchors.TryAdd((owner.Key, entry.Key), rows.Count);
            }
            else
            {
                Anchors[entry.Key] = rows.Count;
            }

            var roleLength = entry.IsLink ? owner.LinkRoleLengths.GetValueOrDefault(field) : 0;

            var detail = roleLength > 0 ? owner.LinkRoles.GetValueOrDefault((field, entry.Index), string.Empty)
                         : node is null ? string.Empty
                         : Context.GetOperatorName(node) ?? GetListDetail(node);

            rows.Add(new QueryTreeRow
            {
                Index = index.ToString(CultureInfo.InvariantCulture),
                Label = position == 0 ? field : string.Empty,
                Name = node?.Title ?? string.Empty,
                Detail = detail,
                MaximumNameLength = node?.MaximumTitleLength ?? 0,
                MaximumDetailLength = roleLength > 0 ? roleLength
                                      : node is not null && detail == node.Detail ? node.MaximumDetailLength
                                      : 0,
                IsRole = roleLength > 0,
                Depth = depth + 1,
                IsExpression = Expressions.Contains(entry.Key),
                IsData = node is not null && IsData(node),
                IsHeld = node is not null && IsHeld(node),
                IsRight = isRight,
                IsLeft = isLeft,
                IsCurrent = entry.IsLink ? IsCurrentIndex(owner, field, index) : node is not null && IsCurrent(node),
                Node = entry.IsLink ? null : entry.Key,
                Field = new QueryTreeRowField(owner.Key, field),
                Offset = position == 0 ? GetFieldOffset(owner, field) : null,
                Embed = Context.GetEmbed(owner.LayoutClass, field),
                IsCopy = Context.IsCopy(owner.LayoutClass, field)
            });
        }
    }

    private string? GetLinkField(TraceTreeSnapshotNode item, int row)
    {
        var fields = Children[item.Key].Where(c => !c.IsEmbedded && Anchors.GetValueOrDefault(c.Key, -1) == row)
                                       .Select(c => c.Field)
                                       .Concat(item.Links.Where(t => LinkAnchors.GetValueOrDefault((item.Key, t), -1) == row)
                                                         .Select(t => item.LinkFields.GetValueOrDefault(t)))
                                       .OfType<string>()
                                       .Distinct()
                                       .ToList();

        return fields.Count == 1 ? fields[0] : null;
    }

    private Action? GetClearEmbedAction(TraceTreeSnapshotNode item)
        => item.Field is { } field && Snapshots.TryGetValue(item.Parent, out var owner)
            ? Context.GetClearEmbed(owner.LayoutClass, field)
            : null;

    private QueryTreeWatch? GetMemberWatch(TraceTreeSnapshotNode member)
        => member.Field is { } field && Snapshots.TryGetValue(member.Parent, out var owner)
            ? Context.GetWatch(owner, field, member.Index)
            : null;

    private static bool IsMixedList(TraceTreeSnapshotNode owner, List<TraceTreeSnapshotNode> members, List<long> targets)
        => members.Exists(m => m.IsEmbedded)
           && members.TrueForAll(m => m.Index >= 0)
           && (members.Exists(m => !m.IsEmbedded) || targets.Exists(owner.LinkIndexes.ContainsKey));

    private static List<int> GetLinkIndexes(TraceTreeSnapshotNode owner, long target)
        => owner.LinkIndexes.TryGetValue(target, out var indexes) && indexes.Count > 0 ? indexes : [-1];

    private bool IsCurrent(TraceTreeSnapshotNode item)
        => item.IsCurrent || (Snapshots.TryGetValue(item.Parent, out var owner) && IsCurrentIndex(owner, item.Field, item.Index));

    private static bool IsCurrentIndex(TraceTreeSnapshotNode owner, string? field, int index)
        => index >= 0 && owner.CurrentList is { } list && list == field && owner.CurrentIndex == index;

    private void AddEmbedded(TraceTreeSnapshotNode snapshot,
                             int depth,
                             string? index,
                             string? name,
                             List<QueryTreeRow> rows,
                             bool isTableItem = false)
    {
        if (snapshot.IsNested)
        {
            AddNested(snapshot, index is null ? depth + 1 : depth, index, name, rows);

            return;
        }

        var row = rows.Count;

        EmbeddedRows[snapshot.Key] = row;

        var created = CreateObjectRow(snapshot, depth, index, name);

        created.Offset = snapshot.Index < 0 ? GetMemberFieldOffset(snapshot, snapshot.Field) : null;

        created.IsCurrent = IsCurrent(snapshot);

        created.ClearEmbed = GetClearEmbedAction(snapshot);

        created.Watch = GetMemberWatch(snapshot);

        rows.Add(created);

        var boxed = isTableItem && Children[snapshot.Key].Where(c => c.IsEmbedded).ToList() is [var single] ? single.Key : (long?)null;

        foreach (var child in Children[snapshot.Key].OrderBy(c => !c.IsCall))
        {
            if (child.Key == boxed)
            {
                AddBoxed(child, row, depth + 1, rows);
            }
            else if (child.IsCall)
            {
                AddCall(child, depth + 1, rows);
            }
            else if (child.IsEmbedded)
            {
                AddEmbedded(child, depth + 1, null, null, rows);
            }
            else
            {
                Anchors[child.Key] = row;
            }
        }

        foreach (var target in snapshot.Links)
        {
            LinkAnchors[(snapshot.Key, target)] = row;
        }
    }

    private void AddCall(TraceTreeSnapshotNode call, int depth, List<QueryTreeRow> rows)
    {
        var first = rows.Count;

        AddEmbedded(call, depth, null, call.Field, rows);

        if (Context.GetCallColour(call) is not { } colour)
        {
            return;
        }

        foreach (var row in rows.Skip(first))
        {
            row.CallColour = colour;

            row.CallDepth = depth;
        }
    }

    private void AddNested(TraceTreeSnapshotNode snapshot, int depth, string? index, string? name, List<QueryTreeRow> rows)
    {
        var title = CreateObjectRow(snapshot, depth, index, snapshot.Title);

        title.Label = name ?? (index is null ? snapshot.Field : null) ?? string.Empty;

        title.Offset = snapshot.Index < 0 ? GetMemberFieldOffset(snapshot, snapshot.Field) : null;

        title.IsCurrent = IsCurrent(snapshot);

        title.ClearEmbed = GetClearEmbedAction(snapshot);

        title.Watch = GetMemberWatch(snapshot);

        if (index is not null)
        {
            title.Detail = title.Name;

            title.ValueName = null;

            title.IsElementTitle = true;
        }

        var inner = index is null ? depth : depth + 1;

        var nested = new SnapshotTreeRowPlan(this);

        var nestedRows = new List<QueryTreeRow> { title };

        nested.AddRows(snapshot, nestedRows, inner, 0);

        foreach (var row in nestedRows)
        {
            row.FieldMenu ??= title.FieldMenu;
        }

        var shift = 0;

        if (index is not null && nestedRows is [_])
        {
            var element = CreateObjectRow(snapshot, depth, index, null);

            element.IsCurrent = title.IsCurrent;

            element.ClearEmbed = title.ClearEmbed;

            element.Watch = title.Watch;

            element.FieldMenu ??= title.FieldMenu;

            nestedRows[0] = element;
        }
        else if (index is not null
                 && IsDeclaredClassTitle(snapshot)
                 && nestedRows is [_, { Label.Length: 0, CurrentCall: null } folded, ..]
                 && folded.Depth == inner)
        {
            folded.Label = index;

            folded.LabelOpen = title.Open;

            folded.LabelNode = snapshot.Key;

            folded.LabelFieldMenu = title.FieldMenu;

            folded.IsCurrent |= title.IsCurrent;

            folded.ClearEmbed ??= title.ClearEmbed;

            nestedRows.RemoveAt(0);

            shift = -1;
        }
        else if (index is not null
                 && IsDeclaredClassTitle(snapshot)
                 && nestedRows is [_, { Label.Length: > 0 } labelledElement, ..]
                 && QueryTreeRowLabel.GetFirstColumn(labelledElement) == inner)
        {
            var outer = new QueryTreeOuterLabel(index) { Node = snapshot.Key, Open = title.Open, FieldMenu = title.FieldMenu };

            labelledElement.OuterLabels = [.. labelledElement.OuterLabels, outer];

            labelledElement.IsCurrent |= title.IsCurrent;

            labelledElement.ClearEmbed ??= title.ClearEmbed;

            OuterLabels[snapshot.Key] = outer;

            nestedRows.RemoveAt(0);

            shift = -1;
        }
        else if (index is null && nestedRows is [_, { CurrentCall: null } display] && snapshot.Properties is [{ IsDisplay: true, Index: < 0 }])
        {
            display.Name = title.Label;

            display.Depth = depth - 1;

            display.Offset ??= title.Offset;

            display.IsCurrent |= title.IsCurrent;

            display.ClearEmbed ??= title.ClearEmbed;

            nestedRows.RemoveAt(0);

            shift = -1;
        }
        else if (index is null && nestedRows is [_])
        {
            title.Name = title.Label;

            title.Label = string.Empty;

            title.Depth = depth - 1;

            if (snapshot.IsEmpty && title.Detail != title.Name)
            {
                title.Detail = string.Empty;
            }
        }
        else if (index is null
                 && nestedRows is [_, { Label.Length: 0 } first, ..]
                 && first.Depth == depth
                 && (first.CurrentCall is null || (title.ToggleList is null && IsDeclaredClassTitle(snapshot))))
        {
            first.Label = title.Label;

            first.LabelOpen = title.Open;

            first.LabelNode = snapshot.Key;

            first.LabelFieldMenu = title.FieldMenu;

            first.Offset ??= title.Offset;

            first.IsCurrent |= title.IsCurrent;

            first.ClearEmbed ??= title.ClearEmbed;

            nestedRows.RemoveAt(0);

            shift = -1;
        }
        else if (index is null
                 && title.ToggleList is null
                 && IsDeclaredClassTitle(snapshot)
                 && nestedRows is [_, { Label.Length: > 0 } labelled, ..]
                 && QueryTreeRowLabel.GetFirstColumn(labelled) == depth)
        {
            var outer = new QueryTreeOuterLabel(title.Label) { Node = snapshot.Key, Open = title.Open, FieldMenu = title.FieldMenu };

            labelled.OuterLabels = [.. labelled.OuterLabels, outer];

            labelled.Offset ??= title.Offset;

            labelled.IsCurrent |= title.IsCurrent;

            labelled.ClearEmbed ??= title.ClearEmbed;

            OuterLabels[snapshot.Key] = outer;

            nestedRows.RemoveAt(0);

            shift = -1;
        }
        else
        {
            title.IsHeader = true;
        }

        var start = rows.Count;

        EmbeddedRows[snapshot.Key] = start;

        rows.AddRange(nestedRows);

        AddAnchors(Anchors, nested.Anchors, start, shift);

        AddAnchors(LinkAnchors, nested.LinkAnchors, start, shift);

        AddAnchors(EmbeddedRows, nested.EmbeddedRows, start, shift);

        AddAnchors(FieldRows, nested.FieldRows, start, shift);
    }

    private void AddBoxed(TraceTreeSnapshotNode snapshot, int title, int depth, List<QueryTreeRow> rows)
    {
        var titleRow = rows[title];

        titleRow.Detail = snapshot.Title;

        titleRow.ValueName = null;

        titleRow.IsBoxTitle = true;

        titleRow.ClearEmbed ??= GetClearEmbedAction(snapshot);

        var nested = new SnapshotTreeRowPlan(this);

        var boxRows = new List<QueryTreeRow> { titleRow };

        nested.AddRows(snapshot, boxRows, depth, 0);

        var fieldMenu = Context.CreateRow(snapshot, depth, null, null).FieldMenu;

        foreach (var row in boxRows.Skip(1))
        {
            row.FieldMenu ??= fieldMenu;
        }

        EmbeddedRows[snapshot.Key] = title;

        rows.AddRange(boxRows.Skip(1));

        AddAnchors(Anchors, nested.Anchors, title, 0);

        AddAnchors(LinkAnchors, nested.LinkAnchors, title, 0);

        AddAnchors(EmbeddedRows, nested.EmbeddedRows, title, 0);

        AddAnchors(FieldRows, nested.FieldRows, title, 0);
    }

    private static bool IsDeclaredClassTitle(TraceTreeSnapshotNode snapshot)
        => snapshot is { IsDeclaredClass: true, Cells.Count: 0 }
           && snapshot.Title == snapshot.ObjectClass
           && (snapshot.Value is null || IsRecordValue(snapshot));

    private static bool IsRecordValue(TraceTreeSnapshotNode snapshot)
        => snapshot.Properties.Exists(p => p is { ValueType: TraceTreeValueType.Record, Index: < 0 } && p.Value == snapshot.Value);

    private static void AddAnchors<TKey>(Dictionary<TKey, int> anchors, Dictionary<TKey, int> nested, int start, int shift)
        where TKey : notnull
    {
        foreach (var (key, row) in nested)
        {
            anchors[key] = row < 0 ? row : start + Math.Max(row + shift, 0);
        }
    }

    private readonly record struct ListEntry(int Index, long Key, bool IsLink);

    private sealed record RowContext(Func<TraceTreeSnapshotNode, int, string?, string?, QueryTreeRow> CreateRow,
                                     Func<TraceTreeSnapshotNode, string?> GetOperatorName,
                                     IReadOnlySet<(long Owner, string Field)> ToggledLists,
                                     Action<long, string>? ToggleList,
                                     Func<ulong, Action?> GetOpen,
                                     bool IsOffsetVisible,
                                     Func<PageAddress, Action?> GetOpenPage,
                                     Func<string, string, Action?> GetEmbed,
                                     Func<string, string, Action?> GetClearEmbed,
                                     Func<TraceTreeSnapshotNode, string, int, QueryTreeWatch?> GetWatch,
                                     Func<TraceTreeSnapshotNode, QueryTreeCurrentCall?> GetCurrentCall,
                                     Func<string, string, bool> IsCopy,
                                     Func<TraceTreeSnapshotNode, Color?> GetCallColour,
                                     Func<string, string, bool> IsRight,
                                     Func<string, string, int?> GetOrdinal,
                                     Func<string, string, bool> IsLeft);
}
