using System.Collections.Concurrent;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Structures.Pages;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash.Enums;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Usage;
using InternalsViewer.Query.FullTrace.Memory.History.Values;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Hash;

public static class TraceHashTableReader
{
    private const string InsertMethod = "Insert";

    private const string LookupMethod = "Lookup";

    private const int GroupArgument = 0;

    private const int HashArgument = 2;

    private const int MaximumPartitions = 256;

    private const int MaximumItems = 1024;

    private const int MaximumAllocatorDepth = 6;

    private const string BucketPageAllocator = "PvAllocateHashBucketPage";

    private const string IteratorClass = "CQScanHash";

    private const string GroupClass = "CHashWorkfilePartitionGroup";

    private const string WorktableGroupClass = "CHashWorktablePartitionGroup";

    private const string PartitionClass = "CHashWorkfilePartitionInstance";

    private const string OtherBucketPagesName = "Other Bucket Pages";

    public static TraceHashTable? Read(MemoryHistoryStore store, ulong group, TracePosition position)
    {
        var memory = new MemoryHistoryReader(store, position);

        if (!memory.TryRead(group + (ulong)memory.Layout.HashGroup.IteratorField.Offset, out ulong iterator))
        {
            return null;
        }

        memory.TryRead(group + (ulong)memory.Layout.HashGroup.ActivePartitionField.Offset, out ulong active);

        var partitions = ReadPartitions(store, group, position);

        memory.TryRead(iterator + (ulong)store.Layout.HashIterator.PartitionMaskField.Offset, out uint partitionMask);

        memory.TryRead(iterator + (ulong)store.Layout.HashIterator.PartitionShiftField.Offset, out uint partitionShift);

        var (columnArray, columns) = ReadColumns(store, memory, position, group);

        return new TraceHashTable(group, iterator, active, partitionMask, (int)partitionShift, partitions)
        {
            ColumnArray = columnArray,
            Columns = columns
        };
    }

    public static List<TraceHashPartition> ReadPartitions(MemoryHistoryStore store,
                                                          ulong group,
                                                          TracePosition position,
                                                          ConcurrentDictionary<TraceHashPartitionKey, TraceHashPartition>? cache = null)
    {
        var memory = new MemoryHistoryReader(store, position);

        var partitions = new List<TraceHashPartition>();

        var head = group + (ulong)memory.Layout.HashGroup.LastPartitionField.Offset;

        var isLinked = memory.TryRead(group + (ulong)memory.Layout.HashGroup.FirstPartitionField.Offset, out ulong link);

        while (isLinked && link != 0 && link != head && partitions.Count < MaximumPartitions)
        {
            var instance = link - (ulong)memory.Layout.HashPartition.PreviousPartitionField.Offset;

            var index = partitions.Count;

            partitions.Add(cache is null
                ? ReadPartition(store, memory, position, index, instance)
                : cache.GetOrAdd(GetPartitionKey(memory, instance, index), _ => ReadPartition(store, memory, position, index, instance)));

            isLinked = memory.TryRead(instance + (ulong)memory.Layout.HashPartition.NextPartitionField.Offset, out link);
        }

        return partitions;
    }

    public static List<TraceMemoryUsage> GetMemory(MemoryHistoryStore store, AddressMap addressMap, TraceCallStore calls, ulong iterator)
    {
        var parts = new Dictionary<int, string>();

        foreach (var group in GetGroups(calls))
        {
            var accesses = GetAccesses(calls, group);

            if (accesses.Count == 0 || GetIterator(store, group, accesses[^1].Position) != iterator)
            {
                continue;
            }

            foreach (var position in new[] { accesses[^1].Position, accesses[0].Position })
            {
                AddParts(store, Read(store, group, position), position, parts);
            }
        }

        var blocks = new List<(int Block, string? Category)>();

        for (var block = 0; block < store.Blocks.Count; block++)
        {
            var info = store.Blocks[block];

            if (info.Iterator != iterator)
            {
                continue;
            }

            var category = parts.GetValueOrDefault(block)
                           ?? (IsBucketPage(calls.GetNode(info.ReplayNodeIndex))
                               ? OtherBucketPagesName
                               : GetMemoryCategory(addressMap.GetLabel(info.Address, info.FromPosition, info.ToPosition)));

            blocks.Add((block, category));
        }

        return TraceMemoryUsage.Build(store, blocks);
    }

    public static List<ulong> GetGroups(TraceCallStore calls)
    {
        var groups = new HashSet<ulong>();

        foreach (var (list, _) in GetGroupCalls(calls))
        {
            for (var index = 0; index < list.Count; index++)
            {
                groups.Add(list[index].GetSlot(GroupArgument));
            }
        }

        return [.. groups];
    }

