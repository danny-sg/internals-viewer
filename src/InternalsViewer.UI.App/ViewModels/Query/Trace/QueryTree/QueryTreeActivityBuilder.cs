using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.UI.App.Models.Query.Trace.QueryTree;
using Windows.UI;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.QueryTree;

internal sealed class QueryTreeActivityBuilder
{
    public QueryTreeActivityBuilder(MemoryHistoryStore store,
                                    TraceBufferPool pool,
                                    TraceScale scale,
                                    TracePosition from,
                                    TracePosition to,
                                    TracePosition shutdown,
                                    Func<int, Color?> getAllocationColour,
                                    Func<int, Color> getCategoryColour)
    {
        Store = store;

        Scale = scale;

        From = from;

        To = to;

        Shutdown = shutdown;

        GetAllocationColour = getAllocationColour;

        GetCategoryColour = getCategoryColour;

        Changes = new MemoryHistoryChangeReader(store, pool, from, shutdown < to ? shutdown : to);

        Start = scale.GetValue(from);

        End = to.IsKnown ? scale.GetValue(to) : 0;
    }

    private MemoryHistoryStore Store { get; }

    private TraceScale Scale { get; }

    private TracePosition From { get; }

    private TracePosition To { get; }

    private TracePosition Shutdown { get; }

    private Func<int, Color?> GetAllocationColour { get; }

    private Func<int, Color> GetCategoryColour { get; }

    private MemoryHistoryChangeReader Changes { get; }

    private double Start { get; }

    private double End { get; }

    private ConcurrentDictionary<(int Block, ulong Address, int Size, ulong Slot), QueryTreeActivity> Activities { get; } = new();

    public bool Matches(MemoryHistoryStore store, TraceScale scale, TracePosition from, TracePosition to, TracePosition shutdown)
        => ReferenceEquals(Store, store) && ReferenceEquals(Scale, scale) && From == from && To == to && Shutdown == shutdown;

    public double GetProgress(TracePosition position)
        => End > Start ? Math.Clamp((Scale.GetValue(position) - Start) / (End - Start), 0, 1) : 0;

    public QueryTreeActivity GetActivity(ulong address, int size, ulong slot, TracePosition at)
    {
        if (End <= Start || address == 0 || Store.GetBlock(address, at) is not (>= 0 and var block))
        {
            return QueryTreeActivity.Empty;
        }

        return Activities.GetOrAdd((block, address, size, slot), k => Build(k.Block, k.Address, k.Size, k.Slot, at));
    }

    private QueryTreeActivity Build(int block, ulong address, int size, ulong slot, TracePosition at)
    {
        var info = Store.Blocks[block];

        var spans = new List<QueryTreeActivitySpan>();

        var from = Math.Max(0, GetAt(info.FromPosition));

        var to = info.ToPosition.IsKnown ? Math.Min(1, GetAt(info.ToPosition)) : 1;

        if (to > from)
        {
            spans.Add(new QueryTreeActivitySpan(from, to, GetAllocationColour(block)));
        }

        var references = Changes.GetReferenceChanges(slot, at);

        var marks = Changes.GetDataChanges(block, address, size)
                           .Select(w => (Write: w, IsReference: false))
                           .Concat(references.Select(w => (Write: w, IsReference: true)))
                           .Where(m => m.Write.Position < Shutdown)
                           .OrderBy(m => m.IsReference)
                           .Select(m => new QueryTreeActivityMark(GetAt(m.Write.Position), GetCategoryColour(m.Write.ReplayNodeIndex)))
                           .Where(m => m.At is > 0 and < 1);

        return new QueryTreeActivity([.. spans], [.. marks]);
    }

    private double GetAt(TracePosition position) => (Scale.GetValue(position) - Start) / (End - Start);
}
