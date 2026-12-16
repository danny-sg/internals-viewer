using System.Collections.Concurrent;
using System.Data;
using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.MemoryObject;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.Export;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Compilation;
using InternalsViewer.Query.FullTrace.Tree;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Graph;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Memory.Structures.Pages;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Timeline.Tracks;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Locators.Values;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Symbols.Search;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using InternalsViewer.Query.FullTrace.Timeline.Lifetimes;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources.Enums;

namespace InternalsViewer.Query.FullTrace;

public sealed record TraceResult(CallTree CallTree, TraceStore Store) : IRunExtra
{
    internal const int ActivityBuckets = 96;

    private const int LiteralBytes = 256;

    public IteratorPlanLink PlanLink { get; init; } = IteratorPlanLink.Empty;

    public OperatorFrameMap OperatorFrames { get; init; } = OperatorFrameMap.Empty;

    internal IReadOnlyList<IteratorPlanNode> PlanNodes { get; init; } = [];

    internal IReadOnlyList<IteratorPlanNode> LinkedPlanNodes
        => field ??= PlanLink.PlanObjects.Count == 0
            ? PlanNodes
            : [.. PlanNodes.Where(p => PlanLink.PlanObjects.ContainsKey(p.PlanObject))];

    public HoBtAccessMap HoBtAccess { get; init; } = HoBtAccessMap.Empty;

    public AllocationIndex Allocation { get; init; } = AllocationIndex.Empty;

    public TraceOperatorLifetimeList Lifetimes { get; init; } = TraceOperatorLifetimeList.Empty;

    public AddressMap AddressMap { get; init; } = AddressMap.Empty;

    public StorageIdMap StorageIds { get; set; } = StorageIdMap.Empty;

    public IReadOnlyDictionary<ulong, string> VtableClasses { get; init; } = new Dictionary<ulong, string>();

    internal Dictionary<ulong, string[]> SharedVtables { get; init; } = [];

    internal IReadOnlyList<TraceModule> ModuleImages { get; init; } = [];

    internal ModuleSymbolIndex ModuleSymbols { get; init; } = ModuleSymbolIndex.Empty;

    public MemoryObjectMap MemoryObjects { get; init; } = MemoryObjectMap.Empty;

    public TraceBufferPool BufferPool { get; init; } = TraceBufferPool.Empty;

    public TracePageReadList PageReads { get; init; } = TracePageReadList.Empty;

    public TracePageAccessList PageAccesses { get; init; } = TracePageAccessList.Empty;

    public MemoryHistoryStore MemoryHistory { get; init; } = MemoryHistoryStore.Empty;

    public Version? ServerVersion { get; init; }

    public TraceSourceTrackMap SourceTracks
    {
        get => field ??= new TraceSourceTrackMap(Store.Timeline, Store.Calls, Lifetimes);
        init;
    }

    public TraceHashTableMap HashTables => field ??= new TraceHashTableMap(this);

    public AllocationNameMap AllocationNames
        => field ??= AllocationNameMap.Build(MemoryHistory, Store.Calls, b => AddressMap.GetSite(b.Address, b.FromPosition, b.ToPosition));

    public IReadOnlyDictionary<int, IReadOnlyList<PlanOutputColumn>> OutputColumns
        => field ??= IteratorPlanNode.GetOutputColumns(LinkedPlanNodes);

    public IReadOnlyList<CallTreeNode> QueryRoots => Roots ??= QueryExecutionCropper.GetRoots(CallTree);

    public TraceTimeline QueryTimeline => CroppedTimeline ??= GetQueryTimeline();

    private IReadOnlyList<CallTreeNode>? Roots { get; set; }

    private TraceTimeline? CroppedTimeline { get; set; }

    private TraceTimeline? ActivityWindow { get; set; }

    private ConcurrentDictionary<int, string?> BlockClasses { get; } = new();

    private ConcurrentDictionary<int, string?> BlockTexts { get; } = new();

    private MemoryListReader? ListReader { get; set; }

    private TraceCompilation? Compilation { get; set; }

    private List<TraceTree>? CompileTrees { get; set; }

    private List<TraceExecutor>? Executors { get; set; }

    private ConcurrentDictionary<ulong, string?> ModuleLabels { get; } = new();

    private Dictionary<TraceTimeline, Dictionary<CallTreeNode, int[]>> ActivityByWindow { get; } =
        new(ReferenceEqualityComparer.Instance);

    private PlanOutputLinkReader OutputLinks => field ??= new PlanOutputLinkReader(this);

    private PlanOutputResultReader StatementResults => field ??= new PlanOutputResultReader(this);

