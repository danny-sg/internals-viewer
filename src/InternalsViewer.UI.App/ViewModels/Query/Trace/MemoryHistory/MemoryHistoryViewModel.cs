using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Pages.Enums;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Compilation;
using InternalsViewer.Query.FullTrace.Compilation.Tree;
using InternalsViewer.Query.Events;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.DataPath;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.Enums;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Batches;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Expressions;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Pages;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;
using InternalsViewer.Query.FullTrace.Memory.MemoryObject;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.Plans.Model;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.UI.App.Models;
using Microsoft.UI;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.MemoryHistory;

public sealed partial class MemoryHistoryViewModel(Action<CallTreeNode, int> openCall) : ObservableObject
{
    private const string IteratorObject = "Iterator";

    private const int BitsPerByte = 8;

    private const int MaximumBitmapBits = 0x400;

    private const string StringObject = "String";

    private const int StatementNodeId = -1;

    private const string UnknownWriter = "Unknown Writer";

    private const string UnknownObject = "Unknown Object";

    private const string AllocationSuffix = " Allocation";

    private const string MemoryObjectPageSuffix = " Page";

    private const string BufferPoolPrefix = "Buffer Pool: ";

    private const string BufferFramePrefix = "Buffer Pool Frame: ";

    private const string BufferSuffix = " BUF";

    private const string BufferObject = "BUF";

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

    [ObservableProperty]
    private IReadOnlyList<TraceMemoryBlock>? _memoryBlocks;

    [ObservableProperty]
    private TraceBufferLatch[]? _bufferLatches;

    [ObservableProperty]
    private bool _isAvailable;

    public event EventHandler? WatchesChanged
    {
        add => WatchStore.Changed += value;
        remove => WatchStore.Changed -= value;
    }

    public MemoryHistoryStore Store => Trace?.MemoryHistory ?? MemoryHistoryStore.Empty;

    public TraceCallStore? CallStore => Trace?.Store.Calls;

    public TraceTimeline? Timeline => Trace?.Store.Timeline;

    public TraceTimeline? QueryTimeline => Trace?.QueryTimeline;

    public MemoryHistoryBatchResolver? Batches { get; private set; }

    public TracePosition WindowStart
        => ScopeStart is { } start && start > (Window?.Start.Position ?? default) ? start : Window?.Start.Position ?? default;

    public TracePosition WindowEnd
        => ScopeEnd is { } end && end < (Window?.End.Position ?? TracePosition.Unknown)
            ? end
            : Window?.End.Position ?? TracePosition.Unknown;

    public TraceScale Scale => Window?.Scale ?? TraceScale.Default;

    public TracePosition ShutdownStart { get; private set; } = TracePosition.Unknown;

    public ILogger Logger { get; init; } = NullLogger.Instance;

    private Action<CallTreeNode, int> OpenCall { get; } = openCall;

    private TraceResult? Trace { get; set; }

    private TraceTimeline? Window { get; set; }

    private TracePosition? ScopeStart { get; set; }

    private TracePosition? ScopeEnd { get; set; }

    private IReadOnlyDictionary<ulong, IteratorTarget> Iterators { get; set; } = new Dictionary<ulong, IteratorTarget>();

    private Dictionary<ulong, int> IteratorBlocks { get; set; } = [];

    private HexWatchStore WatchStore { get; } = new();

    private Dictionary<(ulong Batch, int Vector), SqlDbType> VectorTypes { get; } = [];

    private WorkfileLayoutResolver? Workfiles { get; set; }

    private Func<PlanNodeIdentifier, PlanNode?>? ResolvePlanNode { get; set; }

    private Dictionary<int, string?> PointerTargets { get; } = [];

    private Dictionary<(int Block, ulong Offset), string> PointerFields { get; } = [];

    private Dictionary<int, bool> UnnamedBlocks { get; } = [];

    private Dictionary<int, bool> PointerArrayTypes { get; } = [];

    private Dictionary<int, (List<MemoryHistoryPointer> Pointers, TracePosition Position)?> LastArrays { get; } = [];

    private Dictionary<int, string?> PointerArrayLabels { get; } = [];