    public static ulong? GetGroup(MemoryHistoryStore store, TraceCallStore calls, HashSet<ulong> iterators)
    {
        foreach (var group in GetGroups(calls))
        {
            var accesses = GetAccesses(calls, group);

            if (accesses.Count == 0)
            {
                continue;
            }

            var memory = new MemoryHistoryReader(store, accesses[0].Position);

            if (memory.TryRead(group + (ulong)memory.Layout.HashGroup.IteratorField.Offset, out ulong iterator)
                && iterators.Contains(iterator))
            {
                return group;
            }
        }

        return null;
    }

    public static (ulong Group, (int Partition, int Bucket)? Location)? GetCallTarget(MemoryHistoryStore store,
                                                                                     TraceCallStore calls,
                                                                                     CallTreeNode? node,
                                                                                     int callIndex)
    {
        if (node?.Frame is not { Function: { } function } frame
            || function.ClassName is not (TraceHashTableLayout.GroupClass or TraceHashTableLayout.PartitionClass)
            || callIndex < 0
            || calls.GetCallList(frame.Address, frame.InstanceAddress) is not { } list
            || callIndex >= list.Count)
        {
            return null;
        }

        var call = list[callIndex];

        var position = list.GetFromPosition(callIndex);

        var group = call.GetSlot(GroupArgument);

        if (function.ClassName == TraceHashTableLayout.PartitionClass
            && !new MemoryHistoryReader(store, position).TryRead(group + (ulong)store.Layout.HashPartition.GroupField.Offset, out group))
        {
            return null;
        }

        var location = function.MethodName is InsertMethod or LookupMethod && Read(store, group, position) is { } table
            ? table.GetLocation((uint)call.GetSlot(HashArgument))
            : null;

        return (group, location);
    }

    public static List<TraceHashAccess> GetAccesses(TraceCallStore calls, ulong group)
        => GetAccesses(calls, new HashSet<ulong> { group })[group];

    public static Dictionary<ulong, List<TraceHashAccess>> GetAccesses(TraceCallStore calls, IReadOnlySet<ulong> groups)
    {
        var accesses = groups.ToDictionary(g => g, _ => new List<TraceHashAccess>());

        foreach (var (list, isInsert) in GetGroupCalls(calls))
        {
            for (var index = 0; index < list.Count; index++)
            {
                var call = list[index];

                if (accesses.TryGetValue(call.GetSlot(GroupArgument), out var found))
                {
                    var hash = (uint)call.GetSlot(HashArgument);

                    found.Add(new TraceHashAccess(list.GetFromPosition(index), hash, isInsert, call.ReturnedValue != 0));
                }
            }
        }

        foreach (var list in accesses.Values)
        {
            list.Sort((left, right) => left.Position.CompareTo(right.Position));
        }

        return accesses;
    }

    public static ulong? GetIterator(MemoryHistoryStore store, ulong group, TracePosition position)
        => new MemoryHistoryReader(store, position).TryRead(group + (ulong)store.Layout.HashGroup.IteratorField.Offset, out ulong iterator)
            ? iterator
            : null;

    public static ulong GetCurrentGroup(MemoryHistoryStore store, ulong iterator, TracePosition position)
        => new MemoryHistoryReader(store, position).TryRead(iterator + (ulong)store.Layout.HashIterator.CurrentGroupField.Offset,
                                                            out ulong group)
            ? group
            : 0;

    public static List<(int Slot, ulong Group, bool IsWorktable)> GetIteratorGroups(MemoryHistoryStore store,
                                                                                    AddressMap map,
                                                                                    ulong iterator,
                                                                                    TracePosition position)
    {
        var memory = new MemoryHistoryReader(store, position);

        var groups = new List<(int Slot, ulong Group, bool IsWorktable)>();

        var fields = store.Layout.HashIterator.GroupFields;

        for (var index = 0; index < fields.Count; index++)
        {
            var slot = iterator + (ulong)fields[index].Offset;

            if (!memory.TryRead(slot, out ulong group)
                || group == 0
                || groups.Exists(g => g.Group == group)
                || store.GetBlock(group, position) is not (>= 0 and var block))
            {
                continue;
            }

            var info = store.Blocks[block];

            var label = map.GetLabel(info.Address, info.FromPosition, info.ToPosition);

            if (label is TraceHashTableLayout.GroupClass or TraceHashTableLayout.WorktableGroupClass)
            {
                groups.Add((index, group, label == TraceHashTableLayout.WorktableGroupClass));
            }
        }

        return groups;
    }

