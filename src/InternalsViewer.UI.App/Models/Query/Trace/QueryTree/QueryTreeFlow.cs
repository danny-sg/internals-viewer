using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree.Enums;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed class QueryTreeFlow
{
    public QueryTreeFlow(List<QueryTreeNode> nodes, QueryTreeLineage lineage)
    {
        Lineage = lineage;

        var flows = lineage.GetNodeFlows(nodes);

        Pairs = [.. flows, .. flows.Select(f => (f.To, f.From))];

        HashSet<(long From, long To)> flowing = lineage.Flowing.Count == 0 ? [] : lineage.GetFlowingNodeFlows(nodes);

        FlowingPairs = [.. flowing, .. flowing.Select(f => (f.To, f.From))];

        foreach (var (from, to) in flows)
        {
            if (!Next.TryGetValue(from, out var next))
            {
                next = [];

                Next[from] = next;
            }

            next.Add(to);
        }

        var keys = nodes.Select(n => n.Id).ToHashSet();

        foreach (var node in nodes)
        {
            Held[node.Id] = [.. node.Rows.Select(r => r.Node).OfType<long>().Where(n => n != node.Id && keys.Contains(n)).Distinct()];
        }
    }

    public static QueryTreeFlow Empty { get; } = new([], QueryTreeLineage.Empty);

    public bool HasData => Pairs.Count > 0;

    private QueryTreeLineage Lineage { get; }

    private bool HasLineage => Lineage.Sources.Count > 0 || Lineage.Via.Count > 0;

    private HashSet<(long, long)> Pairs { get; }

    private HashSet<(long, long)> FlowingPairs { get; }

    private Dictionary<long, List<long>> Next { get; } = [];

    private Dictionary<long, List<long>> Held { get; } = [];

    private Dictionary<long, HashSet<long>> Reached { get; } = [];

    private Dictionary<(long, long), QueryTreeArrow> Arrows { get; } = [];

    public bool IsData(long source, long target) => Pairs.Contains((source, target));

    public bool IsFlowing(long source, long target) => FlowingPairs.Contains((source, target));

    public QueryTreeArrow GetArrow(long source, long target, long? from = null, long? to = null, bool hasArrow = false)
    {
        var arrow = HasLineage ? GetNodeArrow(from, to) : QueryTreeArrow.None;

        if (HasLineage && arrow == QueryTreeArrow.None && !Arrows.TryGetValue((source, target), out arrow))
        {
            arrow = FindArrow(source, target);

            Arrows[(source, target)] = arrow;
        }

        return arrow == QueryTreeArrow.None && hasArrow ? QueryTreeArrow.Target : arrow;
    }

    private QueryTreeArrow GetNodeArrow(long? from, long? to)
        => (from, to) switch
        {
            ({ } start, { } end) when start != end && IsUpstream(start, end) => QueryTreeArrow.Target,
            ({ } start, { } end) when start != end && IsUpstream(end, start) => QueryTreeArrow.Source,
            _ => QueryTreeArrow.None
        };

    private bool IsUpstream(long node, long of)
        => (Lineage.Sources.GetValueOrDefault(of)?.Contains(node) ?? false) || (Lineage.Via.GetValueOrDefault(of)?.Contains(node) ?? false);

    private QueryTreeArrow FindArrow(long source, long target)
    {
        if (Reaches(source, target))
        {
            return QueryTreeArrow.Target;
        }

        if (Reaches(target, source))
        {
            return QueryTreeArrow.Source;
        }

        var sourceHeld = Held.GetValueOrDefault(source) ?? [];

        var targetHeld = Held.GetValueOrDefault(target) ?? [];

        if (sourceHeld.Exists(n => n != target && Reaches(target, n)) || targetHeld.Exists(n => n != source && Reaches(n, source)))
        {
            return QueryTreeArrow.Source;
        }

        if (sourceHeld.Exists(n => n != target && Reaches(n, target)) || targetHeld.Exists(n => n != source && Reaches(source, n)))
        {
            return QueryTreeArrow.Target;
        }

        return QueryTreeArrow.None;
    }

    private bool Reaches(long from, long to) => from != to && GetReached(from).Contains(to);

    private HashSet<long> GetReached(long from)
    {
        if (Reached.TryGetValue(from, out var reached))
        {
            return reached;
        }

        reached = [];

        var pending = new Stack<long>();

        pending.Push(from);

        while (pending.TryPop(out var node))
        {
            foreach (var next in Next.GetValueOrDefault(node) ?? [])
            {
                if (reached.Add(next))
                {
                    pending.Push(next);
                }
            }
        }

        Reached[from] = reached;

        return reached;
    }
}
