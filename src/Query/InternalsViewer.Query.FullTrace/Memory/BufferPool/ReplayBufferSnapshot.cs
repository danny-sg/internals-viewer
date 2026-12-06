namespace InternalsViewer.Query.FullTrace.Memory.BufferPool;

internal readonly record struct ReplayBufferSnapshot(ulong Address, uint Thread, TracePosition Start, TracePosition Position, byte[] Data);
