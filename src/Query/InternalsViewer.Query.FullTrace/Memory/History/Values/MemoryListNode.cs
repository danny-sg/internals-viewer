namespace InternalsViewer.Query.FullTrace.Memory.History.Values;

public sealed record MemoryListNode(int NextOffset, int? ItemOffset, string? ItemClass);
