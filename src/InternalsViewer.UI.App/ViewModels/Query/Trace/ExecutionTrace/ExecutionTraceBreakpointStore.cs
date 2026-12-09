using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

public sealed class ExecutionTraceBreakpointStore
{
    public event EventHandler? BreakpointsChanged;

    public event EventHandler? HitsChanged;

    public int Count => Paths.Count;

    public int Version { get; private set; }

    public int HitsVersion { get; private set; }

    public TraceTreeWatchHit[] Hits { get; private set; } = [];

    public TracePoint[] Points { get; private set; } = [];

    public MemoryHistoryStore? HistoryStore { get; private set; }

    private Dictionary<TraceTreeBreakpoint, List<TraceTreeWatchPath>> Paths { get; } = [];

    public HashSet<TraceTreeBreakpoint> GetBreakpoints() => [.. Paths.Keys];

    public List<TraceTreeWatchPath> GetPaths() => [.. Paths.Values.SelectMany(p => p)];

    public void Toggle(TraceTreeBreakpoint breakpoint,
                       Func<List<TraceTreeWatchPath>> getPaths,
                       MemoryHistoryStore? historyStore)
    {
        if (!Paths.Remove(breakpoint))
        {
            Paths[breakpoint] = getPaths();
        }

        HistoryStore = historyStore;

        Version++;

        if (Paths.Count == 0)
        {
            SetHits([], Version);
        }

        BreakpointsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        Paths.Clear();

        HistoryStore = null;

        Version++;

        SetHits([], Version);

        BreakpointsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetHits(TraceTreeWatchHit[] hits, int version)
    {
        if (version != Version)
        {
            return;
        }

        Hits = hits;

        Points = [.. hits.Select(h => h.Point)];

        HitsVersion = version;

        HitsChanged?.Invoke(this, EventArgs.Empty);
    }
}
