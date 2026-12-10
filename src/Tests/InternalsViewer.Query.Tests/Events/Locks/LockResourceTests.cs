using InternalsViewer.Query.Events.Locks;

namespace InternalsViewer.Query.Tests.Events.Locks;

[Trait("Category", "Unit")]
public class LockResourceTests
{
    [Theory]
    [InlineData(LockResourceType.Page, 0x188UL, 0x1UL, 0x0UL, "(1:392)")]
    [InlineData(LockResourceType.Rid, 0x4A21UL, 0x2B0001UL, 0x0UL, "(1:18977:43)")]
    [InlineData(LockResourceType.Key, 0x90UL, 0x94810100UL, 0xA0843244UL, "(8194443284a0)")]
    [InlineData(LockResourceType.Object, 0x49C3F6B7UL, 0x0UL, 0x11UL, "1237579447 Partition 17")]
    public void A_Resource_Is_Decoded_From_Its_Three_Parts(LockResourceType resourceType,
                                                           ulong resource0,
                                                           ulong resource1,
                                                           ulong resource2,
                                                           string expected)
    {
        var resource = LockResource.Create(resourceType, resource0, resource1, resource2);

        var text = resourceType switch
        {
            LockResourceType.Page => $"{resource.PageAddress}",
            LockResourceType.Rid => $"{resource.RowIdentifier}",
            LockResourceType.Key => resource.KeyHash,
            _ => $"{resource.ObjectId} Partition {resource.LockPartition}"
        };

        Assert.Equal(expected, text);
    }
}
