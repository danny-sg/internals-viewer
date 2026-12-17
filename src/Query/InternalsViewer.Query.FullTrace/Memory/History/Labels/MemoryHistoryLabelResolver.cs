using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Batches;
using InternalsViewer.Query.FullTrace.Memory.Structures.Pages;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Calls.Values;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Query.FullTrace.Memory.History.Labels;

public sealed class MemoryHistoryLabelResolver : IMemoryNameLookup
{
    public const string UnknownObject = "Unknown Object";

    public const string IteratorObject = "Iterator";

    public const string BufferObject = "BUF";

    private const string StringObject = "String";

    private const string AllocationSuffix = " Allocation";

    private const string MemoryObjectPageSuffix = " Page";

    private const string BufferPoolPrefix = "Buffer Pool: ";

    private const string BufferFramePrefix = "Buffer Pool Frame: ";

    private const string BufferSuffix = " BUF";

    private const string SortPageObject = "Sort Page";

    private const string WorkfilePageObject = "Workfile Page";

    private const string LinkedListLabel = "Linked List";

    private const string PointerLabel = "Pointer";

    private const string ArraySuffix = "[]";

    private const string PageObject = "Page";

    private const string FreedSuffix = " (Freed)";

    private static readonly Dictionary<ushort, string> SystemDatabases = new()
    {
        [1] = "master",
        [2] = "tempdb",
        [3] = "model",
        [4] = "msdb",
        [32767] = "Resource"
    };

    public MemoryHistoryLabelResolver(MemoryHistoryStore store,
                                      TraceResult? trace,
                                      short databaseId,
                                      IReadOnlyDictionary<ulong, IteratorTarget>? iterators = null,
                                      ILogger? logger = null)
    {
        Store = store;

        Trace = trace;

        DatabaseId = databaseId;

        Iterators = iterators ?? new Dictionary<ulong, IteratorTarget>();

        Logger = logger ?? NullLogger.Instance;

        IteratorBlocks = GetIteratorBlocks();

        Batches = trace is null
            ? null
            : new MemoryHistoryBatchResolver(Store, b => GetMapLabel(Store.Blocks[b]), b => GetAllocatingCall(b)?.Symbol);

        MagicBytes = trace is null ? null : new MagicBytesMatcher(Store);
    }

    public static MemoryHistoryLabelResolver Empty { get; } = new(MemoryHistoryStore.Empty, null, 0);

    public MemoryHistoryBatchResolver? Batches { get; }

    public IReadOnlyDictionary<ulong, IteratorTarget> Iterators { get; }

    private MemoryHistoryStore Store { get; }

    private TraceResult? Trace { get; }

    private short DatabaseId { get; }

    private ILogger Logger { get; }

    private Dictionary<ulong, int> IteratorBlocks { get; }

    private MagicBytesMatcher? MagicBytes { get; }

    private TraceBufferPool BufferPool => Trace?.BufferPool ?? TraceBufferPool.Empty;

    private AddressMap? Map => Trace?.AddressMap;

    private Dictionary<int, string?> PointerTargets { get; } = [];

    private Dictionary<(int Block, ulong Offset), string> PointerFields { get; } = [];

    private Dictionary<int, (string Type, ulong Stride)?> ElementArrays { get; } = [];

    private Dictionary<int, bool> UnnamedBlocks { get; } = [];

    private Dictionary<int, bool> PointerArrayTypes { get; } = [];

    private Dictionary<int, (List<MemoryHistoryPointer> Pointers, TracePosition Position)?> LastArrays { get; } = [];

    private Dictionary<int, string?> PointerArrayLabels { get; } = [];

    private HashSet<int> UnresolvedBlocks { get; } = [];

    private TraceTablePartResolver? LoadedTableParts { get; set; }

    private TraceTablePartResolver TableParts
        => LoadedTableParts ??= Trace is { } trace
            ? TraceTablePartResolver.Build(Store, trace.AddressMap, trace.Store.Calls)
            : TraceTablePartResolver.Empty;

