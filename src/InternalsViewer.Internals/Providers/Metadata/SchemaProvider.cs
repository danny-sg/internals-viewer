using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Internals.Engine.Records.CdRecordType;
using InternalsViewer.Internals.Metadata.Internals;

namespace InternalsViewer.Internals.Providers.Metadata;

public sealed class SchemaProvider(DatabaseSource database)
{
    private Dictionary<long, AllocationUnit> HoBts
        => field ??= database.AllocationUnits
                             .Values
                             .Where(a => a.TableName.Length > 0 && a.AllocationUnitType == AllocationUnitType.InRowData)
                             .DistinctBy(a => a.PartitionId)
                             .ToDictionary(a => a.PartitionId);

    public Dictionary<int, string> GetSchemas()
    {
        return database.Metadata
                       .Entities
                       .Where(e => e.Key.ClassId == MetadataConstants.SchemaClassId)
                       .ToDictionary(e => e.Key.Id, e => e.Value.Name);
    }

    public AllocationUnit? GetHoBt(long hobtId) => HoBts.GetValueOrDefault(hobtId);

    public AllocationUnit? GetAllocationUnit(long allocationUnitId)
        => database.AllocationUnits.GetValueOrDefault(allocationUnitId) is { TableName.Length: > 0 } allocationUnit
            ? allocationUnit
            : null;

    public string? GetObjectName(int objectId)
        => database.Metadata.Objects.TryGetValue(objectId, out var item)
           && database.Metadata.Entities.TryGetValue((item.SchemaId, MetadataConstants.SchemaClassId), out var schema)
            ? $"{schema.Name}.{item.Name}"
            : null;

    public string? GetColumnName(long hobtId, int columnId)
        => GetHoBt(hobtId) is { } hobt
            ? database.Metadata.Columns[hobt.ObjectId].FirstOrDefault(c => c.ColumnId == columnId)?.Name
            : null;

    public TypeInfo? GetKeyType(long hobtId, int keyOrdinal)
        => GetHoBt(hobtId) is not null
           && database.Metadata.ColumnLayouts[hobtId].FirstOrDefault(c => c.KeyOrdinal == keyOrdinal) is { } column
            ? column.TypeInfo.ToTypeInfo()
            : null;

    public bool IsCompressed(long hobtId) => GetHoBt(hobtId) is { CompressionType: CompressionType.Row or CompressionType.Page };
}
