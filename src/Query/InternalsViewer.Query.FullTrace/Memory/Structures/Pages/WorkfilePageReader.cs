using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Internals.Engine.Records.FixedVarRecordType;
using InternalsViewer.Internals.Services.Loaders.Records.FixedVar;
using InternalsViewer.Internals.Services.Pages.Parsers;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Pages;

public static class WorkfilePageReader
{
    internal const string ClassName = "Page";

    private const byte HeaderVersion = 1;

    private static FixedVarDataRecordLoader Loader { get; } = new(NullLogger<FixedVarDataRecordLoader>.Instance);

    private static FixedVarIndexRecordLoader IndexLoader { get; } = new(NullLogger<FixedVarIndexRecordLoader>.Instance);

    public static WorkfilePage? Read(byte[] data, RowRecordLayout? layout, SortRecordLayout? sortLayout = null)
    {
        if (data.Length != PageData.Size || data[0] != HeaderVersion)
        {
            return null;
        }

        var header = PageHeaderParser.Parse(data, true);

        if (header.PageType is not (PageType.WorkFile or PageType.Sort))
        {
            return null;
        }

        var page = new DataPage
        {
            Data = data,
            PageHeader = header,
            PageAddress = header.PageAddress,
            IsMarkEnabled = true
        };

        var records = header.PageType == PageType.WorkFile
            ? GetRecords(page, (offset, slot) => GetWorkfileRecord(page, offset, slot, layout))
            : GetRecords(page, (offset, slot) => GetSortRecord(page, offset, slot, sortLayout));

        return new WorkfilePage(page, records, layout);
    }

    public static int? GetSlotCount(IMemoryReader memory, ulong page)
        => memory.TryRead(page + PageHeaderParser.SlotCountOffset, out ushort count) ? count : null;

    internal static string? GetRecordText(MemoryHistoryStore store, ulong address, TracePosition position)
    {
        if (store.GetBlock(address, position) is not (>= 0 and var block) || store.Blocks[block].Size != PageData.Size)
        {
            return null;
        }

        var pageAddress = store.Blocks[block].Address;

        var data = new byte[PageData.Size];

        var reader = new MemoryHistoryReader(store, position);

        if (reader.Read(pageAddress, data.AsSpan(0, PageHeader.Size)) != PageHeader.Size || data[0] != HeaderVersion)
        {
            return null;
        }

        var header = PageHeaderParser.Parse(data, true);

        var tableSize = header.SlotCount * sizeof(ushort);

        var tableStart = PageData.Size - tableSize;

        if (header.PageType is not (PageType.WorkFile or PageType.Sort)
            || tableSize > PageData.Size - PageHeader.Size
            || reader.Read(pageAddress + (ulong)tableStart, data.AsSpan(tableStart)) != tableSize)
        {
            return null;
        }

        var slot = Array.IndexOf(new DataPage { Data = data, PageHeader = header }.OffsetTable, (ushort)(address - pageAddress));

        return slot >= 0 ? $"0x{address:X} ({header.PageTypeName} Page Slot {slot})" : null;
    }

    internal static PageType? GetPageType(MemoryHistoryStore store, int block)
    {
        var writes = store.GetWrites(block);

        Span<byte> type = stackalloc byte[1];

        for (var index = writes.Count - 1; index >= 0; index--)
        {
            var write = writes[index];

            var at = PageHeaderParser.PageTypeOffset - write.Offset;

            if (at < 0 || at >= write.Length)
            {
                continue;
            }

            store.CopyBytes(write, at, type);

            if (type[0] != 0)
            {
                return (PageType)type[0];
            }
        }

        return null;
    }

    private static List<FixedVarRecord> GetRecords(DataPage page, Func<ushort, int, FixedVarRecord> getRecord)
    {
        var records = new List<FixedVarRecord>();

        var end = PageData.Size - page.PageHeader.SlotCount * sizeof(ushort);

        for (var slot = 0; slot < page.OffsetTable.Length; slot++)
        {
            var offset = page.OffsetTable[slot];

            if (offset < PageHeader.Size || offset >= end)
            {
                continue;
            }

            try
            {
                records.Add(getRecord(offset, slot));
            }
            catch (Exception exception) when (exception is ArgumentException or IndexOutOfRangeException)
            {
            }
        }

        return records;
    }

    private static FixedVarRecord GetSortRecord(DataPage page, ushort offset, int slot, SortRecordLayout? layout)
        => layout is not null && layout.Fits(page.PageHeader)
            ? IndexLoader.LoadLeaf(page, offset, slot, layout.Columns)
            : IndexLoader.LoadStructure(page, offset, slot);

    private static FixedVarRecord GetWorkfileRecord(DataPage page, ushort offset, int slot, RowRecordLayout? layout)
    {
        var record = layout is not null && layout.Fits(page.Data, offset)
            ? Loader.Load(page, offset, layout.Structure)
            : Loader.LoadStructure(page, offset);

        record.Slot = slot;

        return record;
    }
}