    public string GetObjectName(int block) => GetDisplayLabel(block) is { Length: > 0 } name ? name : UnknownObject;

    public string? GetHoBtName(ulong hobtId) => Trace?.StorageIds.GetHoBt(hobtId)?.Name;

    string? IMemoryNameLookup.GetObjectName(int objectId) => Trace?.StorageIds.GetObjectName(objectId);

    public string GetDisplayLabel(int block)
        => GetObjectLabel(block) is { Length: > 0 } label
            ? MemoryLabelText.Shorten(label)
            : GetAllocatingCall(block)?.Symbol is { Length: > 0 } symbol
                ? Store.Blocks[block].IsStack ? symbol : symbol + AllocationSuffix
                : string.Empty;

    public string GetObjectLabel(int block) => GetTypeLabel(block) ?? GetPointerArrayLabel(block) ?? GetUnresolvedLabel(block);

    public string? GetPointerTarget(ulong address, TracePosition position)
        => GetPointerArray(address, position) is { } array
            ? GetPointerArrayText(array, position)
            : GetPointerLabel(address, position) ?? GetUntrackedLabel(address, position);

    public string? GetPointerDetail(ulong address) => IteratorText.GetDetail(Iterators.GetValueOrDefault(address));

    public string? GetPointerDescription(ulong pointer, TracePosition position)
    {
        if (pointer == 0)
        {
            return null;
        }

        if (Store.GetBlock(pointer, position) >= 0)
        {
            return GetPointerDetail(pointer) ?? GetPointerTarget(pointer, position);
        }

        if (GetBufferPage(pointer, position) is { } page)
        {
            return GetBufferPageLabel(page);
        }

        return Store.GetFreedBlock(pointer, position) is >= 0 and var freed && Store.GetWrites(freed).Count > 0
            ? GetFreedLabel(freed, pointer)
            : GetUntrackedLabel(pointer, position);
    }

    public string GetPointerName(MemoryHistoryPointer pointer, TracePosition position)
        => pointer.Page is { } page
            ? GetBufferPageLabel(page)
            : GetPointerDetail(pointer.Value) ?? GetPointerLabel(pointer.Value, position) ?? $"0x{pointer.Value:X16}";

    public List<(string Name, MemoryHistoryPointer Pointer)> GetListedPointers(int block)
        => GetLastArray(block) is { } array && GetElementNames(array) is { } names && names.Distinct().Count() > 1
            ? [.. names.Select((name, index) => (name, array.Pointers[index]))]
            : [];

    public List<MemoryHistoryPointer>? GetPointerArray(ulong address, TracePosition position)
        => Store.GetBlock(address, position) is >= 0 and var block && (IsUnnamed(block) || IsPointerArrayType(block))
            ? MemoryHistoryPointerReader.ReadArray(Store, BufferPool, address, position)
            : null;

    public string? GetUntrackedLabel(ulong address, TracePosition position)
    {
        if (Trace is not { } trace || Store.GetBlock(address, position) >= 0)
        {
            return null;
        }

        if (GetBufferPage(address, position) is null && trace.AddressMap.GetEntry(address, position) is { } entry)
        {
            return MemoryLabelText.Shorten(entry.VtableClassName ?? entry.ClassName ?? TraceReferenceFinder.GetAllocationName(entry));
        }

        return trace.Repository.GetModuleLabel(address);
    }

    public string GetFreedLabel(int block, ulong address)
        => MemoryLabelText.GetOffsetText(GetObjectName(block), (long)(address - Store.Blocks[block].Address)) + FreedSuffix;

    public TraceBufferReference? GetBufferPage(ulong address, TracePosition position) => Trace?.BufferPool.GetReference(address, position);

    public string GetBufferPageLabel(TraceBufferReference reference)
    {
        var buffer = reference.IsBuffer ? BufferSuffix : string.Empty;

        var prefix = reference.IsBuffer ? BufferPoolPrefix : BufferFramePrefix;

        return MemoryLabelText.GetOffsetText($"{prefix}{GetDatabasePrefix(reference)}{reference.Page}{buffer}", reference.Offset);
    }

