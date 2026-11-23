using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Expressions;

internal static class ExpressionOperandMap
{
    private const int MaximumOperandCount = 0x400;

    public static int[] Map(IReadOnlyList<(int Count, int Operand, string? Handler)> instructions, int operandCount)
    {
        if (operandCount is < 0 or > MaximumOperandCount)
        {
            operandCount = 0;
        }

        var used = instructions.Where(i => IsDirect(i.Count, i.Handler) && IsInRange(i.Operand, operandCount))
                               .Select(i => i.Operand)
                               .ToHashSet();

        var variants = Enumerable.Range(0, operandCount).Where(o => !used.Contains(o)).ToList();

        var indexes = new int[instructions.Count];

        for (var index = 0; index < instructions.Count; index++)
        {
            var (count, operand, handler) = instructions[index];

            indexes[index] = ExpressionInstructionLookup.IsVariantLoad(count, handler)
                ? IsInRange(operand, variants.Count) ? variants[operand] : -1
                : IsDirect(count, handler) && IsInRange(operand, operandCount)
                    ? operand
                    : -1;
        }

        return indexes;
    }

    private static bool IsDirect(int count, string? handler)
        => ExpressionInstructionLookup.IsOperandAccess(count, handler) && !ExpressionInstructionLookup.IsVariantLoad(count, handler);

    private static bool IsInRange(int operand, int count) => operand >= 0 && operand < count;
}
