using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeExpander(QueryTreeCollapse collapse,
                                        ILookup<long, int> rows,
                                        IReadOnlySet<(long Node, int Row)> collapsedByDefault,
                                        Dictionary<long, bool> containers)
{
    private QueryTreeCollapse Collapse { get; } = collapse;

    private ILookup<long, int> Rows { get; } = rows;

    private IReadOnlySet<(long Node, int Row)> CollapsedByDefault { get; } = collapsedByDefault;

    private Dictionary<long, bool> Containers { get; } = containers;

    public bool HasToggles(long node) => Collapse.HasChildren(node) || Rows.Contains(node);

    public void SetNode(long node, bool isExpanded, HashSet<long> collapsedNodes, HashSet<(long Node, int Row)> toggledRows)
    {
        var nodes = Collapse.GetSubtree(node).ToList();

        Set(nodes, GetRows(nodes), isExpanded, collapsedNodes, toggledRows);
    }

    public void ExpandAll(HashSet<long> collapsedNodes, HashSet<(long Node, int Row)> toggledRows, HashSet<long> toggledContainers)
    {
        var nodes = Collapse.Nodes.ToList();

        Set(nodes, GetRows(nodes), true, collapsedNodes, toggledRows);

        SetContainers(true, toggledContainers);
    }

    public void CollapseContainers(HashSet<long> toggledContainers) => SetContainers(false, toggledContainers);

    private List<(long Node, int Row)> GetRows(List<long> nodes) => [.. nodes.SelectMany(n => Rows[n].Select(r => (n, r)))];

    private void SetContainers(bool isExpanded, HashSet<long> toggledContainers)
    {
        toggledContainers.ExceptWith(Containers.Keys);

        toggledContainers.UnionWith(Containers.Where(c => c.Value == isExpanded).Select(c => c.Key));
    }

    private void Set(List<long> nodes,
                     List<(long Node, int Row)> rows,
                     bool isExpanded,
                     HashSet<long> collapsedNodes,
                     HashSet<(long Node, int Row)> toggledRows)
    {
        if (isExpanded)
        {
            collapsedNodes.ExceptWith(nodes);
        }
        else
        {
            collapsedNodes.UnionWith(nodes.Where(Collapse.HasChildren));
        }

        foreach (var row in rows)
        {
            if (CollapsedByDefault.Contains(row) == isExpanded)
            {
                toggledRows.Add(row);
            }
            else
            {
                toggledRows.Remove(row);
            }
        }
    }
}
