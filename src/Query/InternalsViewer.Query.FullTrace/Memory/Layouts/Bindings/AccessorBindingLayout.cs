using InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings;

public static class AccessorBindingLayout
{
    public const string ClassName = "AccBindings";

    public const string ColumnsClassName = "ColumnBinding";

    internal const int StatusSize = sizeof(byte);

    internal const int LengthSize = sizeof(ulong);

    private const int MaximumColumns = 4096;

    public static (int ColumnCount, ulong Columns)? ReadHeader(ITraceMemoryReader memory, ulong address)
    {
        var layout = memory.Layout.RowBindings;

        return memory.TryRead(address, layout.ColumnCountField, out ushort count)
               && memory.TryRead(address, layout.ColumnBindingsField, out ulong columns)
            ? (Math.Min((int)count, MaximumColumns), columns)
            : null;
    }

    internal static List<ColumnBinding> ReadColumns(ITraceMemoryReader memory, ulong address, int count)
    {
        var size = memory.Layout.ColumnBinding.Size;

        var columns = new List<ColumnBinding>(count);

        for (var index = 0; index < count; index++)
        {
            if (ReadColumn(memory, address + (ulong)(index * size), index) is { } column)
            {
                columns.Add(column);
            }
        }

        return columns;
    }

    public static ScanBindingReference? ReadScan(ITraceMemoryReader memory, ulong iterator)
    {
        var rowsetIterator = memory.Layout.RowsetIterator;

        if (!memory.TryRead(iterator, rowsetIterator.RowBindingsField, out ulong bindings)
            || bindings == 0
            || ReadHeader(memory, bindings) is not { } header)
        {
            return null;
        }

        memory.TryRead(iterator, rowsetIterator.RowBufferField, out ulong rowBuffer);

        return new ScanBindingReference(iterator, bindings, header.Columns, rowBuffer);
    }

    public static List<ColumnBinding> ReadScanColumns(ITraceMemoryReader memory, ulong iterator)
        => ReadScan(memory, iterator) is { } scan && ReadHeader(memory, scan.Bindings) is { } header
            ? ReadColumns(memory, header.Columns, header.ColumnCount)
            : [];

    public static List<MemoryField> GetRowBufferFields(List<ColumnBinding> columns)
    {
        var fields = new List<MemoryField>();

        foreach (var column in columns)
        {
            var name = $"Column {column.Ordinal}";

            fields.Add(new MemoryField($"{name} Status", column.StatusOffset, StatusSize) { IsNumber = true });

            if (column.LengthOffset is { } length)
            {
                fields.Add(new MemoryField($"{name} Length", length, LengthSize) { IsNumber = true });
            }

            fields.Add(new MemoryField($"{name} Value", column.ValueOffset, column.ValueLength) { IsNumber = !column.IsByReference });
        }

        return [.. fields.OrderBy(f => f.Offset)];
    }

    private static ColumnBinding? ReadColumn(ITraceMemoryReader memory, ulong address, int index)
    {
        var layout = memory.Layout.ColumnBinding;

        if (!memory.TryRead(address, layout.RecordOffsetField, out int recordOffset)
            || !memory.TryRead(address, layout.OrdinalField, out ushort ordinal)
            || !memory.TryRead(address, layout.ValueOffsetField, out int valueOffset)
            || !memory.TryRead(address, layout.StatusOffsetField, out int statusOffset)
            || !memory.TryRead(address, layout.MaximumLengthField, out ushort maximumLength)
            || !memory.TryRead(address, layout.TypeField, out byte type)
            || !memory.TryRead(address, layout.FlagsField, out uint value))
        {
            return null;
        }

        var flags = (ColumnBindingFlags)value;

        memory.TryRead(address, layout.ColumnAttributesField, out ulong columnAttributes);

        memory.TryRead(address, layout.InfrequentDataField, out ulong infrequentData);

        var precision = ReadByte(memory, address, layout.PrecisionField);

        var scale = ReadByte(memory, address, layout.ScaleField);

        return new ColumnBinding(index,
                                 ordinal,
                                 recordOffset,
                                 valueOffset,
                                 statusOffset,
                                 GetLengthOffset(memory, infrequentData, flags),
                                 maximumLength,
                                 type,
                                 flags,
                                 columnAttributes,
                                 infrequentData,
                                 precision,
                                 scale);
    }

    private static byte ReadByte(ITraceMemoryReader memory, ulong address, MemoryField? field)
        => field is not null && memory.TryRead(address, field, out byte value) ? value : (byte)0;

    private static int? GetLengthOffset(ITraceMemoryReader memory, ulong infrequentData, ColumnBindingFlags flags)
        => (flags & ColumnBindingFlags.Length) != 0
           && infrequentData != 0
           && memory.TryRead(infrequentData, memory.Layout.ColumnBinding.LengthOffsetField, out int lengthOffset)
            ? lengthOffset
            : null;
}
