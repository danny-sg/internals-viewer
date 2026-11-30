namespace InternalsViewer.Query.Events.Latches;

internal static class LatchClassExtensions
{
    private static readonly Dictionary<string, LatchClass> ByName = Enum.GetValues<LatchClass>()
                                                                        .GroupBy(l => l.ToString())
                                                                        .ToDictionary(g => g.Key, g => g.First());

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
