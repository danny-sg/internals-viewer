using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Query.FullTrace.Arguments.Enums;

namespace InternalsViewer.Query.FullTrace.Arguments;

public sealed class StorageIdMap
{
    private const ulong SmallestId = 1UL << 32;

    private StorageIdMap(Dictionary<ulong, StorageId> ids, Dictionary<int, string> objectNames, Func<int, int, string?> getColumnName)
    {
        Ids = ids;

        ObjectNames = objectNames;

        ColumnNames = getColumnName;
    }

    public static StorageIdMap Empty { get; } = new([], [], (_, _) => null);

    private Dictionary<ulong, StorageId> Ids { get; }

    private Dictionary<int, string> ObjectNames { get; }

    private Func<int, int, string?> ColumnNames { get; }

    public static StorageIdMap Build(IEnumerable<AllocationUnit> allocationUnits, Func<int, int, string?>? getColumnName = null)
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

        return new StorageIdMap(ids, objectNames, getColumnName ?? ((_, _) => null));
    }

    public StorageId? GetHoBt(ulong hobtId)
        => Ids.TryGetValue(hobtId, out var id) && id.Type == StorageIdType.HoBt ? id : null;

    public string? GetObjectName(int objectId) => ObjectNames.GetValueOrDefault(objectId);

    public string? GetColumnName(ulong hobtId, int columnId)
        => GetHoBt(hobtId) is { } hobt ? ColumnNames(hobt.AllocationUnit.ObjectId, columnId) : null;

    public StorageId? GetStorageId(ulong value) => value >= SmallestId ? Ids.GetValueOrDefault(value) : null;
}
