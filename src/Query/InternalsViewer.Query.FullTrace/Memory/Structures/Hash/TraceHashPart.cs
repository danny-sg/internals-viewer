using InternalsViewer.Query.FullTrace.Memory.Structures.Hash.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Hash;

public readonly record struct TraceHashPart(TraceHashPartType Type, int Partition, ulong Address);
