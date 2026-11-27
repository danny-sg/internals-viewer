using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Compilation;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeRowPlan
{
    private const int HeaderRow = -1;

    private CompilationTreeRowPlan(IReadOnlyList<TraceCompileSnapshotNode> nodes,
                                   Func<TraceCompileSnapshotNode, int, string?, string?, CompilationTreeRow> createRow,
                                   Func<TraceCompileSnapshotNode, string?>? getOperatorName,
                                   IReadOnlySet<(long Owner, string Field)>? toggledLists,
                                   Action<long, string>? toggleList,
                                   Func<ulong, Action?>? getOpen)
    {
        ToggledLists = toggledLists ?? new HashSet<(long Owner, string Field)>();

        GetOpen = getOpen ?? (_ => null);

        ToggleList = toggleList;

        Children = nodes.Where(n => n.Parent != n.Key).ToLookup(n => n.Parent);

        Titles = nodes.DistinctBy(n => n.Key).ToDictionary(n => n.Key, n => n.Title);

        Expressions = [.. nodes.Where(n => n.Type == TraceCompileNodeType.CompiledExpression)
                               .SelectMany(n => n.IsWrapped || n.IsOwned ? [n.Key, n.Parent] : new[] { n.Key })];

        CreateRow = createRow;

        GetOperatorName = getOperatorName ?? (_ => null);
    }

    public Dictionary<long, List<CompilationTreeRow>> Rows { get; } = [];

    public Dictionary<long, int> Anchors { get; } = [];

    public Dictionary<(long Source, long Target), int> LinkAnchors { get; } = [];

    public Dictionary<long, int> EmbeddedRows { get; } = [];

    private ILookup<long, TraceCompileSnapshotNode> Children { get; }

    private Dictionary<long, string> Titles { get; }

    private HashSet<long> Expressions { get; }

    private Func<TraceCompileSnapshotNode, int, string?, string?, CompilationTreeRow> CreateRow { get; }

    private Func<TraceCompileSnapshotNode, string?> GetOperatorName { get; }

    private IReadOnlySet<(long Owner, string Field)> ToggledLists { get; }

    private Action<long, string>? ToggleList { get; }

    private Func<ulong, Action?> GetOpen { get; }

    public static CompilationTreeRowPlan Build(IReadOnlyList<TraceCompileSnapshotNode> nodes,
                                               Func<TraceCompileSnapshotNode, int, string?, string?, CompilationTreeRow> createRow,
                                               Func<TraceCompileSnapshotNode, string?>? getOperatorName = null,
                                               IReadOnlySet<(long Owner, string Field)>? toggledLists = null,
                                               Action<long, string>? toggleList = null,
                                               Func<ulong, Action?>? getOpen = null)
    {
        var plan = new CompilationTreeRowPlan(nodes, createRow, getOperatorName, toggledLists, toggleList, getOpen);

        foreach (var box in nodes.Where(n => !IsEmbedded(n)))
        {
            var rows = new List<CompilationTreeRow>();

            plan.Rows[box.Key] = rows;

            rows.AddRange(box.Properties.Select(p => new CompilationTreeRow
            {
                Name = p.IsValue ? string.Empty : p.Name,
                Detail = p.Value,
                IsData = p.IsData,
                IsHeld = p.IsHeld,
                IsValue = p.IsValue,
                IsAddress = p.Address is not null,
                Open = p.Address is > 0 and var address ? plan.GetOpen(address) : null,
                Node = box.Key
            }));

            plan.AddFields(box, rows, 0, HeaderRow);
        }

        return plan;
    }

    internal static bool IsData(TraceCompileSnapshotNode node) => node.IsData && node.Detail == node.Value;

    internal static bool IsHeld(TraceCompileSnapshotNode node) => node.IsHeld && (IsData(node) || !node.IsData);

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

    private static bool IsEmbedded(TraceCompileSnapshotNode node) => node.Type == TraceCompileNodeType.EmbeddedObject;

    private static bool IsContainerField(TraceCompileSnapshotNode owner, List<TraceCompileSnapshotNode> children, string? field)
        => owner.Container is { } container && children.Exists(c => c.Field == field && !c.IsWrapped && c.Container == container);

    private static string? GetIndex(TraceCompileSnapshotNode node)
        => node.Index >= 0 ? node.Index.ToString(CultureInfo.InvariantCulture) : null;

    private void AddFields(TraceCompileSnapshotNode owner, List<CompilationTreeRow> rows, int depth, int anchor)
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
                AddItems(members.OrderBy(m => m.Index), depth, rows);

                AddTargets(owner, field, [], targets, rows, depth);
            }
            else
            {
                var embedded = members.Where(IsEmbedded).ToList();

                if (embedded is [{ Index: < 0 } single])
                {
                    AddEmbedded(single, depth, null, field, rows);
                }
                else if (embedded.Count > 0 && embedded[0].Headings.Count > 0)
                {
                    rows.Add(new CompilationTreeRow
                    {
                        Name = field,
                        Depth = depth,
                        Headings = embedded[0].Headings,
                        FieldMenu = CreateRow(embedded[0], depth + 1, null, null).FieldMenu
                    });

                    AddItems(embedded.OrderBy(m => m.Index), depth + 1, rows);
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
                            List<CompilationTreeRow> rows,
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

    private void AddItems(IEnumerable<TraceCompileSnapshotNode> items, int depth, List<CompilationTreeRow> rows)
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

                rows.Add(new CompilationTreeRow
                {
                    Index = GetIndex(item) ?? string.Empty,
                    Name = item.Title,
                    Detail = item.Detail,
                    Depth = depth,
                    IsData = IsData(item),
                    IsHeld = IsHeld(item),
                    Node = item.Key
                });
            }
        }
    }

    private void AddLabelledItems(TraceCompileSnapshotNode owner,
                                  string field,
                                  List<TraceCompileSnapshotNode> items,
                                  int depth,
                                  List<CompilationTreeRow> rows)
    {
        var first = rows.Count;

        var isCollapsed = items[0].IsCollapsed != ToggledLists.Contains((owner.Key, field));

        if (isCollapsed)
        {
            var count = GetCountText(field, items.Count);

            rows.Add(new CompilationTreeRow { Name = count, Detail = count, Depth = depth + 1 });
        }
        else
        {
            AddItems(items.OrderBy(m => m.Index), depth + 1, rows);
        }

        rows[first].Label = field;

        rows[first].IsListCollapsed = isCollapsed;

        rows[first].ToggleList = ToggleList is { } toggle ? () => toggle(owner.Key, field) : null;
    }

    private void AddTargets(TraceCompileSnapshotNode owner,
                            string field,
                            List<TraceCompileSnapshotNode> members,
                            List<long> targets,
                            List<CompilationTreeRow> rows,
                            int depth)
    {
        foreach (var wrapped in members.Where(m => m.IsWrapped))
        {
            Anchors[wrapped.Key] = HeaderRow;
        }

        members = [.. members.Where(m => !m.IsWrapped)];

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

        var detail = members is [{ IsNameOnly: true }]
            ? field
            : members.FirstOrDefault()?.Title
              ?? linkValue
              ?? Titles.GetValueOrDefault(targets[0], string.Empty);

        rows.Add(new CompilationTreeRow
        {
            Name = field,
            Detail = detail,
            Depth = depth,
            IsExpression = members.Exists(m => Expressions.Contains(m.Key)) || targets.Exists(Expressions.Contains),
            IsData = linkValue is not null && detail == linkValue,
            Node = members.FirstOrDefault()?.Key ?? (linkValue is not null ? owner.Key : null)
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
                         List<CompilationTreeRow> rows,
                         int depth)
    {
        var position = 0;

        foreach (var member in members.OrderBy(m => m.Index < 0 ? int.MaxValue : m.Index))
        {
            Anchors[member.Key] = rows.Count;

            rows.Add(new CompilationTreeRow
            {
                Index = (member.Index >= 0 ? member.Index : position).ToString(CultureInfo.InvariantCulture),
                Label = position == 0 ? field : string.Empty,
                Name = member.Title,
                Detail = member.Detail.Length > 0 ? member.Detail : GetOperatorName(member) ?? string.Empty,
                Depth = depth + 1,
                IsExpression = Expressions.Contains(member.Key),
                IsData = IsData(member),
                IsHeld = IsHeld(member),
                Node = member.Key
            });

            position++;
        }

        foreach (var target in targets)
        {
            LinkAnchors[(owner.Key, target)] = rows.Count;

            rows.Add(new CompilationTreeRow
            {
                Index = position.ToString(CultureInfo.InvariantCulture),
                Label = position == 0 ? field : string.Empty,
                Name = Titles.GetValueOrDefault(target, string.Empty),
                Depth = depth + 1,
                IsExpression = Expressions.Contains(target)
            });

            position++;
        }
    }

    private void AddEmbedded(TraceCompileSnapshotNode node, int depth, string? index, string? name, List<CompilationTreeRow> rows)
    {
        var row = rows.Count;

        EmbeddedRows[node.Key] = row;

        rows.Add(CreateRow(node, depth, index, name));

        if (node.IsNested)
        {
            rows.AddRange(node.Properties.Select(p => new CompilationTreeRow
            {
                Name = p.IsValue ? string.Empty : p.Name,
                Detail = p.Value,
                Depth = depth + 1,
                IsData = p.IsData,
                IsHeld = p.IsHeld,
                IsValue = p.IsValue,
                IsAddress = p.Address is not null,
                Open = p.Address is > 0 and var address ? GetOpen(address) : null,
                Node = node.Key
            }));

            AddFields(node, rows, depth + 1, row);

            return;
        }

        foreach (var child in Children[node.Key])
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

        foreach (var target in node.Links)
        {
            LinkAnchors[(node.Key, target)] = row;
        }
    }
}
