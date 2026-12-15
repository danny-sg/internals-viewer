using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeValueRoute
{
    private QueryTreeValueRoute(List<long> starts, QueryTreeScene scene)
    {
        var route = scene.Lineage.GetRoute(starts);

        Starts = [.. starts];

        Route = route;

        NodesById = scene.NodesById;

        Boxes = scene.Nodes.Where(n => route.Contains(n.Id) || n.Rows.Any(r => r.Node is { } node && route.Contains(node)))
                           .Select(n => n.Id)
                           .ToHashSet();

        var feeding = scene.Lineage.GetFeeding(starts);

        Sourced = scene.Lineage.GetSourced(route.Except(feeding).ToHashSet(), scene.Nodes)
                               .Union(feeding.Where(route.Contains))
                               .Union(route.Where(n => scene.Lineage.HoldingOnlyNodes.Contains(n) && !starts.Contains(n)))
                               .ToHashSet();

        ActualBoxes = scene.Nodes.Where(n => IsActualNode(n.Id) || n.Rows.Any(r => r.Node is { } node && IsActualNode(node)))
                                 .Select(n => n.Id)
                                 .ToHashSet();

        Via = scene.Lineage.GetVia(route);

        Lineage = scene.Lineage;
    }

    public static QueryTreeValueRoute Empty { get; } = new([], QueryTreeScene.Empty);

    public IReadOnlySet<long> Route { get; }

    public IReadOnlySet<long> Boxes { get; }

    public IReadOnlySet<long> Sourced { get; }

    private HashSet<long> Starts { get; }

    private IReadOnlySet<long> ActualBoxes { get; }

    private Dictionary<long, QueryTreeNode> NodesById { get; }

    private IReadOnlySet<long> Via { get; }

    private QueryTreeLineage Lineage { get; }

    public static QueryTreeValueRoute Create(IEnumerable<long> starts, QueryTreeScene scene) => new([.. starts], scene);

    public bool IsOnRoute(GraphConnection connection)
        => IsOnRoute(connection.From, connection.Source)
           && IsOnRoute(connection.To, connection.Target)
           && !Lineage.IsIdle(connection);

    public bool IsCopyHit(GraphConnection connection) => connection.IsCopy && Starts.Contains(connection.From ?? connection.Source);

    public bool IsObjectLink(GraphConnection connection)
        => connection is { From: null, To: null } && NodesById.TryGetValue(connection.Target, out var node) && node.IsObjectLink;

    public bool IsActual(GraphConnection connection)
        => IsActualFrom(connection)
           && (connection.To is { } to && Route.Contains(to) ? IsActualNode(to) : ActualBoxes.Contains(connection.Target));

    public bool IsActualNode(long node) => Route.Contains(node) && !Sourced.Contains(node);

    private bool IsOnRoute(long? rowNode, long node)
        => rowNode is { } key ? Route.Contains(key) || Boxes.Contains(key) : Boxes.Contains(node);

    private bool IsActualFrom(GraphConnection connection)
    {
        if (connection.From is { } from && from != connection.Target && Route.Contains(from))
        {
            return IsActualNode(from);
        }

        if (NodesById.TryGetValue(connection.Source, out var node)
            && connection.Row >= 0
            && connection.Row < node.Rows.Count
            && node.Rows[connection.Row].Node is { } row)
        {
            if (row == connection.Target)
            {
                return Via.Contains(row) || IsActualNode(connection.Source);
            }

            if (Route.Contains(row))
            {
                return IsActualNode(row);
            }
        }

        return ActualBoxes.Contains(connection.Source);
    }
}
