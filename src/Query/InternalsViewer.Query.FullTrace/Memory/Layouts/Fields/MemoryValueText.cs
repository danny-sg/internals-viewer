using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

public static class MemoryValueText
{
    public static MemoryValueType GetValueType(MemoryField field)
        => field.IsBytes ? MemoryValueType.Bytes
            : field.Format is not null ? MemoryValueType.Formatted
            : field.Decoder == MemoryFieldDecoder.Operand ? MemoryValueType.Operand
            : field.Decoder == MemoryFieldDecoder.Bitmap ? MemoryValueType.Bitmap
            : field.Structure is not null ? MemoryValueType.Structure
            : field.IsHex ? MemoryValueType.Hex
            : field.IsFunction || field.IsLiteral ? MemoryValueType.Function
            : field.IsText ? MemoryValueType.Text
            : field.IsPointer ? MemoryValueType.Pointer
            : MemoryValueType.Number;

    public static string GetText(EngineLayout layout, MemoryField field, ulong value, SchemaProvider? schema = null)
        => GetValueType(field) switch
        {
            MemoryValueType.Formatted => field.Format!.GetText(layout, value, schema),
            MemoryValueType.Operand => $"{(int)(uint)value}",
            MemoryValueType.Hex => GetHexText(field, value),
            MemoryValueType.Number => $"{value}",
            _ => GetAddressText(value)
        };

    public static string GetHexText(MemoryField field, ulong value) => field.Length switch
    {
        <= sizeof(byte) => $"0x{value:X2}",
        <= sizeof(ushort) => $"0x{value:X4}",
        <= sizeof(uint) => $"0x{value:X8}",
        _ => GetAddressText(value)
    };

    public static string GetAddressText(ulong address) => $"0x{address:X16}";
}