    public bool IsQueryDatabase(TraceBufferReference reference) => reference.DatabaseId == DatabaseId;

    public string GetBufferPageName(TraceBufferReference reference) => $"{GetDatabasePrefix(reference)}{reference.Page}";

    public bool IsBuffer(int block) => Trace?.BufferPool.IsBuffer(Store.Blocks[block].Address) == true;

    public bool IsPage(int block)
        => Store.Blocks[block].Size == PageData.Size && GetMapLabel(Store.Blocks[block]) == WorkfilePageReader.ClassName;

    public string? GetArrayElementType(int block)
    {
        if (Store.Blocks[block].Size <= MemoryHistoryPointerReader.PointerSize)
        {
            return null;
        }

        if (Trace?.Repository.GetDeclaredType(block) is { } declared)
        {
            return Store.Layout.GetKnownSize(declared) == MemoryHistoryPointerReader.PointerSize ? declared : null;
        }

        return GetLastArray(block) is { } array
            ? array.Pointers.Select(p => GetElementType(p, array.Position)).Distinct().ToList() is [{ } type] ? type : PointerLabel
            : null;
    }

    public bool IsDeclaredArray(int block) => Trace?.Repository.IsDeclaredArray(block) == true;

    public string? GetLayoutType(int block)
    {
        if (IsBuffer(block))
        {
            return BufferObject;
        }

        var vtableClass = GetVtableLabel(Store.Blocks[block]) ?? (IsUnclassified(block) ? Trace?.Repository.GetVtableClass(block) : null);

        var type = Trace?.Repository.GetDeclaredType(block)
                   ?? GetLayoutAllocationName(block)
                   ?? Store.Layout.ResolveClass(GetMapLabel(Store.Blocks[block]), vtableClass)
                   ?? vtableClass;

        return GetIteratorTarget(block) is { } target ? IteratorLayout.GetLayoutType(Store.Layout, type, target.Type) : type;
    }

    public string GetTypeName(int block)
    {
        if (IsBuffer(block))
        {
            return BufferObject;
        }

        if (IsPage(block))
        {
            return WorkfilePageReader.GetPageType(Store, block) == PageType.Sort ? SortPageObject : WorkfilePageObject;
        }

        return GetObjectName(block);
    }

    public CallTreeNode? GetAllocatingCall(int block)
    {
        if (Trace is not { } trace)
        {
            return null;
        }

        if (!Store.Blocks[block].IsInline)
        {
            return Store.GetAllocatingCall(block, trace.Store.Timeline);
        }

        var writes = Store.GetWrites(block);

        return writes.Count > 0 ? trace.Store.Timeline.GetNode(writes[0].ReplayNodeIndex) : null;
    }

    public int GetIteratorBlock(ulong address) => IteratorBlocks.GetValueOrDefault(address, -1);

    public IteratorTarget? GetIteratorTarget(int block)
        => Store.Blocks[block] is var info
           && Iterators.TryGetValue(info.Address, out var target)
           && (GetIteratorBlock(info.Address) == block || target.Type == IteratorTargetType.PlanObject)
            ? target
            : null;

    public string? GetOperatorName(int block)
        => Store.Blocks[block] is var info
           && Iterators.TryGetValue(info.Address, out var target)
           && target.Operator is { PlanNodeIdentifier: not null }
           && (GetIteratorBlock(info.Address) == block || target.Type == IteratorTargetType.PlanObject)
            ? $"{target.TypeName} › {target.Label}"
            : null;

    public string? GetClassName(int block) => Trace?.Repository.GetBlockClass(block);

    public string? GetMapLabel(MemoryHistoryBlock block) => Trace?.AddressMap.GetLabel(block.Address, block.FromPosition, block.ToPosition);

    public void ClearNames()
    {
        PointerTargets.Clear();

        PointerArrayLabels.Clear();

        UnnamedBlocks.Clear();
    }

