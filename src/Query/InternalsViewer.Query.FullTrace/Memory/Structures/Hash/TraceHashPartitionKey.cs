namespace InternalsViewer.Query.FullTrace.Memory.Structures.Hash;

internal readonly record struct TraceHashPartitionKey(ulong Instance, int Index, uint Rows, uint Mask, ulong Directory, uint Count);
