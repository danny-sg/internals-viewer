using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;

public static class ExpressionStackMap
{
    private const int Unknown = -1;

    private const int LoadCount = -1;

    public static ExpressionStackDepth[] Map(EngineLayout.CodeInstructionLayout code, LayoutObject instructions)
    {
        var handler = GetFieldIndex(instructions, code.HandlerField);

        var count = GetFieldIndex(instructions, code.StackChangeField);

        var target = GetFieldIndex(instructions, code.SecondParameterField);

        if (handler < 0 || count < 0 || target < 0)
        {
            return [.. instructions.Rows.Select(_ => ExpressionStackDepth.Unknown)];
        }

        return Map([.. instructions.Rows.Select(r => (GetCount(r[count]), r[target] ?? 0, IsEnd(r[handler])))]);
    }

    internal static int GetSlotCount(IReadOnlyList<ExpressionStackDepth> depths, int instruction, int loadCount)
    {
        if (instruction >= 0 && instruction < depths.Count && depths[instruction].IsKnown)
        {
            return depths[instruction].SlotCount;
        }

        return depths.Any(d => d.IsKnown) ? depths.Max(d => d.SlotCount) : loadCount;
    }

    internal static ExpressionStackDepth[] Map(IReadOnlyList<TraceExecutorInstruction> instructions)
    {
        var entries = new (int? Count, ulong Target, bool? IsEnd)[instructions.Count == 0 ? 0 : instructions.Max(i => i.Index) + 1];

        foreach (var instruction in instructions)
        {
            if (instruction.Index >= 0)
            {
                entries[instruction.Index] = (instruction.Count, instruction.Target, instruction.Handler == 0);
            }
        }

        return Map(entries);
    }

    internal static int GetLoadCount(IReadOnlyList<TraceExecutorInstruction> instructions) => instructions.Count(i => i.Count == LoadCount);

    internal static ExpressionStackDepth[] Map(IReadOnlyList<(int? Count, ulong Target, bool? IsEnd)> instructions)
    {
        var depths = new ExpressionStackDepth[instructions.Count];

        Array.Fill(depths, ExpressionStackDepth.Unknown);

        if (HasSubsequence(instructions))
        {
            return depths;
        }

        var targets = new int[instructions.Count];

        Array.Fill(targets, Unknown);

        var depth = 0;

        for (var index = 0; index < instructions.Count; index++)
        {
            var (count, target, isEnd) = instructions[index];

            var before = targets[index] != Unknown ? targets[index] : depth;

            if (before == Unknown || count is not { } removed || isEnd is null || before - removed < 0)
            {
                depth = Unknown;

                continue;
            }

            var after = before - removed;

            depths[index] = new ExpressionStackDepth(before, after);

            if (target > (ulong)index && target < (ulong)instructions.Count && targets[(int)target] == Unknown)
            {
                targets[(int)target] = after;
            }

            depth = isEnd == true ? Unknown : after;
        }

        return depths;
    }

    private static bool HasSubsequence(IReadOnlyList<(int? Count, ulong Target, bool? IsEnd)> instructions)
    {
        var isEnded = false;

        foreach (var (_, _, isEnd) in instructions)
        {
            if (isEnd == true)
            {
                isEnded = true;
            }
            else if (isEnd == false && isEnded)
            {
                return true;
            }
        }

        return false;
    }

    private static int GetFieldIndex(LayoutObject instructions, MemoryField field)
        => instructions.Fields.FindIndex(f => f.Offset == field.Offset && f.Length == field.Length);

    private static int? GetCount(ulong? value) => value is { } count ? (int)(uint)count : null;

    private static bool? IsEnd(ulong? handler) => handler is { } value ? value == 0 : null;
}
