namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Hash;

public readonly record struct TraceHashPartitionKey(ulong Instance, int Index, uint Rows, uint Mask, ulong Directory, uint Count);
