namespace InternalsViewer.Query.Events.Latches;

internal static class LatchClassExtensions
{
    private static readonly Dictionary<string, LatchClass> ByName = Enum.GetValues<LatchClass>()
                                                                        .GroupBy(l => l.ToString())
                                                                        .ToDictionary(g => g.Key, g => g.First());

    /// <summary>
    /// Looks a latch class name up without allocating. Returns the shared name string for a class the enum knows, otherwise a new string.
    /// </summary>
    /// <remarks>
    /// Matches names only, so a number that happens to be in the enum is not a match.
    /// </remarks>
    public static LatchClass Resolve(ReadOnlySpan<char> name, out string latchClassName)
    {
        if (name.IsEmpty)
        {
            latchClassName = nameof(LatchClass.UNKNOWN);

            return LatchClass.UNKNOWN;
        }

        if (ByName.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out latchClassName!, out var latchClass))
        {
            return latchClass;
        }

        latchClassName = name.ToString();

        return LatchClass.UNKNOWN;
    }
}
