namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Expressions;

public readonly record struct TraceExecutorInstruction(int Index,
                                                       ulong Address,
                                                       ulong Handler,
                                                       int Count,
                                                       int Operand,
                                                       ulong Target,
                                                       ulong? OperandValue)
{
    public int OperandIndex { get; init; } = -1;
}
