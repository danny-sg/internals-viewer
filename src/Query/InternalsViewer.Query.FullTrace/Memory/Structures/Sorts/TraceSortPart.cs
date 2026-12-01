using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;

public readonly record struct TraceSortPart(TraceSortPartType Type, ulong Address);
