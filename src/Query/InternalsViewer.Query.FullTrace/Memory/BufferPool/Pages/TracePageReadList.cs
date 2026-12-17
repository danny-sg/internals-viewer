using InternalsViewer.Query.Helpers;

namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;

public sealed partial class TracePageReadList
{
    internal TracePageReadList(TracePageRead[] reads)
    {
        Reads = reads;
    }

    public static TracePageReadList Empty { get; } = new([]);

    public int Count => Reads.Length;

    private TracePageRead[] Reads { get; }

    public TracePageRead this[int index] => Reads[index];

    internal List<TracePageRead> GetReads(uint thread, TracePosition from, TracePosition to)
    {
        var found = new List<TracePageRead>();

        var first = SortedSearch.FirstAtOrAfter(Reads, from, static r => r.Position);

        for (var index = first; index < Reads.Length && Reads[index].Position < to; index++)
        {
            if (Reads[index].Thread == thread)
            {
                found.Add(Reads[index]);
            }
        }

        return found;
    }
}
