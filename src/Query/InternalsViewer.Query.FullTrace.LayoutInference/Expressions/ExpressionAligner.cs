namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class ExpressionAligner
{
    private const int Unmatched = -1;

    public static AlignedProgram Align(string owner, IReadOnlyList<(string Variant, ExpressionProgram Program)> programs)
    {
        var reference = programs.GroupBy(p => p.Program.HandlerText, StringComparer.Ordinal)
                                .OrderByDescending(g => g.Count())
                                .First()
                                .First();

        var positions = reference.Program.Instructions.Select(_ => new Dictionary<string, ExpressionInstruction>()).ToList();

        var extras = new List<VariantInstruction>();

        var maps = new Dictionary<string, int[]>();

        foreach (var (variant, program) in programs)
        {
            var map = Match(reference.Program.Instructions, program.Instructions);

            maps[variant] = map;

            for (var index = 0; index < program.Instructions.Count; index++)
            {
                if (map[index] == Unmatched)
                {
                    extras.Add(new VariantInstruction(variant, index, program.Instructions[index]));
                }
                else
                {
                    positions[map[index]][variant] = program.Instructions[index];
                }
            }
        }

        return new AlignedProgram(owner,
                                  reference.Variant,
                                  maps,
                                  [.. positions.Select((p, i) => new AlignedInstruction(i, reference.Program.Instructions[i], p))],
                                  extras);
    }

    private static int[] Match(IReadOnlyList<ExpressionInstruction> reference, IReadOnlyList<ExpressionInstruction> other)
    {
        var lengths = new int[reference.Count + 1, other.Count + 1];

        for (var index = reference.Count - 1; index >= 0; index--)
        {
            for (var otherIndex = other.Count - 1; otherIndex >= 0; otherIndex--)
            {
                lengths[index, otherIndex] = IsSameHandler(reference[index], other[otherIndex])
                    ? lengths[index + 1, otherIndex + 1] + 1
                    : Math.Max(lengths[index + 1, otherIndex], lengths[index, otherIndex + 1]);
            }
        }

        var map = Enumerable.Repeat(Unmatched, other.Count).ToArray();

        var (position, otherPosition) = (0, 0);

        while (position < reference.Count && otherPosition < other.Count)
        {
            if (IsSameHandler(reference[position], other[otherPosition])
                && lengths[position, otherPosition] == lengths[position + 1, otherPosition + 1] + 1)
            {
                map[otherPosition] = position;

                position++;

                otherPosition++;
            }
            else if (lengths[position + 1, otherPosition] >= lengths[position, otherPosition + 1])
            {
                position++;
            }
            else
            {
                otherPosition++;
            }
        }

        PairGaps(map, reference.Count);

        return map;
    }

    private static void PairGaps(int[] map, int referenceCount)
    {
        var previous = Unmatched;

        var gap = new List<int>();

        for (var index = 0; index <= map.Length; index++)
        {
            if (index < map.Length && map[index] == Unmatched)
            {
                gap.Add(index);

                continue;
            }

            var next = index < map.Length ? map[index] : referenceCount;

            if (gap.Count == next - previous - 1)
            {
                for (var item = 0; item < gap.Count; item++)
                {
                    map[gap[item]] = previous + 1 + item;
                }
            }

            gap.Clear();

            if (index < map.Length)
            {
                previous = map[index];
            }
        }
    }

    private static bool IsSameHandler(ExpressionInstruction first, ExpressionInstruction second)
        => string.Equals(first.Handler, second.Handler, StringComparison.Ordinal);
}
