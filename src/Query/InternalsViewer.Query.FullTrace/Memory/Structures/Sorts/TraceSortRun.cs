using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;

public sealed record TraceSortRun(MemoryField Field, ulong Address, ulong Head);