    private static bool IsBucketPage(CallTreeNode? node)
    {
        for (var depth = 0; node is not null && depth < MaximumAllocatorDepth; depth++, node = node.Parent)
        {
            if (node.Frame?.Function?.MethodName == BucketPageAllocator)
            {
                return true;
            }
        }

        return false;
    }

    private static void AddParts(MemoryHistoryStore store, TraceHashTable? table, TracePosition position, Dictionary<int, string> parts)
    {
        foreach (var part in table?.GetParts() ?? [])
        {
            if (part.Address != 0 && store.GetBlock(part.Address, position) is >= 0 and var block)
            {
                parts.TryAdd(block, GetPartCategory(part.Type));
            }
        }
    }

    private static string GetPartCategory(TraceHashPartType type) => type switch
    {
        TraceHashPartType.Group => "Partition Groups",
        TraceHashPartType.Partition => "Partitions",
        TraceHashPartType.Directory => "Directories",
        TraceHashPartType.PointerPage => "Pointer Pages",
        TraceHashPartType.BucketPage => "Item Pages",
        TraceHashPartType.OverflowPage => "Overflow Pages",
        TraceHashPartType.WorkfilePage => "Workfile Pages",
        TraceHashPartType.WorkfileRowset => "Workfile Rowsets",
        _ => "Bitmaps"
    };

    private static string? GetMemoryCategory(string? label) => label switch
    {
        WorkfilePageReader.ClassName => "Workfile Pages",
        PartitionClass => "Partitions",
        GroupClass => "Partition Groups",
        WorktableGroupClass => "Worktable Groups",
        IteratorClass => "Hash Iterator",
        _ => null
    };

    private static (ulong Array, List<TraceHashColumn> Columns) ReadColumns(MemoryHistoryStore store,
                                                                           MemoryHistoryReader memory,
                                                                           TracePosition position,
                                                                           ulong group)
    {
        if (!memory.TryRead(group + (ulong)memory.Layout.HashGroup.ColumnsField.Offset, out ulong values)
            || store.GetBlock(values, position) is not (>= 0 and var block))
        {
            return (0, []);
        }

        memory.TryRead(group + (ulong)memory.Layout.HashGroup.ScanColumnsField.Offset, out ulong scanValues);

        var count = store.Blocks[block].Size / sizeof(ulong);

        var columns = new List<TraceHashColumn>(count);

        for (var index = 0; index < count; index++)
        {
            var offset = (ulong)(index * sizeof(ulong));

            if (!memory.TryRead(values + offset, out ulong value)
                || !memory.TryRead(value + (ulong)memory.Layout.HashValue.AccessorField.Offset, out ulong accessor)
                || !memory.TryRead(accessor, out ulong bindings)
                || AccessorBindingLayout.ReadHeader(memory, bindings) is not { ColumnCount: > 0 } header
                || AccessorBindingLayout.ReadColumns(memory, header.Columns, 1) is not [var binding, ..])
            {
                return (values, []);
            }

            var scanValue = scanValues != 0 && memory.TryRead(scanValues + offset, out ulong scan) ? scan : 0;

            columns.Add(new TraceHashColumn(binding, value, scanValue, accessor, bindings));
        }

        return (values, columns);
    }

    private static IEnumerable<(TraceCallList List, bool IsInsert)> GetGroupCalls(TraceCallStore calls)
    {
        foreach (var list in calls.GetCallLists())
        {
            if (calls.GetFirstNode(list)?.Frame?.Function is { ClassName: TraceHashTableLayout.GroupClass } function
                && function.MethodName is InsertMethod or LookupMethod)
            {
                yield return (list, function.MethodName == InsertMethod);
            }
        }
    }

