using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Memory.History;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.ExecutionTrace;

public sealed class ExecutionTraceBreakpointStore
{
    public event EventHandler? BreakpointsChanged;

    public event EventHandler? HitsChanged;

    public int Count => Paths.Count;

    public int Version { get; private set; }

    public int HitsVersion { get; private set; }

    public TraceCompileWatchHit[] Hits { get; private set; } = [];

    public TracePoint[] Points { get; private set; } = [];

    public MemoryHistoryStore? HistoryStore { get; private set; }

    private Dictionary<TraceCompileBreakpoint, List<TraceCompileWatchPath>> Paths { get; } = [];

    public HashSet<TraceCompileBreakpoint> GetBreakpoints() => [.. Paths.Keys];

    public List<TraceCompileWatchPath> GetPaths() => [.. Paths.Values.SelectMany(p => p)];

    public void Toggle(TraceCompileBreakpoint breakpoint,
                       Func<List<TraceCompileWatchPath>> getPaths,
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

    public void SetHits(TraceCompileWatchHit[] hits, int version)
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