    private DeclaredTypeMap DeclaredTypes => field ??= DeclaredTypeMap.Build(MemoryHistory, GetMapClass, GetVtableClass);

    private TracePageProbeReader ProbeReader
        => field ??= new TracePageProbeReader(p => Store.Timeline.GetStack(p),
                                              isProbe => Store.Timeline.GetSpans(n => isProbe(n.Symbol)),
                                              PageReads,
                                              r => GetFrameRow(r.Address, r.Position),
                                              Store.Timeline.GetPoint);

    public void SetActivityWindow(TraceTimeline window)
    {
        if (ReferenceEquals(ActivityWindow, window))
        {
            return;
        }

        ActivityWindow = window;

        CallTree.SetCallActivity(() => GetCallActivity(window));

        CallTree.ComputeActivity(ActivityBuckets);
    }

    public string? GetVtableClass(int block)
        => BlockClasses.GetOrAdd(block, b => ObjectClassResolver.GetClass(MemoryHistory, VtableClasses, b, []).ClassName);

    public string? GetTextLabel(int block) => BlockTexts.GetOrAdd(block, b => MemoryHistoryTextReader.GetLabel(MemoryHistory, b));

    public MemoryListNode? GetListNode(int block) => (ListReader ??= new MemoryListReader(MemoryHistory, AddressMap)).GetNode(block);

    public TraceCompilation GetCompilation() => Compilation ??= TraceCompilationReader.Read(Store, MemoryHistory, AddressMap);

    public IReadOnlyList<TraceTree> GetCompileTrees() => CompileTrees ??= ReadCompileTrees();

    public IReadOnlyList<TraceExecutor> GetExecutors() => Executors ??= ReadExecutors();

    public bool IsVtable(ulong value)
        => VtableClasses.ContainsKey(value)
           || ModuleSymbols.Find(value) is { Offset: 0, Symbol: { } symbol } && VtableResolver.GetClassName(symbol) is not null;

    public string? GetVtableBase(ulong value)
        => ModuleSymbols.GetDecoratedName(value) is { } decorated ? VtableResolver.GetBaseName(decorated) : null;

    public string? GetInterfaceName(ulong address, TracePosition position)
        => new MemoryHistoryReader(MemoryHistory, position).TryRead(address, out ulong vtable) ? GetVtableBase(vtable) : null;

    public string? GetDeclaredType(int block) => DeclaredTypes.Get(block);

    public bool IsDeclaredArray(int block) => DeclaredTypes.IsArray(block);

    public ulong? GetInstructionOperand(ulong instruction, TracePosition position)
    {
        var block = MemoryHistory.GetBlock(instruction, position);

        if (block < 0 || DeclaredTypes.GetSource(block) is not { } source)
        {
            return null;
        }

        var layout = MemoryHistory.Layout;

        var code = layout.CodeInstruction;

        var memory = new MemoryHistoryReader(MemoryHistory, position);

        var program = MemoryHistory.Blocks[source].Address;

        if (GetExecutors().FirstOrDefault(e => e.Program == program && MemoryHistory.IsLive(e.Block, position)) is { } executor)
        {
            return executor.Instructions.FirstOrDefault(i => i.Address == instruction).OperandValue;
        }

        if (code.Size <= 0
            || !memory.TryRead(program + (ulong)layout.Expression.InstructionsField.Offset, out ulong first)
            || !memory.TryRead(program + (ulong)layout.Expression.OperandsField.Offset, out ulong operands)
            || !memory.TryRead(program + (ulong)layout.Expression.OperandCountField.Offset, out int operandCount)
            || instruction < first
            || (instruction - first) % (ulong)code.Size != 0)
        {
            return null;
        }

        var end = MemoryHistory.Blocks[block].Address + (ulong)MemoryHistory.Blocks[block].Size;

        var entries = new List<(int Count, int Operand, string? Handler)>();

        for (var address = first; address + (ulong)code.Size <= end; address += (ulong)code.Size)
        {
            memory.TryRead(address + (ulong)code.HandlerField.Offset, out ulong handler);

            memory.TryRead(address + (ulong)code.StackChangeField.Offset, out int count);

            memory.TryRead(address + (ulong)code.FirstParameterField.Offset, out int operand);

            entries.Add((count, operand, handler == 0 ? null : ModuleSymbols.Find(handler)?.Symbol));
        }

        var index = (int)((instruction - first) / (ulong)code.Size);

        if (index >= entries.Count
            || ExpressionOperandMap.Map(entries,
                                        operandCount,
                                        ExpressionOperandMap.ReadDirectOperands(memory, layout.Expression, program, operandCount))[index]
                is not (>= 0 and var operandIndex)
            || !memory.TryRead(operands + (ulong)(operandIndex * layout.Expression.OperandField.Length), out ulong value))
        {
            return null;
        }

        return value;
    }

