using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Internals.Engine.Records.CdRecordType;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Internals.Metadata.Internals.Tables;
using InternalsViewer.Query.FullTrace.Arguments.Enums;

namespace InternalsViewer.Query.FullTrace.Arguments;

/// <summary>
/// Maps storage identifiers to names and column metadata
/// </summary>
public sealed class StorageIdMap
{
    private const ulong SmallestId = 1UL << 32;

    private StorageIdMap(Dictionary<ulong, StorageId> ids,
                         Dictionary<int, string> objectNames,
                         Func<int, int, string?> getColumnName,
                         ILookup<long, InternalColumnLayout> columnLayouts)
    {
        Ids = ids;

        ObjectNames = objectNames;

        ColumnNames = getColumnName;

        ColumnLayouts = columnLayouts;
    }

    public static StorageIdMap Empty { get; } = new([], [], (_, _) => null, NoColumnLayouts);

    private static ILookup<long, InternalColumnLayout> NoColumnLayouts
        => Enumerable.Empty<InternalColumnLayout>().ToLookup(c => c.PartitionId);

    private Dictionary<ulong, StorageId> Ids { get; }

    private Dictionary<int, string> ObjectNames { get; }

    private Func<int, int, string?> ColumnNames { get; }

    private ILookup<long, InternalColumnLayout> ColumnLayouts { get; }

    public static StorageIdMap Build(IEnumerable<AllocationUnit> allocationUnits,
                                     Func<int, int, string?>? getColumnName = null,
                                     ILookup<long, InternalColumnLayout>? columnLayouts = null)
    {
        var named = allocationUnits.Where(a => a.TableName.Length > 0).ToList();

        var ids = named.Where(a => a.AllocationUnitType == AllocationUnitType.InRowData)
                       .DistinctBy(a => a.PartitionId)
                       .ToDictionary(a => (ulong)a.PartitionId, a => new StorageId(StorageIdType.HoBt, a));

        var objectNames = new Dictionary<int, string>();

        foreach (var allocationUnit in named)
        {
            ids.TryAdd((ulong)allocationUnit.AllocationUnitId, new StorageId(StorageIdType.AllocationUnit, allocationUnit));

            objectNames.TryAdd(allocationUnit.ObjectId, StorageId.GetTableName(allocationUnit));
        }

        return new StorageIdMap(ids, objectNames, getColumnName ?? ((_, _) => null), columnLayouts ?? NoColumnLayouts);
    }

    public StorageId? GetHoBt(ulong hobtId)
        => Ids.TryGetValue(hobtId, out var id) && id.Type == StorageIdType.HoBt ? id : null;

    public string? GetObjectName(int objectId) => ObjectNames.GetValueOrDefault(objectId);

    public string? GetColumnName(ulong hobtId, int columnId)
        => GetHoBt(hobtId) is { } hobt ? ColumnNames(hobt.AllocationUnit.ObjectId, columnId) : null;

    public TypeInfo? GetKeyType(ulong hobtId, int keyOrdinal)
        => GetHoBt(hobtId) is not null
           && ColumnLayouts[(long)hobtId].FirstOrDefault(c => c.KeyOrdinal == keyOrdinal) is { } column
            ? column.TypeInfo.ToTypeInfo()
            : null;

    public bool IsCompressed(ulong hobtId)
        => GetHoBt(hobtId) is { AllocationUnit.CompressionType: CompressionType.Row or CompressionType.Page };

    public StorageId? GetStorageId(ulong value) => value >= SmallestId ? Ids.GetValueOrDefault(value) : null;
}
