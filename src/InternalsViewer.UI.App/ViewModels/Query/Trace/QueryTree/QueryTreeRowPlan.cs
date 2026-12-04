using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeRowPlan
{
    private const int HeaderRow = -1;

    private QueryTreeRowPlan(IReadOnlyList<TraceCompileSnapshotNode> snapshots,
                             Func<TraceCompileSnapshotNode, int, string?, string?, QueryTreeRow> createRow,
                             Func<TraceCompileSnapshotNode, string?>? getOperatorName,
                             IReadOnlySet<(long Owner, string Field)>? toggledLists,
                             Action<long, string>? toggleList,
                             Func<ulong, Action?>? getOpen,
                             bool isOffsetVisible)
    {
        IsOffsetVisible = isOffsetVisible;

        Snapshots = snapshots.DistinctBy(n => n.Key).ToDictionary(n => n.Key);

        ToggledLists = toggledLists ?? new HashSet<(long Owner, string Field)>();

        GetOpen = getOpen ?? (_ => null);

        ToggleList = toggleList;

        Children = snapshots.Where(n => n.Parent != n.Key).ToLookup(n => n.Parent);

        Titles = snapshots.DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Title);

        Expressions = [.. snapshots.Where(n => n.Type == TraceCompileNodeType.CompiledExpression)
                                   .SelectMany(n => n.IsOwned ? [n.Key, n.Parent] : new[] { n.Key })];

        CreateRow = createRow;

        GetOperatorName = getOperatorName ?? (_ => null);
    }

    public Dictionary<long, List<QueryTreeRow>> Rows { get; } = [];

    public Dictionary<long, int> Anchors { get; } = [];

    public Dictionary<(long Source, long Target), int> LinkAnchors { get; } = [];

    public Dictionary<long, int> EmbeddedRows { get; } = [];

    private bool IsOffsetVisible { get; }

    private Dictionary<long, TraceCompileSnapshotNode> Snapshots { get; }

    private ILookup<long, TraceCompileSnapshotNode> Children { get; }

    private Dictionary<long, string> Titles { get; }

    private HashSet<long> Expressions { get; }

    private Func<TraceCompileSnapshotNode, int, string?, string?, QueryTreeRow> CreateRow { get; }

    private Func<TraceCompileSnapshotNode, string?> GetOperatorName { get; }

    private IReadOnlySet<(long Owner, string Field)> ToggledLists { get; }

    private Action<long, string>? ToggleList { get; }

    private Func<ulong, Action?> GetOpen { get; }

    public static QueryTreeRowPlan Build(IReadOnlyList<TraceCompileSnapshotNode> snapshots,
                                         Func<TraceCompileSnapshotNode, int, string?, string?, QueryTreeRow> createRow,
                                         Func<TraceCompileSnapshotNode, string?>? getOperatorName = null,
                                         IReadOnlySet<(long Owner, string Field)>? toggledLists = null,
                                         Action<long, string>? toggleList = null,
                                         Func<ulong, Action?>? getOpen = null,
                                         bool isOffsetVisible = false)
    {
        var plan = new QueryTreeRowPlan(snapshots, createRow, getOperatorName, toggledLists, toggleList, getOpen, isOffsetVisible);

        foreach (var snapshot in snapshots.Where(n => !IsEmbedded(n)))
        {
            var rows = new List<QueryTreeRow>();

            plan.Rows[snapshot.Key] = rows;

            plan.AddProperties(snapshot, rows, 0);

            plan.AddFields(snapshot, rows, 0, HeaderRow);
        }

        return plan;
    }

    internal static bool IsData(TraceCompileSnapshotNode snapshot) => snapshot.IsData && snapshot.Detail == snapshot.Value;

    internal static bool IsHeld(TraceCompileSnapshotNode snapshot) => snapshot.IsHeld && (IsData(snapshot) || !snapshot.IsData);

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

    private static bool IsEmbedded(TraceCompileSnapshotNode snapshot) => snapshot.Type == TraceCompileNodeType.EmbeddedObject;

    private int? GetFieldOffset(TraceCompileSnapshotNode owner, string? field)
        => IsOffsetVisible && field is not null && owner.FieldOffsets.TryGetValue(field, out var offset) ? offset : null;

    private int? GetMemberFieldOffset(TraceCompileSnapshotNode member, string? field)
        => Snapshots.TryGetValue(member.Parent, out var owner) ? GetFieldOffset(owner, field) : null;

    private static bool IsContainerField(TraceCompileSnapshotNode owner, List<TraceCompileSnapshotNode> children, string? field)
        => owner.Container is { } container && children.Exists(c => c.Field == field && c.Container == container);

    private static string? GetIndex(TraceCompileSnapshotNode snapshot)
        => snapshot.Index >= 0 ? snapshot.Index.ToString(CultureInfo.InvariantCulture) : null;

    private static string GetListDetail(TraceCompileSnapshotNode item) => item.Detail == item.Field ? string.Empty : item.Detail;

    private static List<string> GetHeadings(List<TraceCompileSnapshotNode> items)
    {
        if (items[0].Headings.Count > 0)
        {
            return [.. items[0].Headings];
        }

        var cells = items.SelectMany(i => i.Cells.Select(c => c.Name)).Distinct().ToList();

        var hasDetail = items.Exists(i => GetListDetail(i).Length > 0);

        if ((hasDetail ? 1 : 0) + cells.Count < 2)
        {
            return [];
        }

        var isValue = items.Exists(i => i.Value is not null && i.Detail == i.Value);

        return [string.Empty, isValue ? TraceCompileFields.ValueField : string.Empty, .. cells];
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

    private static void AlignCells(List<QueryTreeRow> rows, int first, List<TraceCompileSnapshotNode> items, List<string> headings)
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

    private void AddProperties(TraceCompileSnapshotNode snapshot, List<QueryTreeRow> rows, int depth)
    {
        string? list = null;

        foreach (var property in snapshot.Properties)
        {
            var isElement = property.Index >= 0;

            var isFirst = isElement && list != property.Name;

            list = isElement ? property.Name : null;

            rows.Add(new QueryTreeRow
            {
                Index = isElement ? property.Index.ToString(CultureInfo.InvariantCulture) : string.Empty,
                Label = isFirst ? property.Name : string.Empty,
                Name = property.IsValue || isElement ? string.Empty : property.Name,
                Detail = property.Value,
                Depth = isElement ? depth + 1 : depth,
                IsData = property.IsData,
                IsHeld = property.IsHeld,
                IsValue = property.IsValue,
                IsAddress = property.Address is not null,
                IsId = property.IsId,
                Open = property.Address is > 0 and var address ? GetOpen(address) : null,
                Node = snapshot.Key,
                Offset = isElement && !isFirst ? null : GetFieldOffset(snapshot, property.Name)
            });
        }
    }

    private void AddFields(TraceCompileSnapshotNode owner, List<QueryTreeRow> rows, int depth, int anchor)
    {
        var children = Children[owner.Key].ToList();

        var fields = children.Select(c => c.Field)
                             .Concat(owner.Links.Select(t => owner.LinkFields.GetValueOrDefault(t)))
                             .Distinct()
                             .OrderBy(f => IsContainerField(owner, children, f) ? 1 : 0)
                             .ToList();

        foreach (var field in fields)
        {
            var members = children.Where(c => c.Field == field).ToList();

            var targets = owner.Links.Where(t => owner.LinkFields.GetValueOrDefault(t) == field).ToList();

            if (field is null)
            {
                AddUnnamed(owner, members, targets, rows, depth, anchor);
            }
            else if (owner.IsList && members.Count > 0 && members.TrueForAll(m => m.Index >= 0))
            {
                if (members.TrueForAll(IsEmbedded) && GetHeadings(members) is { Count: > 0 } headings)
                {
                    AddTable(string.Empty, members, headings, depth, rows);
                }
                else
                {
                    AddItems(members.OrderBy(m => m.Index), depth, rows);
                }

                AddTargets(owner, field, [], targets, rows, depth);
            }
            else
            {
                var embedded = members.Where(IsEmbedded).ToList();

                if (embedded is [{ Index: < 0 } single])
                {
                    AddEmbedded(single, depth, null, field, rows);
                }
                else if (embedded.Count > 0 && !IsListCollapsed(owner, field, embedded) && GetHeadings(embedded) is { Count: > 0 } headings)
                {
                    var first = rows.Count + 1;

                    AddTable(field, embedded, headings, depth, rows);

                    rows[first].ToggleList = ToggleList is { } toggle ? () => toggle(owner.Key, field) : null;
                }
                else if (embedded.Count > 0)
                {
                    AddLabelledItems(owner, field, embedded, depth, rows);
                }

                AddTargets(owner, field, [.. members.Where(m => !IsEmbedded(m))], targets, rows, depth);
            }
        }
    }

    private void AddUnnamed(TraceCompileSnapshotNode owner,
                            List<TraceCompileSnapshotNode> members,
                            List<long> targets,
                            List<QueryTreeRow> rows,
                            int depth,
                            int anchor)
    {
        foreach (var member in members)
        {
            if (IsEmbedded(member))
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

    private void AddItems(IEnumerable<TraceCompileSnapshotNode> items, int depth, List<QueryTreeRow> rows)
    {
        foreach (var item in items)
        {
            if (IsEmbedded(item))
            {
                AddEmbedded(item, depth, GetIndex(item), null, rows);
            }
            else
            {
                Anchors[item.Key] = rows.Count;

                rows.Add(new QueryTreeRow
                {
                    Index = GetIndex(item) ?? string.Empty,
                    Name = item.Title,
                    Detail = item.Detail,
                    Depth = depth,
                    IsData = IsData(item),
                    IsHeld = IsHeld(item),
                    IsRight = item.IsRight,
                    IsCurrent = item.IsCurrent,
                    Node = item.Key
                });
            }
        }
    }

    private bool IsListCollapsed(TraceCompileSnapshotNode owner, string field, List<TraceCompileSnapshotNode> items)
        => items[0].IsCollapsed != ToggledLists.Contains((owner.Key, field));

    private void AddTable(string name, List<TraceCompileSnapshotNode> items, List<string> headings, int depth, List<QueryTreeRow> rows)
    {
        rows.Add(new QueryTreeRow
        {
            Name = name,
            Depth = depth,
            Headings = headings,
            FieldMenu = CreateRow(items[0], depth + 1, null, null).FieldMenu,
            Offset = name.Length > 0 ? GetMemberFieldOffset(items[0], name) : null
        });

        var first = rows.Count;

        AddItems(items.OrderBy(m => m.Index), depth + 1, rows);

        ClearRepeatedField(rows, first, items[0].Field ?? string.Empty);

        if (items[0].Headings.Count == 0)
        {
            AlignCells(rows, first, items, headings);
        }
    }

    private void AddLabelledItems(TraceCompileSnapshotNode owner,
                                  string field,
                                  List<TraceCompileSnapshotNode> items,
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

        rows[first].Label = field;

        rows[first].Offset ??= GetFieldOffset(owner, field);

        rows[first].IsListCollapsed = isCollapsed;

        rows[first].ToggleList = ToggleList is { } toggle ? () => toggle(owner.Key, field) : null;
    }

    private void AddTargets(TraceCompileSnapshotNode owner,
                            string field,
                            List<TraceCompileSnapshotNode> members,
                            List<long> targets,
                            List<QueryTreeRow> rows,
                            int depth)
    {
        foreach (var header in members.Where(m => m.IsFromHeader))
        {
            Anchors[header.Key] = HeaderRow;
        }

        members = [.. members.Where(m => !m.IsFromHeader)];

        if (members.Count + targets.Count == 0)
        {
            return;
        }

        if (members.Count + targets.Count > 1)
        {
            AddList(owner, field, members, targets, rows, depth);

            return;
        }

        var row = rows.Count;

        var linkValue = members.Count == 0 ? owner.LinkValues.GetValueOrDefault(field) : null;

        var detail = members.FirstOrDefault()?.Title ?? linkValue ?? Titles.GetValueOrDefault(targets[0], string.Empty);

        rows.Add(new QueryTreeRow
        {
            Name = field,
            Detail = detail,
            Depth = depth,
            IsExpression = members.Exists(m => Expressions.Contains(m.Key)) || targets.Exists(Expressions.Contains),
            IsData = linkValue is not null && detail == linkValue,
            IsRight = members.Exists(m => m.IsRight),
            Node = members.FirstOrDefault()?.Key ?? (linkValue is not null ? owner.Key : null),
            Offset = GetFieldOffset(owner, field)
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

    private void AddList(TraceCompileSnapshotNode owner,
                         string field,
                         List<TraceCompileSnapshotNode> members,
                         List<long> targets,
                         List<QueryTreeRow> rows,
                         int depth)
    {
        var position = 0;

        var isRight = members.Exists(m => m.IsRight);

        foreach (var member in members.OrderBy(m => m.Index < 0 ? int.MaxValue : m.Index))
        {
            Anchors[member.Key] = rows.Count;

            rows.Add(new QueryTreeRow
            {
                Index = (member.Index >= 0 ? member.Index : position).ToString(CultureInfo.InvariantCulture),
                Label = position == 0 ? field : string.Empty,
                Name = member.Title,
                Detail = GetOperatorName(member) ?? GetListDetail(member),
                Depth = depth + 1,
                IsExpression = Expressions.Contains(member.Key),
                IsData = IsData(member),
                IsHeld = IsHeld(member),
                IsRight = isRight,
                IsCurrent = member.IsCurrent,
                Node = member.Key,
                Offset = position == 0 ? GetFieldOffset(owner, field) : null
            });

            position++;
        }

        foreach (var target in targets)
        {
            LinkAnchors[(owner.Key, target)] = rows.Count;

            rows.Add(new QueryTreeRow
            {
                Index = position.ToString(CultureInfo.InvariantCulture),
                Label = position == 0 ? field : string.Empty,
                Name = Titles.GetValueOrDefault(target, string.Empty),
                Depth = depth + 1,
                IsExpression = Expressions.Contains(target),
                IsRight = isRight,
                Offset = position == 0 ? GetFieldOffset(owner, field) : null
            });

            position++;
        }
    }

    private void AddEmbedded(TraceCompileSnapshotNode snapshot, int depth, string? index, string? name, List<QueryTreeRow> rows)
    {
        var row = rows.Count;

        EmbeddedRows[snapshot.Key] = row;

        var created = CreateRow(snapshot, depth, index, name);

        created.Offset = snapshot.Index < 0 ? GetMemberFieldOffset(snapshot, snapshot.Field) : null;

        rows.Add(created);

        if (snapshot.IsNested)
        {
            AddProperties(snapshot, rows, depth + 1);

            AddFields(snapshot, rows, depth + 1, row);

            return;
        }

        foreach (var child in Children[snapshot.Key])
        {
            if (IsEmbedded(child))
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
}
