using InternalsViewer.Query.Events.BatchMode;
using InternalsViewer.Query.Events.BatchMode.Enums;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Locators.Values;

public readonly record struct ColumnStoreObjectLocator(Locator Locator)
{
    private const ulong ObjectTypeMask = 0xFFFF;

    private const int PackedHoBtIdShift = 16;

    public ulong HoBtId => Locator.Value & ~ObjectTypeMask;

    public ColumnStoreObjectType ObjectType => (ColumnStoreObjectType)(Locator.Value & ObjectTypeMask);

    public int ColumnId => (int)(uint)Locator.Detail;

    public int ObjectId => (int)(Locator.Detail >> 32);

    public int? RowGroupId => ObjectType is ColumnStoreObjectType.ColumnSegment or ColumnStoreObjectType.DeleteBitmap
        ? ObjectId
        : null;

    public string SearchText => RowGroupId switch
    {
        { } rowGroup when ColumnId >= 0 => $"rowgroup:{rowGroup} column:{ColumnId}",
        { } rowGroup => $"rowgroup:{rowGroup}",
        _ => $"column:{ColumnId}"
    };

    public static Locator? Read(ITraceMemoryReader memory, int argumentSlot, ulong address)
    {
        var layout = memory.Layout.ColumnStoreObjectKey;

        return memory.TryRead(address, layout.HoBtIdField, out ulong packedHoBtId)
               && memory.TryRead(address, layout.ObjectTypeField, out ulong objectType)
               && memory.TryRead(address, layout.ColumnIdField, out ulong columnId)
               && memory.TryRead(address, layout.ObjectIdField, out ulong objectId)
            ? Create(argumentSlot, packedHoBtId << PackedHoBtIdShift, (ColumnStoreObjectType)objectType, (int)columnId, (int)objectId)
            : null;
    }

    public static Locator Create(int argumentSlot, ulong hobtId, ColumnStoreObjectType objectType, int columnId, int objectId)
        => new(argumentSlot,
               LocatorValueType.ColumnStoreObject,
               hobtId | (ushort)objectType,
               ((ulong)(uint)objectId << 32) | (uint)columnId);

    public override string ToString() => ColumnStoreObjectLabel.Get(ObjectType, ColumnId, ObjectId);
}
