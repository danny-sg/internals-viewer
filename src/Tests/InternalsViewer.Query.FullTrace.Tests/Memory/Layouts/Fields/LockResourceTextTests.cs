using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Fields;

[Trait("Category", "Unit")]
public class LockResourceTextTests
{
    private const int ObjectId = 1237579447;

    [Theory]
    [InlineData("layout_16_0_0_0", 6, 0x188U, 0x1U, 0x0U, "Page (1:392)")]
    [InlineData("layout_17_0_0_0", 6, 0x188U, 0x1U, 0x0U, "Page (1:392)")]
    [InlineData("layout_16_0_0_0", 9, 0x4A21U, 0x2B0001U, 0x0U, "RID (1:18977:43)")]
    [InlineData("layout_17_0_0_0", 9, 0x4A21U, 0x2B0001U, 0x0U, "RID (1:18977:43)")]
    [InlineData("layout_17_0_0_0", 7, 0x90U, 0x94810100U, 0xA0843244U, "Key (8194443284a0)")]
    [InlineData("layout_17_0_0_0", 5, (uint)ObjectId, 0x0U, 0x2U, "Object 1237579447 (dbo.LockTable)")]
    [InlineData("layout_17_0_0_0", 2, 0x0U, 0x0U, 0x0U, "Database 5")]
    public void A_Lock_Resource_Reads_As_What_It_Locks(string name,
                                                       byte resourceType,
                                                       uint resource0,
                                                       uint resource1,
                                                       uint resource2,
                                                       string expected)
    {
        var layout = EngineLayout.All.Single(l => l.Name == name);

        var bytes = GetBytes(resourceType, resource0, resource1, resource2);

        Assert.Equal(expected, LockResourceText.GetText(layout, bytes, new NameLookup()));
    }

    [Fact]
    public void A_Lock_Resource_With_No_Type_Has_No_Text()
        => Assert.Null(LockResourceText.GetText(EngineLayout.Latest, new byte[0x10]));

    private static byte[] GetBytes(byte resourceType, uint resource0, uint resource1, uint resource2)
        => [.. BitConverter.GetBytes(resource0),
            .. BitConverter.GetBytes(resource1),
            .. BitConverter.GetBytes(resource2),
            .. BitConverter.GetBytes((ushort)5),
            resourceType,
            0];

    private sealed class NameLookup : IMemoryNameLookup
    {
        public string? GetHoBtName(ulong hobtId) => null;

        public string? GetObjectName(int objectId) => objectId == ObjectId ? "dbo.LockTable" : null;
    }
}
