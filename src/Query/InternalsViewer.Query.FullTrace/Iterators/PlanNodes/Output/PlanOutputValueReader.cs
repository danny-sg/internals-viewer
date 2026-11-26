using System.Buffers.Binary;
using System.Data;
using InternalsViewer.Internals.Converters;
using InternalsViewer.Internals.Engine.Records.FixedVarRecordType;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.Interfaces;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output.Enums;

namespace InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;

public static class PlanOutputValueReader
{
    private const byte NullStatus = 3;

    private const int InlineSize = sizeof(ulong);

    private const int MaximumLength = 8000;

    private const string NullText = "NULL";

    private const int CountSize = sizeof(ushort);

    private const int BitsPerByte = 8;

    private const ushort ComplexColumnFlag = 0x8000;

    private const int NumericHeaderSize = 4;

    private const int NumericInlineSize = sizeof(ulong) + sizeof(uint);

    private const byte MaximumPrecision = 38;

    public static string? Read(ITraceMemoryReader memory, PlanOutputStage stage)
    {
        if (stage.ColumnType is not { } type
            || !SqlTypeHelpers.TryGetSqlType(type.TypeId, out var sqlType)
            || stage.Value is not { } source
            || source.Follow(memory) is not { } address)
        {
            return null;
        }

        return source.Type switch
        {
            PlanOutputLinkType.BufferEntry => ReadEntry(memory, type, sqlType, address),
            PlanOutputLinkType.Expression => IsWritten(memory, address) ? ReadEntry(memory, type, sqlType, address) : null,
            _ => ReadRowColumn(memory, address, source.Offset ?? 0, type, sqlType)
        };
    }

    public static string? ReadVariant(IMemoryReader memory,
                                      VariantLocator variant,
                                      SqlDbType sqlType,
                                      byte precision = 0,
                                      byte scale = 0)
    {
        if (variant.Status == VariantStatus.Null)
        {
            return NullText;
        }

        if (variant.Status == VariantStatus.Empty)
        {
            return variant.Status.GetDescription();
        }

        if (variant.Status != VariantStatus.Value)
        {
            return null;
        }

        if (sqlType == SqlDbType.Decimal && TryReadNumeric(variant, out var numeric))
        {
            return numeric;
        }

        if (variant.Length == 0)
        {
            return SqlTypeHelpers.IsVariableLength(sqlType)
                ? string.Empty
                : DataConverter.BinaryToString(BitConverter.GetBytes(variant.Value), sqlType, precision, scale);
        }

        var data = new byte[Math.Min((int)variant.Length, MaximumLength)];

        return memory.Read(variant.Value, data) == data.Length ? DataConverter.BinaryToString(data, sqlType, precision, scale) : null;
    }

    private static bool TryReadNumeric(VariantLocator variant, out string? text)
    {
        text = null;

        Span<byte> inline = stackalloc byte[NumericInlineSize];

        BinaryPrimitives.WriteUInt64LittleEndian(inline, variant.Value);

        BinaryPrimitives.WriteUInt32LittleEndian(inline[sizeof(ulong)..], variant.Length);

        var (length, precision, scale, sign) = (inline[0], inline[1], inline[2], inline[3]);

        if (length < 2 || precision is 0 or > MaximumPrecision || scale > precision || sign > 1)
        {
            return false;
        }

        if (length - 1 > NumericInlineSize - NumericHeaderSize)
        {
            return true;
        }

        var data = new byte[length];

        data[0] = sign;

        inline.Slice(NumericHeaderSize, length - 1).CopyTo(data.AsSpan(1));

        text = DataConverter.BinaryToString(data, SqlDbType.Decimal, precision, scale);

        return true;
    }

    public static PlanOutputRecord? ReadRecord(ITraceMemoryReader memory,
                                               TraceBufferPool bufferPool,
                                               TracePosition position,
                                               PlanOutputStage stage)
        => stage.Record is { } source
           && (source.Offset is not null || source.ColumnId > 0)
           && source.Follow(memory) is { } found
           && (source.IsHeapRow ? GetHeapRecord(memory, bufferPool, position, found) : found) is { } record
           && bufferPool.GetFrameReference(record, position) is { } location
            ? new PlanOutputRecord(location, source.Offset ?? 0, source.ColumnId)
            : null;