    private Dictionary<ulong, int> GetIteratorBlocks()
    {
        var blocks = new Dictionary<ulong, int>();

        for (var block = 0; block < Store.Blocks.Count; block++)
        {
            if (Store.Blocks[block] is { IsIterator: true } info
                && (!blocks.TryGetValue(info.Address, out var current) || Store.Blocks[current].FromPosition < info.FromPosition))
            {
                blocks[info.Address] = block;
            }
        }

        return blocks;
    }

    private string? GetTypeLabel(int block)
        => GetBufferLabel(block)
           ?? Batches?.GetPart(block)?.Name
           ?? MagicBytes?.GetClassName(block)
           ?? GetArrayLabel(block)
           ?? GetTablePartName(block)
           ?? GetMemoryObjectPageLabel(Store.Blocks[block])
           ?? GetVtableLabel(Store.Blocks[block])
           ?? GetDeclaredLabel(block)
           ?? GetAllocationLabel(block)
           ?? GetContentLabel(block)
           ?? GetListLabel(block)
           ?? GetAllocationTypeLabel(Store.Blocks[block])
           ?? GetMapClassName(Store.Blocks[block]);

    private string GetUnresolvedLabel(int block)
    {
        var info = Store.Blocks[block];

        var site = GetMapLabel(info);

        if (!info.IsStack && Logger.IsEnabled(LogLevel.Trace) && UnresolvedBlocks.Add(block))
        {
            Logger.LogTrace("No type for block {Block} at 0x{Address:X16} ({Size} bytes), allocated at {Site} in {Function}",
                            block,
                            info.Address,
                            info.Size,
                            site,
                            GetAllocatingCall(block)?.Symbol);
        }

        return site ?? (info.IsIterator ? IteratorObject : string.Empty);
    }

    private string? GetPointerArrayLabel(int block)
    {
        if (PointerArrayLabels.TryGetValue(block, out var label))
        {
            return label;
        }

        if (GetLastArray(block) is { } array)
        {
            label = GetElementNames(array) is { } names
                ? PointerArrayText.GetLabel(names, Store.Blocks[block].Size != MemoryHistoryPointerReader.PointerSize)
                : GetPointerShape(block, PointerLabel);
        }

        PointerArrayLabels[block] = label;

        return label;
    }

    private List<string>? GetElementNames((List<MemoryHistoryPointer> Pointers, TracePosition Position) array)
    {
        var types = array.Pointers.Select(p => GetElementType(p, array.Position)).ToList();

        return types.TrueForAll(t => t is null) ? null : [.. types.Select((t, i) => t ?? $"0x{array.Pointers[i].Value:X}")];
    }

    private string? GetElementType(MemoryHistoryPointer pointer, TracePosition position)
    {
        if (pointer.Page is { } page)
        {
            return page.IsBuffer ? BufferObject : PageObject;
        }

        var offset = pointer.Value - Store.Blocks[pointer.Block].Address;

        if (MemoryLabelText.Shorten(GetTypeLabel(pointer.Block)) is { } type)
        {
            return GetElement(pointer.Block, pointer.Value) is { } element
                ? MemoryLabelText.Shorten(element.Type)
                : offset == 0 ? type : GetFieldLabel(type, pointer.Block, pointer.Value, offset, position);
        }

        return offset == 0 ? GetPointerType(pointer.Block) : null;
    }

    private string? GetPointerType(int block) => GetLastArray(block) is null ? null : GetPointerShape(block, PointerLabel);

    private string GetPointerShape(int block, string pointer)
        => Store.Blocks[block].Size == MemoryHistoryPointerReader.PointerSize ? pointer : pointer + ArraySuffix;

    private (List<MemoryHistoryPointer> Pointers, TracePosition Position)? GetLastArray(int block)
    {
        if (!LastArrays.TryGetValue(block, out var array))
        {
            array = IsUnnamed(block) ? MemoryHistoryPointerReader.ReadLastArray(Store, BufferPool, block) : null;

            LastArrays[block] = array;
        }

        return array;
    }

