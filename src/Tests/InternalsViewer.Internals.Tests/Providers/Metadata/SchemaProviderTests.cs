using System.Data;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Internals.Engine.Records.CdRecordType;
using InternalsViewer.Internals.Interfaces.Connections;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Internals.Metadata.Internals.Tables;
using InternalsViewer.Internals.Providers.Metadata;
using Moq;

namespace InternalsViewer.Internals.Tests.Providers.Metadata;

[Trait("Category", "Unit")]
[Trait("Area", "Providers")]
public class SchemaProviderTests
{
    private const byte SchemaClassId = 50;

    private const long Partition = 72057594047234048;

    private const long InRow = 72057594053853184;

    private const long LargeObject = 72057594053918720;

    private const int OrdersId = 581577110;

    private const int ViewId = 597577167;

    private const int SalesId = 5;

    private const int IntTypeId = 56;

    private const int BigIntTypeId = 127;

    [Fact]
    public void Schemas_Are_Named_By_Id_And_Other_Entities_Are_Left_Out()
    {
        var schema = Create(entities: [Entity(1, SchemaClassId, "dbo"),
                                       Entity(SalesId, SchemaClassId, "sales"),
                                       Entity(65536, 6, "UserType")]);

        Assert.Equal(new Dictionary<int, string> { [1] = "dbo", [SalesId] = "sales" }, schema.GetSchemas());
    }

    [Fact]
    public void A_HoBt_Is_The_In_Row_Data_Unit_Of_Its_Partition()
    {
        var schema = Create([Unit(LargeObject, AllocationUnitType.LargeObjectData), Unit(InRow, AllocationUnitType.InRowData)]);

        Assert.Equal((InRow, (long?)null), (schema.GetHoBt(Partition)?.AllocationUnitId, schema.GetHoBt(InRow)?.AllocationUnitId));
    }

    [Fact]
    public void An_Allocation_Unit_Is_Found_By_Its_Id()
    {
        var schema = Create([Unit(InRow, AllocationUnitType.InRowData), Unit(LargeObject, AllocationUnitType.LargeObjectData)]);

        Assert.Equal((AllocationUnitType.LargeObjectData, (AllocationUnitType?)null),
                     (schema.GetAllocationUnit(LargeObject)?.AllocationUnitType, schema.GetAllocationUnit(Partition)?.AllocationUnitType));
    }

    [Fact]
    public void A_Unit_With_No_Table_Is_Neither_A_HoBt_Nor_An_Allocation_Unit()
    {
        var schema = Create([Unit(InRow, AllocationUnitType.InRowData) with { TableName = string.Empty }]);

        Assert.Equal((null, null), (schema.GetHoBt(Partition), schema.GetAllocationUnit(InRow)));
    }

    [Fact]
    public void An_Object_Is_Named_With_Its_Schema_Even_When_It_Has_No_Storage()
    {
        var schema = Create(objects: [SchemaObject(OrdersId, 1, "Orders"), SchemaObject(ViewId, SalesId, "OrderTotals")],
                            entities: [Entity(1, SchemaClassId, "dbo"),
                                       Entity(SalesId, SchemaClassId, "sales")]);

        Assert.Equal(("dbo.Orders", "sales.OrderTotals", null),
                     (schema.GetObjectName(OrdersId), schema.GetObjectName(ViewId), schema.GetObjectName(7)));
    }

    [Fact]
    public void A_Column_Is_Named_From_The_Object_Its_HoBt_Belongs_To()
    {
        var schema = Create([Unit(InRow, AllocationUnitType.InRowData)],
                            columns: [Column(1, "OrderId"), Column(2, "OrderDate"), Column(2, "Other") with { ObjectId = ViewId }]);

        Assert.Equal(("OrderDate", null, null),
                     (schema.GetColumnName(Partition, 2), schema.GetColumnName(Partition, 3), schema.GetColumnName(InRow, 2)));
    }

    [Fact]
    public void A_Key_Type_Is_The_Type_Of_The_Column_At_The_Key_Ordinal()
    {
        var schema = Create([Unit(InRow, AllocationUnitType.InRowData)],
                            columnLayouts: [Layout(1, 0, BigIntTypeId), Layout(2, 1, IntTypeId)]);

        Assert.Equal((SqlDbType.Int, (SqlDbType?)null, (SqlDbType?)null),
                     (schema.GetKeyType(Partition, 1)?.DataType,
                      schema.GetKeyType(Partition, 2)?.DataType,
                      schema.GetKeyType(InRow, 1)?.DataType));
    }

    [Theory]
    [InlineData(CompressionType.None, false)]
    [InlineData(CompressionType.Row, true)]
    [InlineData(CompressionType.Page, true)]
    [InlineData(CompressionType.Columnstore, false)]
    public void A_HoBt_Is_Compressed_When_Its_Rows_Or_Pages_Are(CompressionType compression, bool expected)
    {
        var schema = Create([Unit(InRow, AllocationUnitType.InRowData) with { CompressionType = compression }]);

        Assert.Equal((expected, false), (schema.IsCompressed(Partition), schema.IsCompressed(InRow)));
    }

    private static SchemaProvider Create(List<AllocationUnit>? units = null,
                                         List<InternalObject>? objects = null,
                                         List<InternalEntityObject>? entities = null,
                                         List<InternalColumn>? columns = null,
                                         List<InternalColumnLayout>? columnLayouts = null)
        => new(new DatabaseSource(new Mock<IConnectionType>().Object)
        {
            AllocationUnits = (units ?? []).ToDictionary(u => u.AllocationUnitId),
            Metadata = new InternalMetadata
            {
                Objects = (objects ?? []).ToDictionary(o => o.ObjectId),
                Entities = (entities ?? []).ToDictionary(e => (e.Id, e.ClassId)),
                Columns = (columns ?? []).ToLookup(c => c.ObjectId),
                ColumnLayouts = (columnLayouts ?? []).ToLookup(c => c.PartitionId)
            }
        });

    private static AllocationUnit Unit(long allocationUnitId, AllocationUnitType type)
        => new()
        {
            AllocationUnitId = allocationUnitId,
            PartitionId = Partition,
            ObjectId = OrdersId,
            AllocationUnitType = type,
            SchemaName = "dbo",
            TableName = "Orders",
            IndexName = "PK_Orders"
        };

    private static InternalObject SchemaObject(int objectId, int schemaId, string name)
        => new() { ObjectId = objectId, SchemaId = schemaId, Name = name };

    private static InternalEntityObject Entity(int id, byte classId, string name) => new() { Id = id, ClassId = classId, Name = name };

    private static InternalColumn Column(int columnId, string name) => new() { ObjectId = OrdersId, ColumnId = columnId, Name = name };

    private static InternalColumnLayout Layout(int columnId, short keyOrdinal, int typeId)
        => new() { PartitionId = Partition, ColumnId = columnId, KeyOrdinal = keyOrdinal, TypeInfo = typeId };
}
