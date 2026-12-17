namespace InternalsViewer.Query.FullTrace.Memory.History.Values;

internal sealed record MemoryHistorySlotChangeList(Dictionary<TracePosition, MemoryHistoryWrite> References, List<MemoryHistoryWrite> Data);