    private HashSet<int> UnresolvedBlocks { get; } = [];

    private Dictionary<int, List<ObjectBadge>> ObjectBadges { get; } = [];

    private TraceTablePartResolver? LoadedTableParts { get; set; }

    private TraceTablePartResolver TableParts
        => LoadedTableParts ??= Trace is { } trace
            ? TraceTablePartResolver.Build(Store, trace.AddressMap, trace.Store.Calls)
            : TraceTablePartResolver.Empty;

    private Dictionary<bool, DataPathMap> DataPathMaps { get; } = [];

    private MagicBytesMatcher? MagicBytes { get; set; }

    private AddressMap? Map { get; set; }

    private short DatabaseId { get; set; }

    public void SetTrace(TraceResult? trace,
                         IReadOnlyList<EngineEvent> events,
                         DatabaseSource database,
                         Func<PlanNodeIdentifier, PlanNode?> resolvePlanNode)
    {
        Trace = trace;

        ResolvePlanNode = resolvePlanNode;

        DatabaseId = database.DatabaseId;

        VectorTypes.Clear();

        PointerTargets.Clear();

        PointerFields.Clear();

        UnnamedBlocks.Clear();

        PointerArrayTypes.Clear();

        LastArrays.Clear();

        PointerArrayLabels.Clear();

        UnresolvedBlocks.Clear();

        ObjectBadges.Clear();

        lock (DataPathMaps)
        {
            DataPathMaps.Clear();
        }

        IsAvailable = Store.Blocks.Count > 0;

        IteratorBlocks = GetIteratorBlocks();

        Iterators = trace is null
            ? new Dictionary<ulong, IteratorTarget>()
            : IteratorTarget.Build(trace.CallTree, events, trace.PlanLink, trace.OperatorFrames);

        Batches = trace is null
            ? null
            : new MemoryHistoryBatchResolver(Store, b => GetMapLabel(Store.Blocks[b]), b => GetAllocatingCall(b)?.Symbol);

        MagicBytes = trace is null ? null : new MagicBytesMatcher(Store);

        LoadedTableParts = null;

        Map = trace?.AddressMap;

        Workfiles = trace is null ? null : new WorkfileLayoutResolver(database, GetPlanNode);

        ScopeStart = null;

        ScopeEnd = null;

        SetWindow(null);
    }

    public void SetWindow(TraceTimeline? window)
    {
        Window = window;

        ShutdownStart = window?.GetFirstSpanStart(TraceTimeline.ShutdownSymbol) ?? TracePosition.Unknown;

        ApplyWindow();
    }

    public void SetScope(TracePosition? start, TracePosition? end)
    {
        ScopeStart = start;

        ScopeEnd = end;

        ApplyWindow();
    }

    private void ApplyWindow()
    {
        MemoryBlocks = BuildMemoryBlocks();

        BufferLatches = BuildBufferLatches();
    }

    public void ShowCall(CallValue value) => OpenCall(value.Node, value.CallIndex);

    public int GetBlock(ulong address, TracePosition position) => Store.GetBlock(address, position);

    public (int Block, TracePosition Position)? GetFreedBlock(ulong address, TracePosition position)
        => Store.GetFreedBlock(address, position) is >= 0 and var block && Store.GetWrites(block) is { Count: > 0 } writes
            ? (block, writes[^1].Position)
            : null;

    public string GetFreedLabel(int block, ulong address)
        => TextLabel.GetOffsetText(GetObjectName(block), (long)(address - Store.Blocks[block].Address)) + FreedSuffix;

    public string? GetPointerTarget(ulong address, TracePosition position)
        => GetPointerArray(address, position) is { } array
            ? GetPointerArrayText(array, position)
            : GetPointerLabel(address, position) ?? GetUntrackedLabel(address, position);

    public bool IsVtable(ulong value) => Trace?.IsVtable(value) == true;

    public MemoryListNode? GetListNode(int block) => Trace?.GetListNode(block);

    public string? GetInterfaceName(ulong address, TracePosition position) => Trace?.GetInterfaceName(address, position);

