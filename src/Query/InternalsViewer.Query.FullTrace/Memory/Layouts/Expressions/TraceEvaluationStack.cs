namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Expressions;

public sealed record TraceEvaluationStack(ulong Executor, ulong Address, int Instruction, int SlotCount);
