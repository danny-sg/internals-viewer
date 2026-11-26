using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeExpander(CompilationTreeCollapse collapse,
                                              ILookup<long, int> rows,
                                              ILookup<(long Node, int Row), long> anchored,
                                              IReadOnlySet<(long Node, int Row)> collapsedByDefault)
{
    private CompilationTreeCollapse Collapse { get; } = collapse;

    private ILookup<long, int> Rows { get; } = rows;

    private ILookup<(long Node, int Row), long> Anchored { get; } = anchored;

    private IReadOnlySet<(long Node, int Row)> CollapsedByDefault { get; } = collapsedByDefault;

    public bool HasToggles(long node) => Collapse.HasChildren(node) || Rows.Contains(node);

    public void SetNode(long node, bool isExpanded, HashSet<long> collapsedNodes, HashSet<(long Node, int Row)> toggledRows)
    {
        var nodes = Collapse.GetSubtree(node).ToList();

        Set(nodes, GetRows(nodes), isExpanded, collapsedNodes, toggledRows);
    }

    public void SetRow(long node, int row, bool isExpanded, HashSet<long> collapsedNodes, HashSet<(long Node, int Row)> toggledRows)
    {
        var nodes = Anchored[(node, row)].SelectMany(Collapse.GetSubtree).ToList();

        Set(nodes, [(node, row), .. GetRows(nodes)], isExpanded, collapsedNodes, toggledRows);
    }

    private List<(long Node, int Row)> GetRows(List<long> nodes) => [.. nodes.SelectMany(n => Rows[n].Select(r => (n, r)))];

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
