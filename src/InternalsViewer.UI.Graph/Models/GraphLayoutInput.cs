using InternalsViewer.UI.Graph.Models.Enums;

namespace InternalsViewer.UI.Graph.Models;

public sealed partial record GraphLayoutInput(List<GraphItem> Items, List<GraphLink> Links, GraphDirection Direction, GraphFlow Flow)
{
    internal List<GraphItem> CopyItems()
    {
        var copies = new Dictionary<GraphNode, GraphNode>();

        return [.. Items.Select(i => i with { Node = GetCopy(i.Node) })];

        GraphNode GetCopy(GraphNode node)
        {
            if (!copies.TryGetValue(node, out var copy))
            {
                copy = node.Copy();

                copies.Add(node, copy);
            }

            return copy;
        }
    }
}
