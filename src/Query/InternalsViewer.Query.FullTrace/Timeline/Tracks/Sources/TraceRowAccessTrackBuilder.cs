using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Timeline.Lifetimes;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Ticks;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources.Enums;

namespace InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources;

internal static class TraceRowAccessTrackBuilder
{
    private const string SearchClass = "PageRef";

    private const string SearchMethod = "SearchPage";

    public static TraceTickSeries Build(TraceStore store,
                                        TracePageAccessList accesses,
                                        TraceBufferPool pool,
                                        TraceOperatorLifetimeList lifetimes,
                                        EnclosingOperatorCallIndex enclosing)
    {
        var sources = new List<TraceTickSource>();

        var recent = new RecentRowFilter();

        var searches = new Dictionary<int, bool>();

        for (var index = 0; index < accesses.Count; index++)
        {
            var access = accesses[index];

            if (access.Offset is not { } offset
                || GetLocation(store, access) is not { } location
                || recent.IsRecent(location.Thread.ThreadId, access))
            {
                continue;
            }

            var isFound = IsInSearch(location.Node, access.ReplayNodeIndex, searches)
                          && pool.GetPageLayout(access.Page, access.DatabaseId)?.GetSlot(offset) is { } slot
                          && GetSearchResult(store.Timeline, store.Calls, location, access.Position) == slot;

            sources.Add(GetSource(location, access, isFound ? TraceRowAccessType.Found : TraceRowAccessType.Access));
        }

        return TraceTrackBuilder.Build(store.Timeline, sources, lifetimes, enclosing);
    }

    public static TraceTickSeries BuildHeaders(TraceStore store,
                                               TracePageAccessList accesses,
                                               TraceOperatorLifetimeList lifetimes,
                                               EnclosingOperatorCallIndex enclosing)
    {
        var sources = new List<TraceTickSource>();

        foreach (var header in accesses.HeaderAccesses)
        {
            if (GetLocation(store, header.Access) is { } location)
            {
                sources.Add(GetSource(location, header.Access, TraceRowAccessType.Access));
            }
        }

        return TraceTrackBuilder.Build(store.Timeline, sources, lifetimes, enclosing);
    }

    private static TraceSpanLocation? GetLocation(TraceStore store, TracePageAccess access)
        => store.Nodes.GetNode(access.ReplayNodeIndex) is { } node ? store.FindSpan(node, access.CallIndex) : null;

    private static TraceTickSource GetSource(TraceSpanLocation location, TracePageAccess access, TraceRowAccessType type)
    {
        var point = new TracePoint(access.Position, location.Thread.Clock.GetInstructions(access.Position));

        return TraceTickSource.Create(location, (byte)type, point);
    }

    private static bool IsInSearch(CallTreeNode node, int replayNodeIndex, Dictionary<int, bool> searches)
    {
        if (!searches.TryGetValue(replayNodeIndex, out var isInSearch))
        {
            for (var current = node; current is not null && !isInSearch; current = current.Parent)
            {
                isInSearch = IsSearch(current);
            }

            searches[replayNodeIndex] = isInSearch;
        }

        return isInSearch;
    }

    private static int? GetSearchResult(TraceTimeline timeline, TraceCallStore calls, TraceSpanLocation location, TracePosition position)
    {
        for (var depth = Math.Min(location.Depth, location.Thread.Rows.Count - 1); depth >= 0; depth--)
        {
            var row = location.Thread.Rows[depth];

            if (row.GetIndex(position) is not (>= 0 and var index)
                || timeline.GetNode(row.GetReplayNodeIndex(index)) is not { Frame: { } frame } node
                || !IsSearch(node))
            {
                continue;
            }

            return calls.GetCallList(frame.Address, frame.InstanceAddress) is { } list
                   && row.GetCallIndex(index) is >= 0 and var callIndex
                   && callIndex < list.Count
                   && list[callIndex] is { Returned: true } call
                ? (int)call.ReturnValue
                : null;
        }

        return null;
    }

    private static bool IsSearch(CallTreeNode node) => node.Frame is { Function: { ClassName: SearchClass, MethodName: SearchMethod } };
}