    public string? GetVtableBase(ulong value) => Trace?.GetVtableBase(value);

    public bool IsMemoryObject(ulong value, TracePosition position)
        => Trace is { } trace
           && (trace.MemoryObjects.IsMemoryObject(value)
               || MemoryObjectMap.IsMemoryObjectClass(trace.AddressMap.GetEntry(value, position)?.ClassName));

    public bool IsExpressionInstruction(ulong address) => Trace?.IsExpressionInstruction(address) == true;

    public string? GetFunctionLabel(ulong address) => Trace?.GetModuleLabel(address);

    public ulong? GetInstructionOperand(ulong instruction, TracePosition position) => Trace?.GetInstructionOperand(instruction, position);

    public string? GetBitmapText(ulong address, int bitCount, TracePosition position)
    {
        if (bitCount is < 0 or > MaximumBitmapBits)
        {
            return null;
        }

        var memory = new MemoryHistoryReader(Store, position);

        var bytes = new byte[(bitCount + BitsPerByte - 1) / BitsPerByte];

        for (var index = 0; index < bytes.Length; index++)
        {
            if (!memory.TryRead(address + (ulong)index, out bytes[index]))
            {
                return null;
            }
        }

        return MemoryFieldFormat.GetBitmapText(bytes);
    }

    public TraceEvaluationStack? GetEvaluationStack(ulong executor, TracePosition position)
        => Trace?.GetEvaluationStack(executor, position);

    public string? GetUntrackedLabel(ulong address, TracePosition position)
    {
        if (Trace is not { } trace || Store.GetBlock(address, position) >= 0)
        {
            return null;
        }

        if (GetBufferPage(address, position) is null && trace.AddressMap.GetEntry(address, position) is { } entry)
        {
            return TextLabel.Shorten(entry.VtableClassName ?? entry.ClassName ?? TraceReferenceFinder.GetAllocationName(entry));
        }

        return trace.GetModuleLabel(address);
    }

    public string? GetPointerDetail(ulong address) => IteratorText.GetDetail(Iterators.GetValueOrDefault(address));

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

    public List<EmbeddedObject> GetEmbeddedObjects(int block, TracePosition position)
        => Trace is { } trace ? EmbeddedObjectReader.Read(AddressMap, Store, CallStore, trace.VtableClasses, block, position) : [];

    public TraceBufferPool BufferPool => Trace?.BufferPool ?? TraceBufferPool.Empty;

    public AddressMap AddressMap => Map ?? AddressMap.Empty;

    public IReadOnlyDictionary<ulong, IteratorTarget> IteratorTargets => Iterators;

    public PlanOutputRecordReader? Records { get; init; }

    public IReadOnlyList<PlanOutputColumn> GetOutputColumns(int nodeId) => Trace?.OutputColumns.GetValueOrDefault(nodeId) ?? [];

    public PlanOutputPath GetOutputPath(int nodeId, PlanOutputColumn column)
        => Trace?.GetOutputPath(nodeId, column) ?? PlanOutputPath.Empty;

    public string? GetUnexpectedWriter(PlanOutputLink link) => Trace?.GetUnexpectedWriter(link);

    public DataPathMap GetDataPathMap(bool isPlanObjectIncluded = false)
    {
        lock (DataPathMaps)
        {
            if (!DataPathMaps.TryGetValue(isPlanObjectIncluded, out var map))
            {
                map = Trace is { } trace && FindStatement() is { } statement
                    ? DataPathBuilder.Build(trace, statement, Iterators, isPlanObjectIncluded)
                    : DataPathMap.Empty;

                DataPathMaps[isPlanObjectIncluded] = map;
            }

            return map;
        }
    }

    public Task<string?> ReadRecordAsync(PlanOutputRecord record) => Records?.ReadAsync(record) ?? Task.FromResult<string?>(null);

    public List<string> GetOutputColumnNames(ulong target, int count)
    {
        var columns = GetPlanNode(target)?.OutputColumns is { } found && found.Count == count ? found : null;

        return [.. Enumerable.Range(0, count).Select(i => columns?[i].Column is { Length: > 0 } name ? name : $"Column {i + 1}")];
    }

