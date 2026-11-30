using InternalsViewer.Query;
using InternalsViewer.Query.Events;
using InternalsViewer.Query.Events.Reads;
using InternalsViewer.Query.Interfaces.Events;

namespace InternalsViewer.Mcp.Documents;

public sealed class EventIndex
{
    public EventIndex(QueryResult result)
    {
        TopLevel = new HashSet<EngineEvent>(result.EngineEvents, ReferenceEqualityComparer.Instance);

        foreach (var engineEvent in result.EngineEvents)
        {
            Add(engineEvent);
        }

        Folded = FindFolded();
    }

    public int Count => Events.Count;

    private Lock Sync { get; } = new();

    private Dictionary<EngineEvent, int> Ids { get; } = new(ReferenceEqualityComparer.Instance);

    private List<EngineEvent> Events { get; } = [];

    private HashSet<EngineEvent> TopLevel { get; }

    // Events reachable only through a FoldedFrom link (and what hangs off them): the End event a collapser folded into its Begin.
    // The Begin already carries the pair's duration, so a summary that counts both counts the interval twice.
    private HashSet<EngineEvent> Folded { get; }

    public int GetId(EngineEvent engineEvent)
    {
        lock (Sync)
        {
            return Register(engineEvent);
        }
    }

    public EngineEvent? GetEvent(int id)
    {
        lock (Sync)
        {
            return id >= 0 && id < Events.Count ? Events[id] : null;
        }
    }

    public bool IsTopLevel(EngineEvent engineEvent) => TopLevel.Contains(engineEvent);

    public bool IsFolded(EngineEvent engineEvent) => Folded.Contains(engineEvent);

    public EngineEvent[] GetEvents(bool includeChildren, bool includeFolded = true)
    {
        lock (Sync)
        {
            var events = includeChildren ? Events : Events.Where(TopLevel.Contains);

            if (!includeFolded)
            {
                events = events.Where(e => !Folded.Contains(e));
            }

            return [.. events.OrderBy(e => e.TimeUs).ThenBy(Ids.GetValueOrDefault)];
        }
    }

    public static IEnumerable<EngineEvent> GetChildren(EngineEvent engineEvent) => GetChildren(engineEvent, true);

    private static IEnumerable<EngineEvent> GetChildren(EngineEvent engineEvent, bool includeFolded)
    {
        if (engineEvent is IEventGroup group)
        {
            foreach (var child in group.Events)
            {
                yield return child;
            }
        }

        if (includeFolded && engineEvent.FoldedFrom is { } folded)
        {
            yield return folded;
        }

        if (engineEvent is ReadEventGroup { PoolLookup: { } lookup })
        {
            yield return lookup;
        }
    }

    private HashSet<EngineEvent> FindFolded()
    {
        var reachable = new HashSet<EngineEvent>(TopLevel, ReferenceEqualityComparer.Instance);

        var pending = new Stack<EngineEvent>(TopLevel);

        while (pending.Count > 0)
        {
            foreach (var child in GetChildren(pending.Pop(), false))
            {
                if (reachable.Add(child))
                {
                    pending.Push(child);
                }
            }
        }

        return new HashSet<EngineEvent>(Events.Where(e => !reachable.Contains(e)), ReferenceEqualityComparer.Instance);
    }

    private void Add(EngineEvent root)
    {
        var stack = new Stack<(EngineEvent Event, bool Expanded)>();

        var visiting = new HashSet<EngineEvent>(ReferenceEqualityComparer.Instance);

        stack.Push((root, false));

        while (stack.Count > 0)
        {
            var (current, expanded) = stack.Pop();

            if (Ids.ContainsKey(current))
            {
                continue;
            }

            if (expanded)
            {
                Register(current);

                continue;
            }

            if (!visiting.Add(current))
            {
                continue;
            }

            stack.Push((current, true));

            foreach (var child in GetChildren(current))
            {
                if (!Ids.ContainsKey(child))
                {
                    stack.Push((child, false));
                }
            }
        }
    }

    private int Register(EngineEvent engineEvent)
    {
        if (Ids.TryGetValue(engineEvent, out var id))
        {
            return id;
        }

        id = Events.Count;

        Ids[engineEvent] = id;

        Events.Add(engineEvent);

        return id;
    }
}