    public TraceEvaluationStack? GetEvaluationStack(ulong executor, TracePosition position)
    {
        var block = MemoryHistory.GetBlock(executor, position);

        if (block < 0 || GetExecutors().FirstOrDefault(e => e.Block == block && e.Address == executor) is not { } found)
        {
            return null;
        }

        var layout = MemoryHistory.Layout.Executor;

        var memory = new MemoryHistoryReader(MemoryHistory, position);

        if (!memory.TryRead(executor + (ulong)layout.StackField.Offset, out ulong stack) || stack == 0)
        {
            return null;
        }

        memory.TryRead(executor + (ulong)layout.CurrentInstructionField.Offset, out ulong current);

        var index = GetInstructionIndex(found.Instructions, current);

        var slotCount = ExpressionStackMap.GetSlotCount(ExpressionStackMap.Map(found.Instructions),
                                                        index,
                                                        ExpressionStackMap.GetLoadCount(found.Instructions));

        return new TraceEvaluationStack(stack, slotCount);
    }

    public bool IsExpressionInstruction(ulong value)
        => ModuleSymbols.Find(value) is { Offset: 0, Module: var module }
           && ModuleSymbols.GetSignature(value) is { } signature
           && ExpressionInstructionLookup.IsInstruction(module, signature);

    public string? GetModuleLabel(ulong value)
        => ModuleSymbols.Find(value) is { } found
            ? ModuleLabels.GetOrAdd(value, v => (found.IsString ? ReadLiteral(v) : null) ?? found.ToString())
            : null;

    public PlanOutputPath GetOutputPath(int nodeId, PlanOutputColumn column) => OutputLinks.Read(nodeId, column);

    public string? GetStatementResult(TracePosition position, SqlDbType type)
        => StatementResults.Read(position) is { } result
            ? PlanOutputValueReader.ReadVariant(new MemoryHistoryReader(MemoryHistory, result.Position), result.Variant, type)
            : null;

    public (TracePosition From, TracePosition To)? GetRowRange(ulong iterator) => OutputLinks.GetRowRange(iterator);

    internal void BuildOutputPaths() => OutputLinks.ReadAll();

    internal string? GetObjectClass(ulong address, TracePosition position)
        => (AddressMap.GetEntry(address, position) is { } entry && !IsFromEarlierBlock(entry, position)
               ? entry.VtableClassName ?? entry.ClassName
               : null)
           ?? GetVtableClass(address, position);

    private List<TraceExecutor> ReadExecutors()
    {
        var paths = new MemoryHistoryCallPathResolver(MemoryHistory, Store.Timeline, Store.Calls);

        return TraceExecutorReader.Read(MemoryHistory,
                                        b => GetMapClass(b) == TraceExecutorReader.ExecutorClass,
                                        paths.GetPath,
                                        GetVtableClass,
                                        a => ModuleSymbols.Find(a)?.Symbol);
    }

    private static int GetInstructionIndex(IReadOnlyList<TraceExecutorInstruction> instructions, ulong address)
    {
        foreach (var instruction in instructions)
        {
            if (address != 0 && instruction.Address == address)
            {
                return instruction.Index;
            }
        }

        return -1;
    }