    public string? GetStatementResult(TracePosition position, SqlDbType type) => Trace?.GetStatementResult(position, type);

    public (TracePosition From, TracePosition To)? GetRowRange(ulong iterator) => Trace?.GetRowRange(iterator);

    public PlanOutputRecord? GetOutputRecord(MemoryHistoryReader memory, PlanOutputStage stage)
        => Trace is { } trace ? PlanOutputValueReader.ReadRecord(memory, trace.BufferPool, memory.Position, stage) : null;

    public ulong? GetRecord(PlanOutputLink link, TracePosition position)
        => Trace is { } trace
            ? PlanOutputValueReader.GetRecord(new MemoryHistoryReader(trace.MemoryHistory, position), trace.BufferPool, position, link)
            : null;

    public PlanNode? GetStatement(PlanNodeIdentifier node)
        => ResolvePlanNode?.Invoke(new PlanNodeIdentifier(node.PlanHandleId, StatementNodeId)) is { IsStatement: true } statement
            ? statement
            : null;

    public string? GetStatementName(PlanNodeIdentifier node) => GetStatement(node)?.PhysicalOperator;

    private PlanNode? FindStatement()
        => Iterators.Values
                    .Select(t => t.Operator?.PlanNodeIdentifier)
                    .OfType<PlanNodeIdentifier>()
                    .FirstOrDefault() is { } identifier
            ? GetStatement(identifier)
            : null;

    public PlanNode? GetPlanNode(ulong iterator)
        => ResolvePlanNode is { } resolve
           && Iterators.TryGetValue(iterator, out var target)
           && target.Operator?.PlanNodeIdentifier is { } identifier
            ? resolve(identifier)
            : null;

    public TraceBufferReference? GetBufferPage(ulong address, TracePosition position) => Trace?.BufferPool.GetReference(address, position);

    public string GetBufferPageLabel(TraceBufferReference reference)
    {
        var buffer = reference.IsBuffer ? BufferSuffix : string.Empty;

        var prefix = reference.IsBuffer ? BufferPoolPrefix : BufferFramePrefix;

        return TextLabel.GetOffsetText($"{prefix}{GetDatabasePrefix(reference)}{reference.Page}{buffer}", reference.Offset);
    }

    public bool IsQueryDatabase(TraceBufferReference reference) => reference.DatabaseId == DatabaseId;

    public string GetBufferPageName(TraceBufferReference reference) => $"{GetDatabasePrefix(reference)}{reference.Page}";

    public bool IsBuffer(int block) => Trace?.BufferPool.IsBuffer(Store.Blocks[block].Address) == true;

    public bool IsPage(int block)
        => Store.Blocks[block].Size == PageData.Size && GetMapLabel(Store.Blocks[block]) == WorkfilePageReader.ClassName;

    public ScanBindingReference? FindScan(int block, TracePosition position)
    {
        var info = Store.Blocks[block];

        if (info.Iterator == 0 || info.IsIterator)
        {
            return null;
        }

        foreach (var at in GetScanPositions(info, position))
        {
            if (AccessorBindingLayout.ReadScan(new MemoryHistoryReader(Store, at), info.Iterator) is { } scan
                && scan.Contains(info.Address)
                && Store.GetBlock(scan.Bindings, at) is >= 0 and var bindings
                && IsAccessorBindings(bindings))
            {
                return scan;
            }
        }

        return null;
    }

    public MemoryHistoryArray? GetArray(int block)
        => IsColumnBindings(block) && Store.Layout.ColumnBinding.GetColumnCount(Store.Blocks[block].Size) is > 0 and var count
            ? new MemoryHistoryArray(Store.Layout.ColumnBinding.Size, count)
            : null;

    public RowRecordLayout? GetWorkfileLayout(int block) => GetPageIterator(block) is { } iterator ? Workfiles?.Get(iterator) : null;

    public RowRecordLayout? GetWorkfileLayout(ulong iterator, IReadOnlyList<ColumnBinding> bindings, bool isProbeSide)
        => Workfiles?.Get(iterator, bindings, isProbeSide);

