using System.Runtime.InteropServices;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Timeline.Ticks;
using InternalsViewer.Query.Helpers;
using InternalsViewer.Query.FullTrace.Timeline.Lifetimes;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources.Enums;

namespace InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources;

internal static class TraceSeekTrackBuilder
{
    private const string Module = "sqlmin";

    private const string PageManagerClass = "IndexPageManager";

    private const string GetPageWithKeyMethod = "GetPageWithKey";

    private const string RowLookupMethod = "GetRowForKeyValue";

    public static TraceTickSeries Build(TraceTimeline timeline,
                                        TraceCallStore calls,
                                        TraceOperatorLifetimeList lifetimes,
                                        EnclosingOperatorCallIndex enclosing)
    {
        var seeks = new Dictionary<uint, List<Seek>>();

        var fetches = new List<TraceSpanLocation>();

        foreach (var list in calls.GetCallLists())
        {
            if (calls.GetFirstNode(list)?.Frame is not { } frame)
            {
                continue;
            }

            var isSeek = IsSeek(frame);

            if (!isSeek && !IsFetch(frame))
            {
                continue;
            }

            for (var index = 0; index < list.Count; index++)
            {
                if (timeline.FindSpan(list, index) is not { } location)
                {
                    continue;
                }

                if (isSeek)
                {
                    GetThreadSeeks(seeks, location.Thread.ThreadId).Add(new Seek(location, GetTickLocation(timeline, calls, location), []));
                }
                else
                {
                    fetches.Add(location);
                }
            }
        }

        foreach (var threadSeeks in seeks.Values)
        {
            threadSeeks.Sort(static (left, right) => left.Location.From.Position.CompareTo(right.Location.From.Position));
        }

        foreach (var fetch in fetches.OrderBy(f => f.From.Position))
        {
            if (seeks.TryGetValue(fetch.Thread.ThreadId, out var threadSeeks) && GetEnclosing(threadSeeks, fetch) is { } seek)
            {
                seek.Fetches.Add(fetch);
            }
        }

        var sources = new List<TraceTickSource>();

        foreach (var seek in seeks.Values.SelectMany(s => s))
        {
            sources.Add(TraceTickSource.Create(seek.TickLocation, (byte)TraceSeekMarkType.Seek));

            for (var index = 0; index < seek.Fetches.Count; index++)
            {
                var fetch = seek.Fetches[index];

                sources.Add(TraceTickSource.Create(fetch, (byte)GetLevel(index, seek.Fetches.Count), fetch.From));
            }
        }

        return TraceTrackBuilder.Build(timeline, sources, lifetimes, enclosing);
    }

    private static TraceSpanLocation GetTickLocation(TraceTimeline timeline, TraceCallStore calls, TraceSpanLocation descent)
    {
        if (descent.Node.Parent?.Frame is not { } caller
            || !IsRowLookup(caller)
            || calls.GetCallList(caller.Address, caller.InstanceAddress) is not { } list)
        {
            return descent;
        }

        var index = list.GetEnclosingCallIndex(descent.Thread.ThreadId, descent.From.Position);

        return index >= 0 && timeline.FindSpan(list, index) is { } location ? location : descent;
    }

    private static bool IsRowLookup(CallTreeFrame frame)
        => frame is { Function.MethodName: RowLookupMethod } && frame.Module.Name.Equals(Module, StringComparison.OrdinalIgnoreCase);

    private static bool IsSeek(CallTreeFrame frame)
        => frame is { Function: { ClassName: PageManagerClass, MethodName: GetPageWithKeyMethod } }
           && frame.Module.Name.Equals(Module, StringComparison.OrdinalIgnoreCase);

    private static bool IsFetch(CallTreeFrame frame)
        => BufferPoolFunctionLookup.IsBufferPool(frame) && frame.Function?.MethodName == BufferPoolFunctionLookup.GetMethod;

    private static List<Seek> GetThreadSeeks(Dictionary<uint, List<Seek>> seeks, uint thread)
    {
        if (!seeks.TryGetValue(thread, out var threadSeeks))
        {
            threadSeeks = [];

            seeks[thread] = threadSeeks;
        }

        return threadSeeks;
    }

    private static Seek? GetEnclosing(List<Seek> seeks, TraceSpanLocation fetch)
    {
        var position = fetch.From.Position;

        var index = SortedSearch.FirstAfter(CollectionsMarshal.AsSpan(seeks), position, s => s.Location.From.Position) - 1;

        return index >= 0 && position <= seeks[index].Location.To.Position ? seeks[index] : null;
    }

    private static TraceSeekMarkType GetLevel(int index, int count)
        => index == 0 ? TraceSeekMarkType.Root : index == count - 1 ? TraceSeekMarkType.Leaf : TraceSeekMarkType.Intermediate;

    private sealed record Seek(TraceSpanLocation Location, TraceSpanLocation TickLocation, List<TraceSpanLocation> Fetches);
}
