
using InternalsViewer.Query.FullTrace.Memory.History.Values;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Batches;

public sealed record MemoryHistoryBatch(int Block, BatchState State, int VectorId, MemoryHistoryReader Reader)
{
    public bool HasChanged(TracePosition position) => Reader.HasChanged(position);
}