    public SortRecordLayout? GetSortLayout(int block)
        => GetPageIterator(block) is { } iterator ? Workfiles?.GetSort(iterator, () => ReadScanBindings(iterator, block)) : null;

    public SqlDbType? GetVectorType(ulong batch, int vector) => VectorTypes.TryGetValue((batch, vector), out var type) ? type : null;

    public void SetVectorType(ulong batch, int vector, SqlDbType? type)
    {
        if (type is { } found)
        {
            VectorTypes[(batch, vector)] = found;
        }
        else
        {
            VectorTypes.Remove((batch, vector));
        }
    }

    public string GetObjectName(int block) => GetDisplayLabel(block) is { Length: > 0 } name ? name : UnknownObject;

    public TraceCompilation GetCompilation() => Trace?.GetCompilation() ?? TraceCompilation.Empty;

    public IReadOnlyList<TraceCompileTree> GetCompileTrees() => Trace?.GetCompileTrees() ?? [];

    public string? GetCreatedTypeName(int block) => Trace?.AllocationNames.GetName(Store.Blocks[block].ReplayNodeIndex);

    public void ClearNames()
    {
        PointerTargets.Clear();

        PointerArrayLabels.Clear();

        UnnamedBlocks.Clear();
    }

    public IReadOnlyList<TraceExecutor> GetExecutors() => Trace?.GetExecutors() ?? [];

