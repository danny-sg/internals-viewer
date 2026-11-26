using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeCollapse
{
    private CompilationTreeCollapse(Dictionary<long, CompilationTreeCollapseItem> items,
                                   Dictionary<long, List<long>> children,
                                   HashSet<long> visible,
                                   IReadOnlySet<long> collapsed)
    {
        Items = items;

        Children = children;

        Visible = visible;

        Collapsed = collapsed;
    }

    private Dictionary<long, CompilationTreeCollapseItem> Items { get; }

    private Dictionary<long, List<long>> Children { get; }

    private HashSet<long> Visible { get; }

    private IReadOnlySet<long> Collapsed { get; }

    public static CompilationTreeCollapse Build(IReadOnlyList<CompilationTreeCollapseItem> items,
                                               IReadOnlySet<long> collapsed,
                                               IReadOnlySet<long>? hidden = null)
    {
        var byNode = items.ToDictionary(i => i.Node);

        var children = items.ToDictionary(i => i.Node, _ => new List<long>());

        var roots = new List<long>();

        foreach (var item in items)
        {
            if (item.Parent != item.Node && children.TryGetValue(item.Parent, out var siblings))
            {
                siblings.Add(item.Node);
            }
            else
            {
                roots.Add(item.Node);
            }
        }

        var visible = new HashSet<long>();

        var pending = new Stack<long>(roots);

        while (pending.TryPop(out var node))
        {
            if (!visible.Add(node) || collapsed.Contains(node))
            {
                continue;
            }

            foreach (var child in children[node])
            {
                if (hidden?.Contains(child) != true)
                {
                    pending.Push(child);
                }
            }
        }

        return new CompilationTreeCollapse(byNode, children, visible, collapsed);
    }

    public static (HashSet<long> Inside, Dictionary<long, long> Moved) GetContainerCollapse(
        IReadOnlyList<(long Node, long Parent, bool IsRoot)> boxes,
        IReadOnlySet<long> collapsedContainers)
    {
        var inside = new HashSet<long>();

        var moved = new Dictionary<long, long>();

        if (collapsedContainers.Count == 0)
        {
            return (inside, moved);
        }

        var byNode = new Dictionary<long, (long Node, long Parent, bool IsRoot)>();

        foreach (var box in boxes)
        {
            byNode.TryAdd(box.Node, box);
        }

        foreach (var box in boxes)
        {
            var isCrossed = false;

            var parent = box.Parent;

            for (var step = 0; step < boxes.Count && byNode.TryGetValue(parent, out var above); step++)
            {
                if (above.IsRoot)
                {
                    if (!collapsedContainers.Contains(above.Node))
                    {
                        break;
                    }

                    if (!box.IsRoot)
                    {
                        inside.Add(box.Node);
                    }
                    else if (isCrossed)
                    {
                        moved[box.Node] = above.Node;
                    }

                    break;
                }

                isCrossed = true;

                parent = above.Parent;
            }
        }

        return (inside, moved);
    }

    public bool IsVisible(long node) => Visible.Contains(node);

    public bool HasChildren(long node) => Children.TryGetValue(node, out var children) && children.Count > 0;

    public bool IsCollapsed(long node) => Collapsed.Contains(node) && HasChildren(node);

    public bool HasNewInside(long node)
        => Children.TryGetValue(node, out var children) && children.Exists(c => Items[c].IsNew || HasNewInside(c));

    public IEnumerable<long> GetSubtree(long node)
    {
        var seen = new HashSet<long>();

        var pending = new Stack<long>([node]);

        while (pending.TryPop(out var current))
        {
            if (!seen.Add(current))
            {
                continue;
            }

            yield return current;

            foreach (var child in Children.GetValueOrDefault(current) ?? [])
            {
                pending.Push(child);
            }
        }
    }
}
