using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Usage;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Structures.Pages;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Lifetimes;
using InternalsViewer.Query.Interfaces;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;

public static class TraceSortTableReader
{
    public const string IteratorClass = "CQScanSortNew";

    public const string ComparePageClass = "ROWCMP";

    private const string RowsetClass = "RowsetSorted";

    private const string TopNRowsetClass = "RowsetTopN";

    private const string TopNDescriptorClass = "TOPNDES";

    private const string DescriptorClass = "SORTDES";

    public static bool IsIterator(EngineLayout layout, string? className) => layout.IsClass(className, IteratorClass);

    public static ulong GetEntryAddress(EngineLayout layout, ulong page, int offset)
        => page + (ulong)(offset / layout.SortEntry.Size * layout.SortEntry.Size);

    public static ulong GetPage(ulong address) => address - address % PageData.Size;

    public static ulong? GetIterator(MemoryHistoryStore store, AddressMap addressMap, IEnumerable<TraceOperatorLifetime> lifetimes)
    {
        foreach (var lifetime in lifetimes)
        {
            foreach (var instance in lifetime.Instances)
            {
                if (store.GetBlock(instance, lifetime.Constructed.Position) is >= 0 and var block
                    && store.Blocks[block] is { } info
                    && info.Address == instance
                    && IsIterator(store.Layout, addressMap.GetLabel(info.Address, info.FromPosition, info.ToPosition)))
                {
                    return instance;
                }
            }
        }

        return null;
    }

    public static List<(int Block, TraceSortPartType Type)> GetPages(MemoryHistoryStore store, AddressMap addressMap, ulong iterator)
    {
        var pages = new List<(int Block, TraceSortPartType Type)>();

        for (var block = 0; block < store.Blocks.Count; block++)
        {
            var info = store.Blocks[block];

            if (info.Iterator != iterator || info.Size != PageData.Size)
            {
                continue;
            }

            var label = addressMap.GetLabel(info.Address, info.FromPosition, info.ToPosition);

            if (label == WorkfilePageReader.ClassName)
            {
                pages.Add((block, TraceSortPartType.RecordPage));
            }
            else if (label == ComparePageClass)
            {
                pages.Add((block, TraceSortPartType.ComparePage));
            }
        }

        return pages;
    }

    public static List<ulong> GetUntrackedRecordPages(MemoryHistoryReader memory, List<ulong> comparePages)
        => GetUntrackedRecordPages(memory, ReadEntries(memory, comparePages));

    public static List<TraceMemoryUsage> GetMemory(MemoryHistoryStore store, AddressMap addressMap, ulong iterator)
    {
        var blocks = new List<(int Block, string? Category)>();

        for (var block = 0; block < store.Blocks.Count; block++)
        {
            var info = store.Blocks[block];

            if (info.Iterator == iterator)
            {
                blocks.Add((block, GetMemoryCategory(store.Layout, addressMap.GetLabel(info.Address, info.FromPosition, info.ToPosition))));
            }
        }

        return TraceMemoryUsage.Build(store, blocks);
    }

    public static TraceSortTable? Read(MemoryHistoryStore store,
                                       AddressMap addressMap,
                                       IReadOnlyList<(int Block, TraceSortPartType Type)> pages,
                                       ulong iterator,
                                       TracePosition position)
    {
        var memory = new MemoryHistoryReader(store, position);

        var layout = store.Layout;

        if (!TryRead(memory, iterator, layout.RowsetIterator.RowsetField, out ulong rowset) || rowset < TraceAddress.MinimumAddress)
        {
            return null;
        }

        var rowsetClass = IsTopNRowset(store, addressMap, rowset, position) ? TopNRowsetClass : RowsetClass;

        var descriptor = ReadDescriptor(memory, layout, rowset, rowsetClass == TopNRowsetClass);

        var cursor = 0UL;

        if (descriptor >= TraceAddress.MinimumAddress)
        {
            TryRead(memory, descriptor, layout.SortDescriptor.CursorField, out cursor);
        }

        var live = pages.Where(p => p.Block >= 0 && store.IsLive(p.Block, position))
                        .OrderBy(p => store.Blocks[p.Block].FromPosition)
                        .ToList();

        List<ulong> recordPages = [.. live.Where(p => p.Type == TraceSortPartType.RecordPage).Select(p => store.Blocks[p.Block].Address)];

        List<ulong> comparePages = [.. live.Where(p => p.Type == TraceSortPartType.ComparePage).Select(p => store.Blocks[p.Block].Address)];

        var entries = ReadEntries(memory, comparePages);

        recordPages.AddRange(GetUntrackedRecordPages(memory, entries));

        var runs = ReadRuns(memory, descriptor, entries);

        return new TraceSortTable(iterator,
                                  rowset,
                                  rowsetClass,
                                  descriptor < TraceAddress.MinimumAddress ? 0 : descriptor,
                                  cursor,
                                  recordPages,
                                  comparePages,
                                  SetRuns(entries, runs),
                                  runs);
    }

