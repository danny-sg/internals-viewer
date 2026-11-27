using InternalsViewer.Query.Helpers;

namespace InternalsViewer.Query.FullTrace.Helpers;

internal sealed class AddressIndex(ulong[] starts, ulong[] ends)
{
    public ulong[] Starts { get; } = starts;

    private ulong[] Reaches { get; } = GetReaches(ends);

    public CandidateEnumerator GetCandidates(ulong address, bool isStartIncluded = true)
        => new(Reaches,
               address,
               isStartIncluded ? SortedSearch.FirstAfter(Starts, address) : SortedSearch.FirstAtOrAfter(Starts, address));

    private static ulong[] GetReaches(ulong[] ends)
    {
        var reaches = new ulong[ends.Length];

        for (var index = 0; index < ends.Length; index++)
        {
            reaches[index] = index == 0 ? ends[index] : Math.Max(reaches[index - 1], ends[index]);
        }

        return reaches;
    }

    public struct CandidateEnumerator(ulong[] reaches, ulong address, int next)
    {
        public int Current { get; private set; } = next;

        public readonly CandidateEnumerator GetEnumerator() => this;

        public bool MoveNext()
        {
            Current--;

            return Current >= 0 && reaches[Current] > address;
        }
    }
}