    private string? GetListLabel(int block)
        => Trace?.Repository.GetListNode(block) is { } node
            ? node.ItemClass is { } itemClass ? $"{LinkedListLabel}: {TypeNameText.Shorten(itemClass)}" : LinkedListLabel
            : null;

    private string? GetAllocationName(int block)
        => Trace is { } trace && IsUnclassified(block)
            ? trace.Repository.AllocationNames.GetName(Store.Blocks[block].ReplayNodeIndex)
            : null;

    private string? GetContentLabel(int block)
        => Trace is { } trace && IsUnclassified(block)
            ? trace.Repository.GetVtableClass(block) ?? (trace.Repository.GetTextLabel(block) is null ? null : StringObject)
            : null;

    private bool IsUnclassified(int block)
        => Store.Blocks[block] is var item
           && Trace?.AddressMap.GetClassName(item.Address, item.FromPosition, item.ToPosition) is null
           && !item.IsStack;

    private string? GetAllocationTypeLabel(MemoryHistoryBlock block)
        => Trace is { } trace
           && !block.IsStack
           && trace.AddressMap.GetClassName(block.Address, block.FromPosition, block.ToPosition) is null
            ? AllocationTypeReader.GetLabel(trace.Store.Calls, block.ReplayNodeIndex, block.Size)
            : null;

    private bool IsUnnamed(int block)
    {
        if (!UnnamedBlocks.TryGetValue(block, out var isUnnamed))
        {
            var info = Store.Blocks[block];

            isUnnamed = !info.IsIterator && GetTypeLabel(block) is null;

            UnnamedBlocks[block] = isUnnamed;
        }

        return isUnnamed;
    }

    private bool IsPointerArrayType(int block)
    {
        if (!PointerArrayTypes.TryGetValue(block, out var isPointerArray))
        {
            isPointerArray = !Store.Blocks[block].IsIterator
                             && AllocationTypeReader.IsPointerArray(GetAllocationTypeLabel(Store.Blocks[block]));

            PointerArrayTypes[block] = isPointerArray;
        }

        return isPointerArray;
    }

    private string? GetPointerLabel(ulong address, TracePosition position)
    {
        var block = Store.GetBlock(address, position);

        if (block < 0)
        {
            return null;
        }

        if (!PointerTargets.TryGetValue(block, out var label))
        {
            label = GetDisplayLabel(block) is { Length: > 0 } name ? name : null;

            PointerTargets[block] = label;
        }

        var offset = address - Store.Blocks[block].Address;

        if (label is null)
        {
            return null;
        }

        if (!PointerFields.TryGetValue((block, offset), out var target))
        {
            target = GetElement(block, address) is { } element
                ? $"{MemoryLabelText.Shorten(element.Type)}[{element.Index}]"
                : offset == 0 ? GetStringLabel(block, label) : GetFieldLabel(label, block, address, offset, position);

            PointerFields[(block, offset)] = target;
        }

        return target;
    }

    private (string Type, ulong Index)? GetElement(int block, ulong address)
    {
        var info = Store.Blocks[block];

        var offset = address - info.Address;

        return GetElementArray(block) is { } array
               && offset % array.Stride == 0
               && Map?.GetClassName(address, info.FromPosition, info.ToPosition) == array.Type
            ? (array.Type, offset / array.Stride)
            : null;
    }

    private (string Type, ulong Stride)? GetElementArray(int block)
    {
        if (!ElementArrays.TryGetValue(block, out var array))
        {
            var info = Store.Blocks[block];

            var end = info.Address + (ulong)info.Size;

            array = Map is { } map
                    && map.GetClassName(info.Address, info.FromPosition, info.ToPosition) is { } type
                    && GetTypeLabel(block) == type
                    && map.GetNextObject(info.Address, end, type, info.FromPosition, info.ToPosition) is { } next
                    && (ulong)info.Size % (next - info.Address) == 0
                ? (type, next - info.Address)
                : null;

            ElementArrays[block] = array;
        }

        return array;
    }

    private string GetStringLabel(int block, string label)
        => label == StringObject && Trace?.Repository.GetTextLabel(block) is { } text ? $"{label} {text}" : label;

