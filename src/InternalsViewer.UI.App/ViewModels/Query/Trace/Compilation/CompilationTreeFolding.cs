using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeFolding
{
    private CompilationTreeFolding(Dictionary<long, CompilationTreeFoldItem> items,
                                   Dictionary<long, List<long>> children,
                                   HashSet<long> visible,
                                   IReadOnlySet<long> collapsed)
    {
        Items = items;

        Children = children;

        Visible = visible;

        Collapsed = collapsed;
    }

    private Dictionary<long, CompilationTreeFoldItem> Items { get; }

    private Dictionary<long, List<long>> Children { get; }

    private HashSet<long> Visible { get; }

    private IReadOnlySet<long> Collapsed { get; }

    public static CompilationTreeFolding Build(IReadOnlyList<CompilationTreeFoldItem> items,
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

        return new CompilationTreeFolding(byNode, children, visible, collapsed);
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
