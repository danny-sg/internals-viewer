namespace InternalsViewer.UI.Graph.Layout;

internal static class ScratchCounters
{
    public static long[] Values { get; } = new long[32];

    public static string[] Names { get; } =
    [
        "Search", "Expansions", "GridPenalty", "OtherPenalty", "ParallelVisits", "AcrossVisits", "Crossings",
        "FindFirst", "FindParallel", "FindAcross", "FindJunction", "FindAbove", "FindCrossing", "FindOther",
        "IsData", "SameCellMove", "ExactRepeat", "TurnMatters", "ZeroCrossCalls", "Infinite", "TravelCost"
    ];

    public static void Reset() => Array.Clear(Values);

    public static string Report()
        => string.Join(Environment.NewLine, Names.Select((n, i) => $"{n}: {Values[i]:N0}"));
}