    private static TraceHashPartition ReadPartition(MemoryHistoryStore store,
                                                    MemoryHistoryReader memory,
                                                    TracePosition position,
                                                    int index,
                                                    ulong instance)
    {
        memory.TryRead(instance + (ulong)memory.Layout.HashPartition.RowCountField.Offset, out uint rows);

        memory.TryRead(instance + (ulong)memory.Layout.HashPartition.BucketMaskField.Offset, out uint mask);

        memory.TryRead(instance + (ulong)memory.Layout.HashPartition.DirectoryField.Offset, out ulong directory);

        memory.TryRead(instance + (ulong)memory.Layout.HashPartition.DirectoryCountField.Offset, out uint directoryCount);

        var pages = new List<TraceHashPage>();

        var buckets = new List<TraceHashBucket>();

        for (var first = 0L; directory != 0 && directoryCount > 0 && first <= mask; first += memory.Layout.HashItem.BucketsPerPage)
        {
            var pageIndex = first / memory.Layout.HashItem.BucketsPerPage;

            var entry = (ulong)(pageIndex / memory.Layout.HashItem.PointersPerPage) & (directoryCount - 1);

            var pointerIndex = (int)(pageIndex % memory.Layout.HashItem.PointersPerPage);

            if (!memory.TryRead(directory + entry * sizeof(ulong), out ulong pointerPage) || pointerPage == 0)
            {
                continue;
            }

            memory.TryRead(pointerPage + (ulong)pointerIndex * sizeof(ulong), out ulong page);

            pages.Add(new TraceHashPage(pointerPage, pointerIndex, page, (int)first));

            if (page == 0)
            {
                continue;
            }

            var count = Math.Min(memory.Layout.HashItem.BucketsPerPage, mask + 1 - first);

            for (var offset = 0; offset < count; offset++)
            {
                var address = page + (ulong)(offset * memory.Layout.HashItem.Size);

                if (!memory.TryRead(address + (ulong)memory.Layout.HashItem.HeadField.Offset, out ulong head) || head == 0)
                {
                    continue;
                }

                buckets.Add(new TraceHashBucket((int)(first + offset), address, ReadItems(memory, head)));
            }
        }

        memory.TryRead(instance + (ulong)memory.Layout.HashPartition.WorkfileField.Offset, out ulong workfile);

        memory.TryRead(instance + (ulong)memory.Layout.HashPartition.BitmapPagesField.Offset, out ulong bitmap);

        return new TraceHashPartition(index, instance, (int)rows, mask, directory, (int)directoryCount, pages, buckets)
        {
            Workfile = workfile,
            Bitmap = bitmap,
            BitmapPages = ReadBitmapPages(store, memory, position, bitmap)
        };
    }

    public static ulong GetCurrentRow(MemoryHistoryStore store, ulong instance, TracePosition position)
    {
        var item = instance + (ulong)store.Layout.HashPartition.CurrentItemField.Offset;

        var memory = new MemoryHistoryReader(store, position);

        if (!memory.TryRead(item, out ulong current)
            || current == 0
            || !memory.TryRead(instance + (ulong)store.Layout.HashPartition.EntryIndexField.Offset, out uint entry)
            || entry >= store.Layout.HashItem.RowFields.Count)
        {
            return 0;
        }

        return memory.TryRead(current + (ulong)store.Layout.HashItem.RowFields[(int)entry].Offset, out ulong row) ? row : 0;
    }

    private static TraceHashPartitionKey GetPartitionKey(MemoryHistoryReader memory, ulong instance, int index)
    {
        var layout = memory.Layout.HashPartition;

        memory.TryRead(instance + (ulong)layout.RowCountField.Offset, out uint rows);

        memory.TryRead(instance + (ulong)layout.BucketMaskField.Offset, out uint mask);

        memory.TryRead(instance + (ulong)layout.DirectoryField.Offset, out ulong directory);

        memory.TryRead(instance + (ulong)layout.DirectoryCountField.Offset, out uint count);

        return new TraceHashPartitionKey(instance, index, rows, mask, directory, count);
    }

    private static List<ulong> ReadBitmapPages(MemoryHistoryStore store, MemoryHistoryReader memory, TracePosition position, ulong bitmap)
    {
        var pages = new List<ulong>();

        if (bitmap == 0 || store.GetBlock(bitmap, position) is not (>= 0 and var block))
        {
            return pages;
        }

        var end = store.Blocks[block].Address + (ulong)store.Blocks[block].Size;

        for (var slot = bitmap; slot + sizeof(ulong) <= end; slot += sizeof(ulong))
        {
            if (memory.TryRead(slot, out ulong page) && page != 0 && store.GetBlock(page, position) >= 0)
            {
                pages.Add(page);
            }
        }

        return pages;
    }

    private static List<TraceHashItem> ReadItems(MemoryHistoryReader memory, ulong head)
    {
        var items = new List<TraceHashItem>();

        for (var item = head; item != 0 && items.Count < MaximumItems;)
        {
            if (!memory.TryRead(item + (ulong)memory.Layout.HashItem.CountField.Offset, out byte count))
            {
                break;
            }

            var entries = new List<TraceHashEntry>();

            for (var entry = 0; entry < Math.Min((int)count, memory.Layout.HashItem.KeyFields.Count); entry++)
            {
                memory.TryRead(item + (ulong)memory.Layout.HashItem.KeyFields[entry].Offset, out uint key);

                memory.TryRead(item + (ulong)memory.Layout.HashItem.RowFields[entry].Offset, out ulong row);

                entries.Add(new TraceHashEntry(key, row));
            }

            items.Add(new TraceHashItem(item, entries));

            if (!memory.TryRead(item + (ulong)memory.Layout.HashItem.NextField.Offset, out item))
            {
                break;
            }
        }

        return items;
    }
}