    public List<ObjectBadge> GetObjectBadges(int block)
    {
        if (!ObjectBadges.TryGetValue(block, out var badges))
        {
            badges = ObjectCategoryTable.Default.GetBadges(GetClassName(block));

            ObjectBadges[block] = badges;
        }

        return badges;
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

    public string? GetArrayElementType(int block)
    {
        if (Store.Blocks[block].Size <= MemoryHistoryPointerReader.PointerSize)
        {
            return null;
        }

        if (Trace?.GetDeclaredType(block) is { } declared)
        {
            return Store.Layout.GetKnownSize(declared) == MemoryHistoryPointerReader.PointerSize ? declared : null;
        }

        return GetLastArray(block) is { } array
            ? array.Pointers.Select(p => GetElementType(p, array.Position)).Distinct().ToList() is [{ } type] ? type : PointerLabel
            : null;
    }

    public string? GetLayoutType(int block)
    {
        if (IsBuffer(block))
        {
            return BufferObject;
        }

        var vtableClass = GetVtableLabel(Store.Blocks[block]) ?? (IsUnclassified(block) ? Trace?.GetVtableClass(block) : null);

        var type = Trace?.GetDeclaredType(block)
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

    public CallTreeNode? GetWriter(int replayNodeIndex) => replayNodeIndex >= 0 ? Trace?.Store.Timeline.GetNode(replayNodeIndex) : null;

    public Windows.UI.Color GetCategoryColour(int replayNodeIndex)
        => ColourHelpers.FromHex(GetWriter(replayNodeIndex)?.CategoryColour) ?? Colors.Gray;

    public Windows.UI.Color? GetAllocationColour(int block) => ColourHelpers.FromHex(GetAllocatingCall(block)?.CategoryColour);

    public string GetWriterLabel(int replayNodeIndex) => GetWriterLabel(GetWriter(replayNodeIndex));

    public TraceCallLink GetCallLink(uint thread, TracePoint point, CallTreeNode? node)
    {
        if (Trace?.Store.Timeline is not { } timeline
            || timeline.GetStack(point.Position).FirstOrDefault(s => s.ThreadId == thread) is not { } stack)
        {
            return new TraceCallLink(point, node, -1);
        }

        TraceSpan? found = null;

        foreach (var call in stack.Calls)
        {
            if (node is null || ReferenceEquals(timeline.GetNode(call.ReplayNodeIndex), node))
            {
                found = call;
            }
        }

        return found is { } span
            ? new TraceCallLink(point, timeline.GetNode(span.ReplayNodeIndex), span.CallIndex)
            : new TraceCallLink(point, node, -1);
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

    public ObservableCollection<HexWatch> GetWatches(int block) => WatchStore.GetWatches(GetWatchName(block));

    public string GetWatchName(int block)
    {
        var label = GetObjectLabel(block);

        return label.Length > 0 && label != IteratorObject ? label : $"0x{Store.Blocks[block].Address:X16}";
    }

    public Dictionary<string, HexWatch[]> GetWatchSnapshot() => WatchStore.GetSnapshot();

    public int RemoveTemporaryWatches() => WatchStore.RemoveTemporary();

    private List<TraceMemoryBlock> BuildMemoryBlocks()
    {
        var blocks = new List<TraceMemoryBlock>();

        if (Trace is null || Window is null)
        {
            return blocks;
        }

        for (var index = 0; index < Store.Blocks.Count; index++)
        {
            var block = Store.Blocks[index];

            if (!IsTracked(index))
            {
                continue;
            }

            var (first, count) = Store.GetChangedWriteRange(index, WindowStart, WindowEnd);

            var (firstRead, readCount) = Store.GetReadRange(index, WindowStart, WindowEnd);

            if (count == 0 && readCount == 0)
            {
                continue;
            }

            var label = GetDisplayLabel(index);

            blocks.Add(new TraceMemoryBlock(index,
                                            label.Length > 0 ? label : UnknownObject,
                                            block.Address,
                                            block.Size,
                                            block.From,
                                            block.To,
                                            new TraceMemoryWrites(Store, first, count),
                                            IsBuffer(index),
                                            IsBuffer(index) ? GetBufferPages(block.Address) : null,
                                            readCount > 0 ? new TraceMemoryWrites(Store, firstRead, readCount, isReads: true) : null,
                                            block.InstanceCount > 0 ? Store.GetInstances(index) : null,
                                            block.IsStack));
        }

        return blocks;
    }

    private TraceBufferLatch[] BuildBufferLatches()
    {
        var latches = new List<TraceBufferLatch>();

        if (Trace is null || Window is null)
        {
            return [];
        }

        for (var index = 0; index < Store.Blocks.Count; index++)
        {
            if (!IsBuffer(index))
            {
                continue;
            }

            var label = GetObjectName(index);

            foreach (var (write, state) in BufferDescriptor.GetLatchStates(Store, index))
            {
                var point = Store.GetPoint(write);

                if (point.Position < WindowStart || point.Position > WindowEnd)
                {
                    continue;
                }

                latches.Add(new TraceBufferLatch(point,
                                                 index,
                                                 Store.Blocks[index].Address,
                                                 label,
                                                 state,
                                                 Store.GetWrite(write).ReplayNodeIndex >= 0));
            }
        }

        return [.. latches.OrderBy(l => l.Point.Position)];
    }

    private bool IsTracked(int block)
        => Store.IsCreatedWithin(block, Window?.Start.Position ?? default, Window?.End.Position ?? TracePosition.Unknown);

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

    private string GetDisplayLabel(int block)
        => GetObjectLabel(block) is { Length: > 0 } label
            ? TextLabel.Shorten(label)
            : GetAllocatingCall(block)?.Symbol is { Length: > 0 } symbol
                ? Store.Blocks[block].IsStack ? symbol : symbol + AllocationSuffix
                : string.Empty;

    private string GetObjectLabel(int block) => GetTypeLabel(block) ?? GetPointerArrayLabel(block) ?? GetUnresolvedLabel(block);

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

        if (TextLabel.Shorten(GetTypeLabel(pointer.Block)) is { } type)
        {
            return offset == 0 ? type : GetFieldLabel(type, pointer.Block, pointer.Value, offset, position);
        }

        return offset == 0 ? GetPointerKind(pointer.Block) : null;
    }

    private string? GetPointerKind(int block) => GetLastArray(block) is null ? null : GetPointerShape(block, PointerLabel);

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
        => GetListNode(block) is { } node
            ? node.ItemClass is { } itemClass ? $"{LinkedListLabel}: {TypeNameText.Shorten(itemClass)}" : LinkedListLabel
            : null;

    private string? GetAllocationName(int block)
        => Trace is { } trace && IsUnclassified(block) ? trace.AllocationNames.GetName(Store.Blocks[block].ReplayNodeIndex) : null;

    private string? GetContentLabel(int block)
        => Trace is { } trace && IsUnclassified(block)
            ? trace.GetVtableClass(block) ?? (trace.GetTextLabel(block) is null ? null : StringObject)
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
            target = offset == 0 ? GetStringLabel(block, label) : GetFieldLabel(label, block, address, offset, position);

            PointerFields[(block, offset)] = target;
        }

        return target;
    }

