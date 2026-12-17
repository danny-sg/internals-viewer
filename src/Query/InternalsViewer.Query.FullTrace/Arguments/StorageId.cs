using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.Events.Properties;
using InternalsViewer.Query.FullTrace.Arguments.Enums;

namespace InternalsViewer.Query.FullTrace.Arguments;

/// <summary>
/// Maps a storage identifier to a table or index name
/// </summary>
public sealed record StorageId(StorageIdType Type, AllocationUnit AllocationUnit)
{
    private const string HoBtName = "HoBT";

    private const string AllocationUnitName = "Allocation Unit";

    private const string ThisType = "this";

    private const ulong SmallestId = 1UL << 32;

    public string Name
        => Type == StorageIdType.HoBt
            ? AllocationUnit.DisplayName
            : $"{AllocationUnit.DisplayName} ({EventPropertyFormatter.SplitWords(AllocationUnit.AllocationUnitType.ToString())})";

    public string TypeName => Type == StorageIdType.HoBt ? HoBtName : AllocationUnitName;

    public ulong HoBtId => (ulong)AllocationUnit.PartitionId;

    internal static StorageId? GetHoBt(SchemaProvider? schema, ulong hobtId)
        => schema?.GetHoBt((long)hobtId) is { } hobt ? new StorageId(StorageIdType.HoBt, hobt) : null;

    public static StorageId? Find(SchemaProvider? schema, ulong value)
        => value < SmallestId
            ? null
            : GetHoBt(schema, value)
              ?? (schema?.GetAllocationUnit((long)value) is { } allocationUnit
                      ? new StorageId(StorageIdType.AllocationUnit, allocationUnit)
                      : null);

    public static StorageId? FindArgument(SchemaProvider? schema,
                                          HoBtAccessMap hobtAccess,
                                          ArgumentSlot slot,
                                          ulong value,
                                          TracePosition position)
    {
        if (slot.IsHoBtId)
        {
            return GetHoBt(schema, value);
        }

        if (ArgumentValue.GetHoBtId(slot.Type, value) is { } hobtId)
        {
            return GetHoBt(schema, hobtId);
        }

        if (slot.Type == ThisType || ArgumentValue.IsPointer(slot.Type))
        {
            return hobtAccess.GetHoBtId(value, position) is { } accessed ? GetHoBt(schema, accessed) : null;
        }

        return ArgumentValue.IsAddressSized(slot.Type) ? Find(schema, value) : null;
    }
}