    private List<TraceTree> ReadCompileTrees()
    {
        var stages = TraceStage.Build(Store.Timeline, Store);

        var constructions = AddressMap.GetEntries()
                                      .Where(e => e.Operation == AddressMapOperation.Constructed)
                                      .Where(e => (e.VtableClassName ?? e.ClassName) is not null)
                                      .Select(e => (e.Address, (e.VtableClassName ?? e.ClassName)!, e.Thread, e.FromPosition))
                                      .ToList();

        var references = TraceValueBindingReader.Read(Store, MemoryHistory.Layout, constructions);

        var names = TraceCallNameReader.Read(Store, MemoryHistory, GetObjectClass);

        var fills = TraceCallFillReader.Read(Store, MemoryHistory, GetObjectClass);

        var writers = TraceCallFillReader.ReadWriters(Store, MemoryHistory, GetObjectClass);

        var boundValues = TraceValueBindingReader.ReadValues(Store, MemoryHistory.Layout);

        var wrappers = GetIteratorWrappers();

        var writeEnds = TraceCallFillReader.ReadWriteEnds(Store);

        var locals = TraceCallLocalReader.Read(Store, MemoryHistory, GetArgumentLayout);

        var calls = TraceCallArgumentReader.Read(Store, GetArgumentLayout, f => TraceTreeDefinition.Default.IsCallerCall(f));

        return [.. stages.Where(s => s.Role == TraceStageRole.Compilation)
                         .Select(s => TraceTree.Build(MemoryHistory,
                                                      s,
                                                      stages,
                                                      constructions,
                                                      GetObjectClass,
                                                      references,
                                                      GetSymbolText,
                                                      GetCompilation(),
                                                      names,
                                                      (thread, from, to) => GetRows(thread, from, to, writeEnds),
                                                      fills,
                                                      boundValues,
                                                      GetRecordText,
                                                      GetBufferRecordText,
                                                      writers,
                                                      wrappers,
                                                      h => StorageIds.GetHoBt(h)?.Name,
                                                      o => StorageIds.GetObjectName(o),
                                                      (h, c) => StorageIds.GetColumnName(h, c),
                                                      i => TraceSortTableReader.GetPages(MemoryHistory, AddressMap, i),
                                                      GetStaticClass,
                                                      (h, o) => StorageIds.GetKeyType(h, o),
                                                      h => StorageIds.IsCompressed(h),
                                                      getVtableClass: GetVtableClassName,
                                                      locals: locals,
                                                      calls: calls,
                                                      getProbes: (owner, p, isClaimed) => ProbeReader.GetProbes(owner, p, isClaimed)))];
    }

