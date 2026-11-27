using InternalsViewer.Query.FullTrace.Helpers;

namespace InternalsViewer.Query.FullTrace.Tests.Helpers;

public class AddressIndexTests
{
    [Fact]
    public void Candidates_Stop_At_The_First_Block_Nothing_Before_Reaches_The_Address_From()
    {
        var index = new AddressIndex([0, 1000, 1016, 1032], [100, 1008, 1024, 1040]);

        Assert.Equal([3], GetCandidates(index, 1034));
    }

    [Fact]
    public void A_Large_Block_Containing_The_Address_Is_Still_A_Candidate()
    {
        var index = new AddressIndex([0, 1000, 1016, 1032], [5000, 1008, 1024, 1040]);

        Assert.Equal([3, 2, 1, 0], GetCandidates(index, 1034));
    }

    [Fact]
    public void An_Address_After_Every_Block_Has_No_Candidates()
        => Assert.Empty(GetCandidates(new AddressIndex([0, 16], [8, 24]), 100));

    private static List<int> GetCandidates(AddressIndex index, ulong address)
    {
        var candidates = new List<int>();

        foreach (var candidate in index.GetCandidates(address))
        {
            candidates.Add(candidate);
        }

        return candidates;
    }
}