    public static ulong? GetRecord(ITraceMemoryReader memory, TraceBufferPool bufferPool, TracePosition position, PlanOutputLink link)
    {
        if (link.Type != PlanOutputLinkType.Record)
        {
            return null;
        }

        if (link.Field == memory.Layout.HeapRow.SlotField)
        {
            return GetHeapRecord(memory, bufferPool, position, link.Source);
        }

        return memory.TryRead(link.Source + (ulong)link.SourceOffset, out ulong record) && record != 0 ? record : null;
    }

    private static ulong? GetHeapRecord(ITraceMemoryReader memory, TraceBufferPool bufferPool, TracePosition position, ulong row)
    {
        var heapRow = memory.Layout.HeapRow;

        return memory.TryRead(row + (ulong)heapRow.PageHandleField.Offset, out ulong pageHandle)
               && memory.TryRead(pageHandle + (ulong)memory.Layout.PageLocation.PageHandleBufferField.Offset, out ulong buffer)
               && memory.TryRead(row + (ulong)heapRow.SlotField.Offset, out int slot)
            ? bufferPool.GetRecord(buffer, slot, position)
            : null;
    }

    private static string? ReadEntry(ITraceMemoryReader memory, SqlTypeInfo type, SqlDbType sqlType, ulong entry)
    {
        var buffer = memory.Layout.RowBuffer;

        if (!memory.TryRead(entry, out byte status))
        {
            return null;
        }

        if (status == NullStatus)
        {
            return NullText;
        }

        if (IsFixed(type) && type.MaxLength <= InlineSize)
        {
            return Decode(memory, entry + (ulong)buffer.ValueField.Offset, type.MaxLength, type, sqlType);
        }

        if (!memory.TryRead(entry + (ulong)buffer.ValueField.Offset, out ulong data)
            || !memory.TryRead(entry + (ulong)buffer.LengthField.Offset, out ulong length))
        {
            return null;
        }

        return length == 0 && !IsFixed(type)
            ? string.Empty
            : Decode(memory, data, (int)Math.Min(length == 0 ? type.MaxLength : length, MaximumLength), type, sqlType);
    }

    private static string? ReadRowColumn(IMemoryReader memory, ulong row, int offset, SqlTypeInfo type, SqlDbType sqlType)
    {
        if (offset >= 0)
        {
            return IsVariable(type) ? null : Decode(memory, row + (ulong)offset, type.MaxLength, type, sqlType);
        }

        if (!memory.TryRead(row + FixedVarRecord.ColumnCountOffsetPosition, out ushort fixedEnd)
            || !memory.TryRead(row + fixedEnd, out ushort columnCount))
        {
            return null;
        }

        var variableCountOffset = fixedEnd + CountSize + (columnCount + BitsPerByte - 1) / BitsPerByte;

        var index = -offset - 1;

        if (!memory.TryRead(row + (ulong)variableCountOffset, out ushort variableCount) || index >= variableCount)
        {
            return null;
        }

        var endsOffset = variableCountOffset + CountSize;

        var start = index == 0 ? endsOffset + variableCount * CountSize : ReadEnd(memory, row, endsOffset, index - 1);

        var end = ReadEnd(memory, row, endsOffset, index);

        if (start < 0 || end < start)
        {
            return null;
        }

        return end == start ? string.Empty : Decode(memory, row + (ulong)start, end - start, type, sqlType);
    }

    private static int ReadEnd(IMemoryReader memory, ulong row, int endsOffset, int index)
        => memory.TryRead(row + (ulong)(endsOffset + index * CountSize), out ushort end) ? end & ~ComplexColumnFlag : -1;

    private static bool IsVariable(SqlTypeInfo type) => type.TypeId is 34 or 35 or 98 or 99 or 165 or 167 or 231 or 240 or 241 or 244;

    private static string? Decode(IMemoryReader memory, ulong address, int length, SqlTypeInfo type, SqlDbType sqlType)
    {
        if (length <= 0)
        {
            return null;
        }

        var data = new byte[length];

        return memory.Read(address, data) == length ? DataConverter.BinaryToString(data, sqlType, type.Precision, type.Scale) : null;
    }

    private static bool IsWritten(ITraceMemoryReader memory, ulong entry)
        => memory.TryRead(entry + (ulong)memory.Layout.RowBuffer.TypeField.Offset, out byte typeId) && typeId != 0;

    private static bool IsFixed(SqlTypeInfo type) => type.TypeId is not (34 or 35 or 98 or 99 or 165 or 167 or 173 or 175
                                                                         or 231 or 239 or 240 or 241 or 244);
}
