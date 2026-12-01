using InternalsViewer.Query.FullTrace.Memory.History.Graph;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;

public sealed record TraceExecutor(int Block,
                                   ulong Address,
                                   TracePosition Position,
                                   IReadOnlyList<MemoryHistoryCallObject> Path,
                                   MemoryHistoryCallObject? Holder,
                                   string? Field,
                                   ulong Program,
                                   IReadOnlyList<TraceExecutorInstruction> Instructions,
                                   IReadOnlyList<ulong> Operands);
