using System.Collections.Generic;
using System.Linq;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Compilation;

internal sealed class CompilationTreeExpander(CompilationTreeFolding folding,
                                              ILookup<long, int> rows,
                                              ILookup<(long Node, int Row), long> anchored,
                                              IReadOnlySet<(long Node, int Row)> folded)
{
    private CompilationTreeFolding Folding { get; } = folding;

    private ILookup<long, int> Rows { get; } = rows;

    private ILookup<(long Node, int Row), long> Anchored { get; } = anchored;

    private IReadOnlySet<(long Node, int Row)> Folded { get; } = folded;

    public bool HasToggles(long node) => Folding.HasChildren(node) || Rows.Contains(node);

    public void SetNode(long node, bool isExpanded, HashSet<long> collapsedNodes, HashSet<(long Node, int Row)> toggledRows)
    {
        var nodes = Folding.GetSubtree(node).ToList();

        Set(nodes, GetRows(nodes), isExpanded, collapsedNodes, toggledRows);
    }

    public void SetRow(long node, int row, bool isExpanded, HashSet<long> collapsedNodes, HashSet<(long Node, int Row)> toggledRows)
    {
        var nodes = Anchored[(node, row)].SelectMany(Folding.GetSubtree).ToList();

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
            collapsedNodes.UnionWith(nodes.Where(Folding.HasChildren));
        }

        foreach (var row in rows)
        {
            if (Folded.Contains(row) == isExpanded)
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