    private string GetStringLabel(int block, string label)
        => label == StringObject && Trace?.GetTextLabel(block) is { } text ? $"{label} {text}" : label;

    private string GetFieldLabel(string label, int block, ulong address, ulong offset, TracePosition position)
        => TextLabel.GetFieldText(label,
                                  GetInterfaceName(address, position) ?? Store.Layout.GetFieldPath(GetLayoutType(block), (int)offset),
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

    private string? GetDeclaredLabel(int block) => Trace?.GetDeclaredType(block) is { } type ? GetSizedLabel(block, type) : null;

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
        => Store.GetArray(block) is { } array
           && Store.Blocks[block] is var allocation
           && (Map?.GetVtableClassName(array.FirstElement, allocation.FromPosition, allocation.ToPosition)
               ?? Map?.GetClassName(array.FirstElement, allocation.FromPosition, allocation.ToPosition)) is { } element
            ? $"{element}[{array.Count}]"
            : null;

    private PageAddress[] GetBufferPages(ulong buffer)
        => Trace is { } trace ? [.. trace.BufferPool.GetResidencies(buffer).Select(r => r.Page).Distinct()] : [];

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

    private bool IsAccessorBindings(int block) => GetMapLabel(Store.Blocks[block]) == AccessorBindingLayout.ClassName;

    private bool IsColumnBindings(int block) => GetMapLabel(Store.Blocks[block]) == AccessorBindingLayout.ColumnsClassName;

    private IEnumerable<TracePosition> GetScanPositions(MemoryHistoryBlock block, TracePosition position)
    {
        if (position.IsKnown)
        {
            yield return position;
        }

        var iterator = Store.GetBlock(block.Iterator, block.FromPosition);

        if (iterator >= 0 && Store.Blocks[iterator] is { WriteCount: > 0 } found)
        {
            yield return Store.GetPoint(found.FirstWrite + found.WriteCount - 1).Position;
        }
    }

    private string? GetMapLabel(MemoryHistoryBlock block) => Trace?.AddressMap.GetLabel(block.Address, block.FromPosition, block.ToPosition);

    private string? GetMapClassName(MemoryHistoryBlock block)
        => Trace?.AddressMap.GetClassName(block.Address, block.FromPosition, block.ToPosition);

    private string? GetClassName(int block)
        => GetVtableLabel(Store.Blocks[block])
           ?? GetMapClassName(Store.Blocks[block])
           ?? (IsUnclassified(block) ? Trace?.GetVtableClass(block) : null);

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

    private List<ColumnBinding> ReadScanBindings(ulong iterator, int block)
    {
        var writes = Store.GetWrites(block);

        var memory = new MemoryHistoryReader(Store, writes.Count > 0 ? writes[^1].Position : Store.Blocks[block].FromPosition);

        return AccessorBindingLayout.ReadScanColumns(memory, iterator);
    }

    private ulong? GetPageIterator(int block)
    {
        foreach (var write in Store.GetWrites(block))
        {
            if (Store.GetIterator(write) is not 0 and var iterator)
            {
                return iterator;
            }
        }

        return null;
    }

    private static string GetWriterLabel(CallTreeNode? writer) => writer?.Symbol ?? UnknownWriter;

    private string GetDatabasePrefix(TraceBufferReference reference)
        => IsQueryDatabase(reference) ? string.Empty : $"{GetDatabaseName(reference.DatabaseId)} ";

    private static string GetDatabaseName(ushort databaseId)
        => SystemDatabases.TryGetValue(databaseId, out var name) ? name : $"Database {databaseId}";
}
