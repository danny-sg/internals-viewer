namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;

public readonly record struct TracePageRead(TracePosition Position, uint Thread, ulong Address, ushort Length);
