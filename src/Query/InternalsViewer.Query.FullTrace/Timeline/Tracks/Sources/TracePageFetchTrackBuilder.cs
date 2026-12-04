using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Timeline.Lifetimes;
using InternalsViewer.Query.FullTrace.Timeline.Ticks;

namespace InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources;

internal static class TracePageFetchTrackBuilder
{
    public static TraceTickSeries Build(TraceStore store,
                                        TracePageAccessList accesses,
                                        TraceBufferPool pool,
                                        TraceOperatorLifetimeList lifetimes,
                                        EnclosingOperatorCallIndex enclosing)
    {
        var sources = new List<TraceTickSource>();

        for (var index = 0; index < accesses.Count; index++)
        {
            var access = accesses[index];

            if (access.Offset is not null
                || store.Nodes.GetNode(access.ReplayNodeIndex) is not { } node
                || store.FindSpan(node, access.CallIndex) is not { } location)
            {
                continue;
            }

            sources.Add(TraceTickSource.Create(location, (byte)GetPageType(access, pool)));
        }

        return TraceTrackBuilder.Build(store.Timeline, sources, lifetimes, enclosing);
    }

    internal static PageType GetPageType(TracePageAccess access, TraceBufferPool pool)
        => pool.GetPageLayout(access.Page, access.DatabaseId)?.PageHeader.PageType is { } type and not PageType.None
            ? type
            : PageHelpers.IsPfs(access.Page.PageId) ? PageType.Pfs : PageType.None;
}
