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

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

internal sealed class SnapshotTreeActivityBuilder(MemoryHistoryStore store,
                                                  TraceBufferPool pool,
                                                  TraceScale scale,
                                                  TracePosition from,
                                                  TracePosition to,
                                                  TracePosition shutdown,
                                                  Func<int, Color?> getAllocationColour,
                                                  Func<int, Color> getCategoryColour)
{
    private MemoryHistoryStore Store { get; } = store;

    private TraceScale Scale { get; } = scale;

    private TracePosition From { get; } = from;

    private TracePosition To { get; } = to;

    private TracePosition Shutdown { get; } = shutdown;

    private Func<int, Color?> GetAllocationColour { get; } = getAllocationColour;

    private Func<int, Color> GetCategoryColour { get; } = getCategoryColour;

    private MemoryHistoryChangeReader Changes { get; } = new(store, pool, from, shutdown < to ? shutdown : to);

    private double Start { get; } = scale.GetValue(from);

    private double End { get; } = to.IsKnown ? scale.GetValue(to) : 0;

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
