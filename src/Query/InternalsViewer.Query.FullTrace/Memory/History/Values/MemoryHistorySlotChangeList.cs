namespace InternalsViewer.Query.FullTrace.Memory.History.Values;

public sealed record MemoryHistorySlotChangeList(Dictionary<TracePosition, MemoryHistoryWrite> References, List<MemoryHistoryWrite> Data);
