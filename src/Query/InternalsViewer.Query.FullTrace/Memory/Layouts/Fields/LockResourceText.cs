using System.Buffers.Binary;
using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.Events.Locks;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

public static class LockResourceText
{
    public static string? GetText(EngineLayout layout, ReadOnlySpan<byte> bytes, SchemaProvider? schema = null)
    {
        if (layout.LockResource is not { ResourceFields: [var first, var second, var third] } lockResource
            || !TryRead(bytes, lockResource.ResourceTypeField, out var resourceType)
            || resourceType == 0
            || !TryRead(bytes, first, out var resource0)
            || !TryRead(bytes, second, out var resource1)
            || !TryRead(bytes, third, out var resource2))
        {
            return null;
        }

        var resource = LockResource.Create((LockResourceType)(int)resourceType, resource0, resource1, resource2);

        var typeText = MemoryValueText.GetText(layout, lockResource.ResourceTypeField, resourceType, schema);

        var detail = resource switch
        {
            { PageAddress: { } page } => $"{page}",
            { RowIdentifier: { } row } => $"{row}",
            { KeyHash: { } hash } => hash,
            { ResourceType: LockResourceType.Object } => GetObjectText(resource.ObjectId, schema),
            { ResourceType: LockResourceType.Database } => TryRead(bytes, lockResource.DatabaseIdField, out var databaseId)
                ? $"{databaseId}"
                : null,
            _ => null
        };

        return detail is null ? typeText : $"{typeText} {detail}";
    }

    private static string GetObjectText(int objectId, SchemaProvider? schema)
        => schema?.GetObjectName(objectId) is { } name ? $"{objectId} ({name})" : $"{objectId}";

    private static bool TryRead(ReadOnlySpan<byte> bytes, MemoryField field, out ulong value)
    {
        value = 0;

        if (field.Length > sizeof(ulong) || field.Offset + field.Length > bytes.Length)
        {
            return false;
        }

        Span<byte> buffer = stackalloc byte[sizeof(ulong)];

        buffer.Clear();

        bytes.Slice(field.Offset, field.Length).CopyTo(buffer);

        value = BinaryPrimitives.ReadUInt64LittleEndian(buffer);

        return true;
    }
}
