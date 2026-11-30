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
    private const int BitsPerByte = 8;

    private const int MaximumBitmapBits = 0x400;

    private const int StatementNodeId = -1;

    private const string UnknownWriter = "Unknown Writer";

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

    public MemoryHistoryLabelResolver Labels { get; private set; } = MemoryHistoryLabelResolver.Empty;

    public MemoryHistoryBatchResolver? Batches => Labels.Batches;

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

    private HexWatchStore WatchStore { get; } = new();

    private Dictionary<(ulong Batch, int Vector), SqlDbType> VectorTypes { get; } = [];

    private WorkfileLayoutResolver? Workfiles { get; set; }

    private Func<PlanNodeIdentifier, PlanNode?>? ResolvePlanNode { get; set; }

    private Dictionary<int, List<ObjectBadge>> ObjectBadges { get; } = [];

    public void SetTrace(TraceResult? trace,
                         IReadOnlyList<EngineEvent> events,
                         DatabaseSource database,
                         Func<PlanNodeIdentifier, PlanNode?> resolvePlanNode)
    {
        Trace = trace;

        ResolvePlanNode = resolvePlanNode;

        VectorTypes.Clear();

        ObjectBadges.Clear();

        IsAvailable = Store.Blocks.Count > 0;

        Labels = new MemoryHistoryLabelResolver(Store,
                                                trace,
                                                database.DatabaseId,
                                                trace is null
                                                    ? null
                                                    : IteratorTarget.Build(trace.CallTree, events, trace.PlanLink, trace.OperatorFrames),
                                                Logger);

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

    public string GetFreedLabel(int block, ulong address) => Labels.GetFreedLabel(block, address);

    public string? GetPointerTarget(ulong address, TracePosition position) => Labels.GetPointerTarget(address, position);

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

    public string? GetUntrackedLabel(ulong address, TracePosition position) => Labels.GetUntrackedLabel(address, position);

    public string? GetPointerDetail(ulong address) => Labels.GetPointerDetail(address);

    public string GetPointerName(MemoryHistoryPointer pointer, TracePosition position) => Labels.GetPointerName(pointer, position);

    public List<(string Name, MemoryHistoryPointer Pointer)> GetListedPointers(int block) => Labels.GetListedPointers(block);

    public List<MemoryHistoryPointer>? GetPointerArray(ulong address, TracePosition position)
        => Labels.GetPointerArray(address, position);

    public List<EmbeddedObject> GetEmbeddedObjects(int block, TracePosition position)
        => Trace is { } trace ? EmbeddedObjectReader.Read(AddressMap, Store, CallStore, trace.VtableClasses, block, position) : [];

    public TraceBufferPool BufferPool => Trace?.BufferPool ?? TraceBufferPool.Empty;

    public AddressMap AddressMap => Trace?.AddressMap ?? AddressMap.Empty;

    public IReadOnlyDictionary<ulong, IteratorTarget> IteratorTargets => Labels.Iterators;

    public PlanOutputRecordReader? Records { get; init; }

    public IReadOnlyList<PlanOutputColumn> GetOutputColumns(int nodeId) => Trace?.OutputColumns.GetValueOrDefault(nodeId) ?? [];

    public PlanOutputPath GetOutputPath(int nodeId, PlanOutputColumn column)
        => Trace?.GetOutputPath(nodeId, column) ?? PlanOutputPath.Empty;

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

    public PlanNode? GetStatement(PlanNodeIdentifier node)
        => ResolvePlanNode?.Invoke(new PlanNodeIdentifier(node.PlanHandleId, StatementNodeId)) is { IsStatement: true } statement
            ? statement
            : null;

    public string? GetStatementName(PlanNodeIdentifier node) => GetStatement(node)?.PhysicalOperator;

    public PlanNode? GetPlanNode(ulong iterator)
        => ResolvePlanNode is { } resolve
           && Labels.Iterators.TryGetValue(iterator, out var target)
           && target.Operator?.PlanNodeIdentifier is { } identifier
            ? resolve(identifier)
            : null;

    public TraceBufferReference? GetBufferPage(ulong address, TracePosition position) => Labels.GetBufferPage(address, position);

    public string GetBufferPageLabel(TraceBufferReference reference) => Labels.GetBufferPageLabel(reference);

    public bool IsQueryDatabase(TraceBufferReference reference) => Labels.IsQueryDatabase(reference);

    public string GetBufferPageName(TraceBufferReference reference) => Labels.GetBufferPageName(reference);

    public bool IsBuffer(int block) => Labels.IsBuffer(block);

    public bool IsPage(int block) => Labels.IsPage(block);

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

    public string GetObjectName(int block) => Labels.GetObjectName(block);

    public TraceCompilation GetCompilation() => Trace?.GetCompilation() ?? TraceCompilation.Empty;

    public IReadOnlyList<TraceCompileTree> GetCompileTrees() => Trace?.GetCompileTrees() ?? [];

    public string? GetCreatedTypeName(int block) => Trace?.AllocationNames.GetName(Store.Blocks[block].ReplayNodeIndex);

    public void ClearNames() => Labels.ClearNames();

    public IReadOnlyList<TraceExecutor> GetExecutors() => Trace?.GetExecutors() ?? [];

    public List<ObjectBadge> GetObjectBadges(int block)
    {
        if (!ObjectBadges.TryGetValue(block, out var badges))
        {
            badges = ObjectCategoryTable.Default.GetBadges(Labels.GetClassName(block));

            ObjectBadges[block] = badges;
        }

        return badges;
    }

    public int GetIteratorBlock(ulong address) => Labels.GetIteratorBlock(address);

    public IteratorTarget? GetIteratorTarget(int block) => Labels.GetIteratorTarget(block);

    public string? GetOperatorName(int block) => Labels.GetOperatorName(block);

    public string? GetArrayElementType(int block) => Labels.GetArrayElementType(block);

    public string? GetLayoutType(int block) => Labels.GetLayoutType(block);

    public string GetTypeName(int block) => Labels.GetTypeName(block);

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

    public CallTreeNode? GetAllocatingCall(int block) => Labels.GetAllocatingCall(block);

    public ObservableCollection<HexWatch> GetWatches(int block) => WatchStore.GetWatches(GetWatchName(block));

    public string GetWatchName(int block)
    {
        var label = Labels.GetObjectLabel(block);

        return label.Length > 0 && label != MemoryHistoryLabelResolver.IteratorObject ? label : $"0x{Store.Blocks[block].Address:X16}";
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

            var label = Labels.GetDisplayLabel(index);

            blocks.Add(new TraceMemoryBlock(index,
                                            label.Length > 0 ? label : MemoryHistoryLabelResolver.UnknownObject,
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

    private PageAddress[] GetBufferPages(ulong buffer)
        => Trace is { } trace ? [.. trace.BufferPool.GetResidencies(buffer).Select(r => r.Page).Distinct()] : [];

    private bool IsAccessorBindings(int block) => Labels.GetMapLabel(Store.Blocks[block]) == AccessorBindingLayout.ClassName;

    private bool IsColumnBindings(int block) => Labels.GetMapLabel(Store.Blocks[block]) == AccessorBindingLayout.ColumnsClassName;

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

}
