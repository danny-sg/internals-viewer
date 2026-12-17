using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.Interfaces;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;

internal static class ExpressionOperandMap
{
    private const int MaximumOperandCount = 0x400;

    private const int BitsPerByte = 8;

    public static int[] Map(IReadOnlyList<(int Count, int Operand, string? Handler)> instructions,
                            int operandCount,
                            IReadOnlyList<int>? directOperands = null)
    {
        operandCount = GetOperandCount(operandCount);

        var direct = directOperands ?? FindDirectOperands(instructions, operandCount);

        var indexes = new int[instructions.Count];

        for (var index = 0; index < instructions.Count; index++)
        {
            var (count, operand, handler) = instructions[index];

            indexes[index] = ExpressionInstructionLookup.IsVariantLoad(count, handler)
                ? IsInRange(operand, direct.Count) ? direct[operand] : -1
                : IsOrdinary(count, handler) && IsInRange(operand, operandCount)
                    ? operand
                    : -1;
        }

        return indexes;
    }

    public static List<int> FindDirectOperands(IReadOnlyList<(int Count, int Operand, string? Handler)> instructions, int operandCount)
    {
        operandCount = GetOperandCount(operandCount);

        var used = instructions.Where(i => IsOrdinary(i.Count, i.Handler) && IsInRange(i.Operand, operandCount))
                               .Select(i => i.Operand)
                               .ToHashSet();

        return [.. Enumerable.Range(0, operandCount).Where(o => !used.Contains(o))];
    }

    public static List<int>? ReadDirectOperands(IMemoryReader memory, EngineLayout.ExpressionLayout layout, ulong program, int operandCount)
    {
        if (program == 0
            || operandCount is <= 0 or > MaximumOperandCount
            || !memory.TryRead(program, layout.DirectOperandCountField, out int count)
            || !memory.TryRead(program, layout.DirectOperandBitmapField, out ulong bitmap)
            || bitmap == 0)
        {
            return null;
        }

        return ReadSetBits(memory, bitmap, operandCount) is { } operands && operands.Count == count ? operands : null;
    }

    public static List<int>? ReadSetBits(IMemoryReader memory, ulong bitmap, int bitCount)
    {
        var bitIndexes = new List<int>();

        for (var index = 0; index < bitCount; index++)
        {
            if (!memory.TryRead(bitmap + (ulong)(index / BitsPerByte), out byte bits))
            {
                return null;
            }

            if ((bits & (1 << (index % BitsPerByte))) != 0)
            {
                bitIndexes.Add(index);
            }
        }

        return bitIndexes;
    }

    private static int GetOperandCount(int operandCount) => operandCount is < 0 or > MaximumOperandCount ? 0 : operandCount;

    private static bool IsOrdinary(int count, string? handler)
        => ExpressionInstructionLookup.IsOperandAccess(count, handler) && !ExpressionInstructionLookup.IsVariantLoad(count, handler);

    private static bool IsInRange(int operand, int count) => operand >= 0 && operand < count;
}