    private static string? GetMemoryCategory(EngineLayout layout, string? label) => label switch
    {
        WorkfilePageReader.ClassName => "Record Pages",
        ComparePageClass => "Compare Pages",
        RowsetClass or TopNRowsetClass => "Rowset",
        TopNDescriptorClass => "Top N Descriptor",
        DescriptorClass => "Sort Descriptor",
        _ when IsIterator(layout, label) => "Sort Iterator",
        _ => null
    };

    private static bool IsTopNRowset(MemoryHistoryStore store, AddressMap addressMap, ulong rowset, TracePosition position)
        => store.GetBlock(rowset, position) is >= 0 and var block
           && store.Blocks[block] is { } info
           && addressMap.GetLabel(info.Address, info.FromPosition, info.ToPosition) == TopNRowsetClass;

    private static ulong ReadDescriptor(MemoryHistoryReader memory, EngineLayout layout, ulong rowset, bool isTopN)
    {
        if (!isTopN)
        {
            return TryRead(memory, rowset, layout.SortRowset.DescriptorField, out ulong descriptor) ? descriptor : 0;
        }

        return TryRead(memory, rowset, layout.TopNRowset.DescriptorField, out ulong topN)
               && topN >= TraceAddress.MinimumAddress
               && TryRead(memory, topN, layout.TopNRowset.SortDescriptorField, out ulong sort)
            ? sort
            : 0;
    }

    private static List<TraceSortEntry> ReadEntries(ITraceMemoryReader memory, List<ulong> pages)
    {
        var entries = new List<TraceSortEntry>();

        var layout = memory.Layout.SortEntry;

        var entriesPerPage = PageData.Size / layout.Size;

        foreach (var page in pages)
        {
            for (var index = 0; index < entriesPerPage; index++)
            {
                var address = page + (ulong)(index * layout.Size);

                if (!TryRead(memory, address, layout.RecordField, out ulong record) || record == 0)
                {
                    break;
                }

                TryRead(memory, address, layout.KeyField, out ulong key);

                TryRead(memory, address, layout.RecordLengthField, out ushort recordLength);

                TryRead(memory, address, layout.KeyLengthField, out ushort keyLength);

                TryRead(memory, address, layout.NextField, out ulong next);

                entries.Add(new TraceSortEntry(entries.Count, address, record, key, recordLength, keyLength, next));
            }
        }

        return entries;
    }

    private static List<ulong> GetUntrackedRecordPages(MemoryHistoryReader memory, List<TraceSortEntry> entries)
        => [.. entries.Where(e => memory.GetBlock(e.Record) < 0).Select(e => GetPage(e.Record)).Distinct()];

    private static List<TraceSortRun> ReadRuns(ITraceMemoryReader memory, ulong descriptor, List<TraceSortEntry> entries)
    {
        var runs = new List<TraceSortRun>();

        if (descriptor < TraceAddress.MinimumAddress)
        {
            return runs;
        }

        var addresses = entries.Select(e => e.Address).ToHashSet();

        foreach (var field in memory.Layout.SortDescriptor.RunHeadFields)
        {
            if (TryRead(memory, descriptor, field, out ulong head) && addresses.Contains(head))
            {
                runs.Add(new TraceSortRun(field, descriptor + (ulong)field.Offset, head));
            }
        }

        return runs;
    }

    private static List<TraceSortEntry> SetRuns(List<TraceSortEntry> entries, List<TraceSortRun> runs)
    {
        var byAddress = new Dictionary<ulong, int>();

        for (var index = 0; index < entries.Count; index++)
        {
            byAddress[entries[index].Address] = index;
        }

        for (var run = 0; run < runs.Count; run++)
        {
            for (var (current, order) = (byAddress[runs[run].Head], 0); current >= 0 && entries[current].Run < 0; order++)
            {
                entries[current] = entries[current] with { Run = run, SortedIndex = order };

                current = byAddress.GetValueOrDefault(entries[current].Next, -1);
            }
        }

        return entries;
    }

    private static bool TryRead<T>(IMemoryReader memory, ulong holder, MemoryField field, out T value) where T : unmanaged
        => memory.TryRead(holder + (ulong)field.Offset, out value);
}
