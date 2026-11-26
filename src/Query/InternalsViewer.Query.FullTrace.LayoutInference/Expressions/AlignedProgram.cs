namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record AlignedProgram(string Owner,
                                      string Reference,
                                      IReadOnlyDictionary<string, int[]> Maps,
                                      IReadOnlyList<AlignedInstruction> Instructions,
                                      IReadOnlyList<VariantInstruction> Extras)
{
    public bool IsJump(int index, IReadOnlyDictionary<string, long> targets)
    {
        int? found = null;

        foreach (var (variant, target) in targets)
        {
            var map = Maps[variant];

            var source = Array.IndexOf(map, index);

            var position = target == map.Length
                ? Instructions.Count
                : target >= 0 && target < map.Length ? map[(int)target] : -1;

            if (position <= index || source < 0 || target <= source || (found is { } previous && previous != position))
            {
                return false;
            }

            found = position;
        }

        return true;
    }
}