    private string GetFieldLabel(string label, int block, ulong address, ulong offset, TracePosition position)
        => MemoryLabelText.GetFieldText(label,
                                        Trace?.Repository.GetInterfaceName(address, position)
                                        ?? Store.Layout.GetFieldPath(GetLayoutType(block), (int)offset),
                                        (long)offset);

    private string GetPointerArrayText(List<MemoryHistoryPointer> pointers, TracePosition position)
        => PointerArrayText.Get([.. pointers.Select(p => GetPointerName(p, position))]);

    private string? GetTablePartName(int block)
    {
        var info = Store.Blocks[block];

        if (GetVtableLabel(info) is not null
            || Trace?.AddressMap.GetClassName(info.Address, info.FromPosition, info.ToPosition) is not null)
        {
            return null;
        }

        return TableParts.GetHashPart(block) is { } hash
            ? hash.GetDescription()
            : TableParts.GetSortPart(block) is { } sort
                ? sort.GetDescription()
                : null;
    }

    private string? GetDeclaredLabel(int block) => Trace?.Repository.GetDeclaredType(block) is { } type ? GetSizedLabel(block, type) : null;

    private string? GetAllocationLabel(int block) => GetAllocationName(block) is { } name ? GetSizedLabel(block, name) : null;

    private string? GetLayoutAllocationName(int block)
        => GetAllocationName(block) is { } name && Store.Layout.GetFields(name).Count > 0 ? name : null;

    private string GetSizedLabel(int block, string type)
    {
        var size = Store.Layout.GetKnownSize(type);

        var bytes = Store.Blocks[block].Size;

        return size > 0 && bytes > size && bytes % size == 0 ? $"{type}[{bytes / size}]" : type;
    }

    private string? GetArrayLabel(int block)
    {
        var allocation = Store.Blocks[block];

        if (Store.GetArray(block) is { } array
            && (Map?.GetVtableClassName(array.FirstElement, allocation.FromPosition, allocation.ToPosition)
                ?? Map?.GetClassName(array.FirstElement, allocation.FromPosition, allocation.ToPosition)) is { } element)
        {
            return $"{element}[{array.Count}]";
        }

        return Store.GetPaddedArray(block) is { } padded
               && Map?.GetObjectClassName(padded.FirstElement, allocation.FromPosition, allocation.ToPosition) is { } constructed
            ? $"{constructed}[{padded.Count}]"
            : null;
    }

    private string? GetBufferLabel(int block)
    {
        if (!IsBuffer(block))
        {
            return null;
        }

        var buffer = Store.Blocks[block];

        return GetBufferPage(buffer.Address, buffer.FromPosition) is { } reference
            ? $"{BufferObject} {GetBufferPageName(reference)}"
            : BufferObject;
    }

    private string? GetMapClassName(MemoryHistoryBlock block)
        => Trace?.AddressMap.GetClassName(block.Address, block.FromPosition, block.ToPosition);

    private string? GetVtableLabel(MemoryHistoryBlock block)
        => Trace?.AddressMap.GetVtableClassName(block.Address, block.FromPosition, block.ToPosition);

    private string? GetMemoryObjectPageLabel(MemoryHistoryBlock block)
        => Trace is { } trace
           && trace.MemoryObjects.GetOwner(block.Address, block.FromPosition) is { } owner
           && block.Size == owner.PageSize
           && block.Address % (ulong)owner.PageSize == 0
           && (owner.Name ?? trace.AddressMap.GetEntry(owner.Address, block.FromPosition)?.ClassName) is { } memoryObject
            ? $"{memoryObject}{MemoryObjectPageSuffix}"
            : null;

    private string GetDatabasePrefix(TraceBufferReference reference)
        => IsQueryDatabase(reference) ? string.Empty : $"{GetDatabaseName(reference.DatabaseId)} ";

    private static string GetDatabaseName(ushort databaseId)
        => SystemDatabases.TryGetValue(databaseId, out var name) ? name : $"Database {databaseId}";
}