    private Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)> GetIteratorWrappers()
    {
        var entries = AddressMap.GetEntries().Where(e => (e.VtableClassName ?? e.ClassName) is not null).ToList();

        var profiles = entries.Where(e => IteratorSymbolLookup.IsProfilingClass(e.VtableClassName ?? e.ClassName))
                              .ToLookup(e => e.Address);

        var iterators = entries.Where(e => e.Operation == AddressMapOperation.Constructed
                                           && IteratorSymbolLookup.IsIterator(e.VtableClassName ?? e.ClassName)
                                           && !IteratorSymbolLookup.IsProfilingClass(e.VtableClassName ?? e.ClassName))
                               .ToLookup(e => e.Address);

        var profileClass = profiles.SelectMany(p => p).Select(e => e.VtableClassName ?? e.ClassName).FirstOrDefault()
                           ?? IteratorSymbolLookup.ProfileClass;

        var wrappers = new Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>();

        foreach (var group in PlanNodes.GroupBy(n => n.PlanObject))
        {
            if (group.Select(n => n.Iterator).Distinct().ToList() is not [var first, var second])
            {
                continue;
            }

            if (profiles.Contains(first) != profiles.Contains(second))
            {
                var (wrapper, iterator) = profiles.Contains(first) ? (first, second) : (second, first);

                var entry = profiles[wrapper].MaxBy(e => e.FromPosition)!;

                wrappers[wrapper] = (iterator, (entry.VtableClassName ?? entry.ClassName)!, entry.FromPosition);
            }
            else if (iterators.Contains(first) != iterators.Contains(second))
            {
                var (wrapper, iterator) = iterators.Contains(first) ? (second, first) : (first, second);

                wrappers[wrapper] = (iterator, profileClass, iterators[iterator].Max(e => e.FromPosition));
            }
        }

        return wrappers;
    }

    private string? GetRecordText(ulong address, TracePosition position)
        => GetFrameRecordText(address, position) ?? WorkfilePageReader.GetRecordText(MemoryHistory, address, position);

    private string? GetFrameRecordText(ulong address, TracePosition position)
        => GetFrameRow(address, position) is { } row ? RowIdentifierText.GetText(row) : null;

    private RowIdentifier? GetFrameRow(ulong address, TracePosition position)
        => BufferPool.GetFrameReference(address, position) is { } reference
           && BufferPool.GetPageLayout(reference.Page, reference.DatabaseId)?.GetSlot(reference.Offset) is { } slot
            ? new RowIdentifier(reference.Page, (ushort)slot)
            : null;

    private string? GetBufferRecordText(ulong buffer, int slot, TracePosition position)
        => slot >= 0 && BufferPool.GetReference(buffer, position) is { IsBuffer: true } reference
            ? RowIdentifierText.GetText(reference.Page, slot)
            : null;

    private IReadOnlyList<TracePoint> GetRows(uint thread,
                                              TracePosition from,
                                              TracePosition to,
                                              List<(uint Thread, TracePoint Point)> writeEnds)
    {
        var returned = SourceTracks.RowReturns
                                   .Ticks
                                   .GetTicks(static v => v == (byte)RowReturnType.Returned)
                                   .Where(t => t.Thread == thread && from <= t.Span.From.Position && t.Span.To.Position <= to)
                                   .ToList();

        if (returned.Count == 0)
        {
            return [];
        }

        var root = returned.GroupBy(t => t.Operator)
                           .MinBy(g => g.First().Node.GetAncestors().Count())!
                           .Key;

        var calls = returned.Where(t => ReferenceEquals(t.Operator, root)).Select(t => t.Span).OrderBy(s => s.From.Position).ToList();

        var writes = writeEnds.Where(w => w.Thread == thread).Select(w => w.Point).ToList();

        var points = new List<TracePoint>(calls.Count);

        var write = 0;

        for (var index = 0; index < calls.Count; index++)
        {
            var call = calls[index];

            var next = index + 1 < calls.Count ? calls[index + 1].From.Position : to;

            while (write < writes.Count && writes[write].Position < call.From.Position)
            {
                write++;
            }

            var isWrittenAfter = write < writes.Count && writes[write].Position > call.To.Position && writes[write].Position < next;

            points.Add(isWrittenAfter ? writes[write] : call.To);
        }

        return points;
    }

    private bool IsFromEarlierBlock(AddressMapEntry entry, TracePosition position)
        => MemoryHistory.GetBlock(entry.Address, position) is >= 0 and var block
           && MemoryHistory.Blocks[block] is var item
           && entry.Address != item.Address
           && entry.FromPosition < item.FromPosition;

    private string? GetVtableClass(ulong address, TracePosition position)
        => new MemoryHistoryReader(MemoryHistory, position).TryRead(address, out ulong vtable) && vtable != 0
            ? GetVtableClassName(vtable)
            : null;

    private string? GetVtableClassName(ulong vtable)
        => VtableClasses.GetValueOrDefault(vtable)
           ?? (SharedVtables.TryGetValue(vtable, out var classes) ? VtableResolver.GetSharedClass(classes, MemoryHistory.Layout) : null);

    private string? GetMapClass(int block)
        => MemoryHistory.Blocks[block] is { IsStack: false } item
            ? AddressMap.GetVtableClassName(item.Address, item.FromPosition, item.ToPosition)
              ?? AddressMap.GetClassName(item.Address, item.FromPosition, item.ToPosition)
            : null;

    private ArgumentLayout? GetArgumentLayout(ulong function)
    {
        if (ModuleSymbols.GetSignature(function) is not { } signature)
        {
            return null;
        }

        var parameters = new List<string>();

        return FunctionSignature.TryParse(signature,
                                          ModuleSymbols.GetDecoratedName(function),
                                          null,
                                          parameters,
                                          out var functionType,
                                          out var returnType,
                                          out var hasReturnBuffer)
            ? ArgumentLayout.GetLayout(new FunctionSignature(parameters, functionType, returnType, hasReturnBuffer))
            : null;
    }

    private string? GetSymbolText(ulong address)
        => ModuleSymbols.Find(address) is { } found
            ? (found.IsString ? ReadLiteralText(address) : null) ?? found.Symbol
            : null;

    private string? GetStaticClass(ulong address)
        => ModuleSymbols.GetDataName(address) is { } name ? StaticObjectResolver.GetClassName(name) : null;

    private string? ReadLiteral(ulong address)
    {
        if (ModuleImages.Count == 0)
        {
            return null;
        }

        using var images = new ImageText(ModuleImages);

        Span<byte> bytes = stackalloc byte[LiteralBytes];

        var count = images.Read(address, bytes, isReadOnly: true);

        return count == 0 ? null : MemoryHistoryTextReader.GetLiteralLabel(bytes[..count]);
    }

    private string? ReadLiteralText(ulong address)
    {
        if (ModuleImages.Count == 0)
        {
            return null;
        }

        using var images = new ImageText(ModuleImages);

        Span<byte> bytes = stackalloc byte[LiteralBytes];

        var count = images.Read(address, bytes, isReadOnly: true);

        return count == 0 ? null : MemoryHistoryTextReader.GetLiteralText(bytes[..count], out _);
    }

    private Dictionary<CallTreeNode, int[]> GetCallActivity(TraceTimeline window)
    {
        lock (ActivityByWindow)
        {
            if (!ActivityByWindow.TryGetValue(window, out var activity))
            {
                activity = window.GetCallActivity(ActivityBuckets);

                ActivityByWindow[window] = activity;
            }

            return activity;
        }
    }

    private TraceTimeline GetQueryTimeline()
        => QueryRoots.Count > 0
            ? Store.Timeline.CropTo(QueryRoots.ToHashSet<CallTreeNode>(ReferenceEqualityComparer.Instance)) ?? Store.Timeline
            : Store.Timeline;
}
