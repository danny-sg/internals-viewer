using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Arguments.Enums;
using InternalsViewer.Internals.Engine.Database.Enums;
using static InternalsViewer.Query.FullTrace.Tests.SchemaProviderHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Arguments;

[Trait("Category", "Unit")]
public class StorageIdTests
{
    private const long Partition = 72057594047234048;

    private const long InRow = 72057594053853184;

    private const long LargeObject = 72057594053918720;

    private const long SystemPartition = 196608;

    [Fact]
    public void A_HoBt_Id_Is_Named_After_Its_Index()
    {
        var storageId = StorageId.Find(Build(), Partition);

        Assert.NotNull(storageId);
        Assert.Equal(StorageIdType.HoBt, storageId.Type);
        Assert.Equal("HoBT", storageId.TypeName);
        Assert.Equal("dbo.Orders.PK_Orders", storageId.Name);
    }

    [Fact]
    public void An_Allocation_Unit_Id_Is_Named_With_Its_Type()
    {
        var schema = Build();

        Assert.Equal("dbo.Orders.PK_Orders (In Row Data)", StorageId.Find(schema, InRow)?.Name);
        Assert.Equal("dbo.Orders.PK_Orders (Large Object Data)", StorageId.Find(schema, LargeObject)?.Name);
        Assert.Equal("Allocation Unit", StorageId.Find(schema, LargeObject)?.TypeName);
    }

    [Fact]
    public void An_Allocation_Unit_Opens_The_HoBt_It_Belongs_To()
        => Assert.Equal((ulong)Partition, StorageId.Find(Build(), LargeObject)?.HoBtId);

    [Fact]
    public void An_Id_That_Is_Both_A_HoBt_And_Its_Allocation_Unit_Is_Named_As_The_HoBt()
        => Assert.Equal(StorageIdType.HoBt, StorageId.Find(Create([Unit(Partition, Partition, "sysschobjs", "clst")]), Partition)?.Type);

    [Fact]
    public void A_Small_Value_Is_Not_Matched_Unless_It_Is_Passed_As_A_HoBt()
    {
        var schema = Create([Unit(SystemPartition, SystemPartition, "sysrscols", "clst")]);

        Assert.Null(StorageId.Find(schema, SystemPartition));
        Assert.Equal("dbo.sysrscols.clst", StorageId.GetHoBt(schema, SystemPartition)?.Name);
    }

    [Fact]
    public void An_Allocation_Unit_Id_Is_Not_A_HoBt()
    {
        var schema = Build();

        Assert.Null(StorageId.GetHoBt(schema, InRow));
        Assert.Null(StorageId.Find(schema, Partition + 1));
    }

    [Fact]
    public void An_Argument_Passed_As_A_HoBt_Is_Matched_Even_When_Its_Value_Is_Small()
    {
        var schema = Create([Unit(SystemPartition, SystemPartition, "sysrscols", "clst")]);

        var slot = new ArgumentSlot("hobt", "int", ArgumentLocation.Register, 0, "rcx", IsHoBtId: true);

        Assert.Equal("dbo.sysrscols.clst", StorageId.FindArgument(schema, HoBtAccessMap.Empty, slot, SystemPartition, At(1))?.Name);
    }

    [Theory]
    [InlineData("unsigned __int64", "dbo.Orders.PK_Orders (In Row Data)")]
    [InlineData("int", null)]
    public void Only_An_Address_Sized_Argument_Is_Matched_As_A_Storage_Id(string type, string? expected)
    {
        var slot = new ArgumentSlot("id", type, ArgumentLocation.Register, 0, "rcx");

        Assert.Equal(expected, StorageId.FindArgument(Build(), HoBtAccessMap.Empty, slot, InRow, At(1))?.Name);
    }

    private static SchemaProvider Build()
        => Create([Unit(Partition, InRow, "Orders", "PK_Orders"),
                   Unit(Partition, LargeObject, "Orders", "PK_Orders", AllocationUnitType.LargeObjectData)]);
}
