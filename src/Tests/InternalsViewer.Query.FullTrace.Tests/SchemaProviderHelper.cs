using System.Data;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Internals.Engine.Records.CdRecordType;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Internals.Metadata.Internals.Tables;
using InternalsViewer.Internals.Providers.Metadata;

namespace InternalsViewer.Query.FullTrace.Tests;

internal static class SchemaProviderHelper
{
    private const byte SchemaClassId = 50;

    private const int SchemaId = 1;

    private const string SchemaName = "dbo";

    public static SchemaProvider Create(List<AllocationUnit> allocationUnits,
                                        List<InternalObject>? tables = null,
                                        List<InternalColumn>? columns = null,
                                        List<InternalColumnLayout>? columnLayouts = null)
        => new(new DatabaseSource(null!)
        {
            AllocationUnits = allocationUnits.ToDictionary(a => a.AllocationUnitId),
            Metadata = new InternalMetadata
            {
                Objects = (tables ?? []).ToDictionary(t => t.ObjectId),
                Entities = new() { [(SchemaId, SchemaClassId)] = new InternalEntityObject { Name = SchemaName } },
                Columns = (columns ?? []).ToLookup(c => c.ObjectId),
                ColumnLayouts = (columnLayouts ?? []).ToLookup(c => c.PartitionId)
            }
        });

    public static AllocationUnit Unit(long partitionId,
                                      long allocationUnitId,
                                      string table,
                                      string index = "",
                                      AllocationUnitType type = AllocationUnitType.InRowData,
                                      int objectId = 0,
                                      CompressionType compression = CompressionType.None)
        => new()
        {
            PartitionId = partitionId,
            AllocationUnitId = allocationUnitId,
            AllocationUnitType = type,
            ObjectId = objectId,
            SchemaName = SchemaName,
            TableName = table,
            IndexName = index,
            DisplayName = index.Length == 0 ? $"{SchemaName}.{table}" : $"{SchemaName}.{table}.{index}",
            CompressionType = compression
        };

    public static InternalObject Table(int objectId, string name) => new() { ObjectId = objectId, Name = name, SchemaId = SchemaId };

    public static InternalColumn Column(int objectId, int columnId, string name)
        => new() { ObjectId = objectId, ColumnId = columnId, Name = name };

    public static InternalColumnLayout KeyColumn(long partitionId, short keyOrdinal, TypeInfo type)
        => new()
        {
            PartitionId = partitionId,
            KeyOrdinal = keyOrdinal,
            TypeInfo = GetTypeId(type.DataType) | (type.MaxLength << 8)
        };

    private static int GetTypeId(SqlDbType type)
        => SqlTypeHelpers.TryGetTypeId(type, out var typeId) ? typeId : throw new ArgumentOutOfRangeException(nameof(type));
}
