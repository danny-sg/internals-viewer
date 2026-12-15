using System.Collections.Generic;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using InternalsViewer.UI.Graph.Layout;
using InternalsViewer.UI.Graph.Models;
using InternalsViewer.UI.Graph.Models.Enums;
using Microsoft.Extensions.Logging;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeLayoutInput(List<QueryTreeLayoutItem> items,
                                           int focus,
                                           List<GraphLink> links,
                                           GraphDirection direction,
                                           QueryTreeLineage lineage,
                                           bool hasData)
{
    public List<QueryTreeLayoutItem> Items { get; } = [.. items];

    public int Focus { get; } = focus;

    public List<GraphLink> Links { get; } = [.. links];

    public GraphDirection Direction { get; } = direction;

    public QueryTreeLineage Lineage { get; } = lineage;

    public bool HasData { get; } = hasData;

    public GraphLayoutInput? Graph { get; private set; }

    public QueryTreeScene Build(ILogger? logger = null, GraphSearchBuffer? buffer = null)
    {
        var scene = QueryTreeLayout.Build(Items, Focus, Links, Direction, Lineage, HasData, logger, buffer, out var graph);

        Graph = graph;

        return scene;
    }
}
