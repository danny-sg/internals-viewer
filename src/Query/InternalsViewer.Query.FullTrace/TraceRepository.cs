using System.Collections.Concurrent;
using System.Data;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Compilation;
using InternalsViewer.Query.FullTrace.Tree;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Graph;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Locators.Values;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Timeline.Stages;
using InternalsViewer.Query.FullTrace.Timeline.Stages.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Sources.Enums;

namespace InternalsViewer.Query.FullTrace;

public sealed class TraceRepository : ITraceRepository
{
    internal const int ActivityBuckets = 96;

    private const int LiteralBytes = 256;

    internal TraceRepository(TraceResult trace)
    {
        Trace = trace;
    }

    public TraceResult Trace { get; }

    public TraceHashTableMap HashTables => field ??= new TraceHashTableMap(Trace);

    public AllocationNameMap AllocationNames
        => field ??= AllocationNameMap.Build(Trace.MemoryHistory,
                                             Trace.Store.Calls,
                                             b => Trace.AddressMap.GetSite(b.Address, b.FromPosition, b.ToPosition));

    public IReadOnlyDictionary<int, IReadOnlyList<PlanOutputColumn>> OutputColumns
        => field ??= IteratorPlanNode.GetOutputColumns(LinkedPlanNodes);

    public IReadOnlyList<CallTreeNode> QueryRoots => Roots ??= QueryExecutionCropper.GetRoots(Trace.CallTree);

    public TraceTimeline QueryTimeline => CroppedTimeline ??= GetQueryTimeline();

    public List<(ulong Address, string ClassName, uint Thread, TracePosition Position)> Constructions
        => field ??= [.. Trace.AddressMap.GetEntries()
                              .Where(e => e.Operation == AddressMapOperation.Constructed)
                              .Where(e => (e.VtableClassName ?? e.ClassName) is not null)
                              .Select(e => (e.Address, (e.VtableClassName ?? e.ClassName)!, e.Thread, e.FromPosition))];

    public Dictionary<ulong, ulong> References
        => field ??= TraceValueBindingReader.Read(Trace.Store, Trace.MemoryHistory.Layout, Constructions);

    public Dictionary<ulong, (ulong Value, TracePosition Position)> BoundValues
        => field ??= TraceValueBindingReader.ReadValues(Trace.Store, Trace.MemoryHistory.Layout);

    public Dictionary<ulong, string> CallNames
        => field ??= TraceCallNameReader.Read(Trace.Store, Trace.MemoryHistory, (a, p) => At(p).GetClass(a));

    public List<(ulong Source, ulong Target, TracePosition Position, string? Label)> Fills
        => field ??= TraceCallFillReader.Read(Trace.Store, Trace.MemoryHistory, (a, p) => At(p).GetClass(a));

    public List<(ulong Writer, ulong Target, TracePosition Position)> Writers
        => field ??= TraceCallFillReader.ReadWriters(Trace.Store, Trace.MemoryHistory, (a, p) => At(p).GetClass(a));

    public Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)> IteratorWrappers
        => field ??= ReadIteratorWrappers();

    public List<TraceTreeLocal> Locals => field ??= TraceCallLocalReader.Read(Trace.Store, Trace.MemoryHistory, GetArgumentLayout);

    public TraceTreeCallMap CallMap
        => field ??= TraceCallArgumentReader.Read(Trace.Store, GetArgumentLayout, f => TraceTreeDefinition.Default.IsCallerCall(f));

    internal IReadOnlyList<IteratorPlanNode> LinkedPlanNodes
        => field ??= Trace.PlanLink.PlanObjects.Count == 0
            ? Trace.PlanNodes
            : [.. Trace.PlanNodes.Where(p => Trace.PlanLink.PlanObjects.ContainsKey(p.PlanObject))];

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

    private ConcurrentDictionary<(int Block, int Offset), TracePosition> FirstWrites { get; } = new();

    private Dictionary<TraceTimeline, Dictionary<CallTreeNode, int[]>> ActivityByWindow { get; } =
        new(ReferenceEqualityComparer.Instance);

    private PlanOutputLinkReader OutputLinks => field ??= new PlanOutputLinkReader(Trace);

    private PlanOutputResultReader StatementResults => field ??= new PlanOutputResultReader(Trace);

    private DeclaredTypeMap DeclaredTypes => field ??= DeclaredTypeMap.Build(Trace.MemoryHistory, GetBlockClass);

    private TracePageProbeReader ProbeReader
        => field ??= new TracePageProbeReader(p => Trace.Store.Timeline.GetStack(p),
                                              isProbe => Trace.Store.Timeline.GetSpans(n => isProbe(n.Symbol)),
                                              Trace.PageReads,
                                              r => At(r.Position).GetFrameRow(r.Address),
                                              Trace.Store.Timeline.GetPoint);

    private List<(uint Thread, TracePoint Point)> WriteEnds => field ??= TraceCallFillReader.ReadWriteEnds(Trace.Store);

    public void SetActivityWindow(TraceTimeline window)
    {
        if (ReferenceEquals(ActivityWindow, window))
        {
            return;
        }

        ActivityWindow = window;

        Trace.CallTree.SetCallActivity(() => GetCallActivity(window));

        Trace.CallTree.ComputeActivity(ActivityBuckets);
    }

    public string? GetVtableClass(int block)
        => BlockClasses.GetOrAdd(block, b => ObjectClassResolver.GetClass(Trace.MemoryHistory, Trace.VtableClasses, b, []).ClassName);

    public string? GetBlockClass(int block)
        => Trace.MemoryHistory.Blocks[block] is var item
           && (Trace.AddressMap.GetVtableClassName(item.Address, item.FromPosition, item.ToPosition)
               ?? Trace.AddressMap.GetClassName(item.Address, item.FromPosition, item.ToPosition)) is { } className
            ? className
            : item.IsStack ? null : GetVtableClass(block);

    public string? GetTextLabel(int block) => BlockTexts.GetOrAdd(block, b => MemoryHistoryTextReader.GetLabel(Trace.MemoryHistory, b));

    public MemoryListNode? GetListNode(int block)
        => (ListReader ??= new MemoryListReader(Trace.MemoryHistory, Trace.AddressMap)).GetNode(block);

    public TraceCompilation GetCompilation() => Compilation ??= TraceCompilationReader.Read(Trace);

    public IReadOnlyList<TraceTree> GetCompileTrees() => CompileTrees ??= ReadCompileTrees();

    public IReadOnlyList<TraceExecutor> GetExecutors() => Executors ??= ReadExecutors();

    public bool IsVtable(ulong value)
        => Trace.VtableClasses.ContainsKey(value)
           || Trace.ModuleSymbols.Find(value) is { Offset: 0, Symbol: { } symbol } && VtableResolver.GetClassName(symbol) is not null;

    public string? GetVtableBase(ulong value)
        => Trace.ModuleSymbols.GetDecoratedName(value) is { } decorated ? VtableResolver.GetBaseName(decorated) : null;

    public string? GetInterfaceName(ulong address, TracePosition position)
        => At(position).TryRead(address, out ulong vtable) ? GetVtableBase(vtable) : null;

    public string? GetDeclaredType(int block) => DeclaredTypes.Get(block);

    public bool IsDeclaredArray(int block) => DeclaredTypes.IsArray(block);

    public ulong? GetInstructionOperand(ulong instruction, TracePosition position)
    {
        var block = Trace.MemoryHistory.GetBlock(instruction, position);

        if (block < 0 || DeclaredTypes.GetSource(block) is not { } source)
        {
            return null;
        }

        var layout = Trace.MemoryHistory.Layout;

        var code = layout.CodeInstruction;

        var memory = At(position);

        var program = Trace.MemoryHistory.Blocks[source].Address;

        if (GetExecutors().FirstOrDefault(e => e.Program == program && Trace.MemoryHistory.IsLive(e.Block, position)) is { } executor)
        {
            return executor.Instructions.FirstOrDefault(i => i.Address == instruction).OperandValue;
        }

        if (code.Size <= 0
            || !memory.TryRead(program, layout.Expression.InstructionsField, out ulong first)
            || !memory.TryRead(program, layout.Expression.OperandsField, out ulong operands)
            || !memory.TryRead(program, layout.Expression.OperandCountField, out int operandCount)
            || instruction < first
            || (instruction - first) % (ulong)code.Size != 0)
        {
            return null;
        }

        var end = Trace.MemoryHistory.Blocks[block].Address + (ulong)Trace.MemoryHistory.Blocks[block].Size;

        var entries = new List<(int Count, int Operand, string? Handler)>();

        for (var address = first; address + (ulong)code.Size <= end; address += (ulong)code.Size)
        {
            memory.TryRead(address, code.HandlerField, out ulong handler);

            memory.TryRead(address, code.StackChangeField, out int count);

            memory.TryRead(address, code.FirstParameterField, out int operand);

            entries.Add((count, operand, handler == 0 ? null : Trace.ModuleSymbols.Find(handler)?.Symbol));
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
        var block = Trace.MemoryHistory.GetBlock(executor, position);

        if (block < 0 || GetExecutors().FirstOrDefault(e => e.Block == block && e.Address == executor) is not { } found)
        {
            return null;
        }

        var layout = Trace.MemoryHistory.Layout.Executor;

        var memory = At(position);

        if (!memory.TryRead(executor, layout.StackField, out ulong stack) || stack == 0)
        {
            return null;
        }

        memory.TryRead(executor, layout.CurrentInstructionField, out ulong current);

        var index = GetInstructionIndex(found.Instructions, current);

        var slotCount = ExpressionStackMap.GetSlotCount(ExpressionStackMap.Map(found.Instructions),
                                                        index,
                                                        ExpressionStackMap.GetLoadCount(found.Instructions));

        return new TraceEvaluationStack(stack, slotCount);
    }

    public bool IsExpressionInstruction(ulong value)
        => Trace.ModuleSymbols.Find(value) is { Offset: 0, Module: var module }
           && Trace.ModuleSymbols.GetSignature(value) is { } signature
           && ExpressionInstructionLookup.IsInstruction(module, signature);

    public string? GetModuleLabel(ulong value)
        => Trace.ModuleSymbols.Find(value) is { } found
            ? ModuleLabels.GetOrAdd(value, v => (found.IsString ? ReadLiteral(v) : null) ?? found.ToString())
            : null;

    public PlanOutputPath GetOutputPath(int nodeId, PlanOutputColumn column) => OutputLinks.Read(nodeId, column);

    public string? GetStatementResult(TracePosition position, SqlDbType type)
        => StatementResults.Read(position) is { } result
            ? PlanOutputValueReader.ReadVariant(At(result.Position), result.Variant, type)
            : null;

    public (TracePosition From, TracePosition To)? GetRowRange(ulong iterator) => OutputLinks.GetRowRange(iterator);

    public TracePosition GetFirstWrite(int block, int offset)
        => FirstWrites.GetOrAdd((block, offset), static (k, s) => s.GetFirstWrite(k.Block, k.Offset), Trace.MemoryHistory);

    public TraceState At(TracePosition position) => new(Trace, position);

    MemoryHistoryStore ITraceRepository.MemoryHistory => Trace.MemoryHistory;

    string? ITraceRepository.GetClass(ulong address, TracePosition position) => At(position).GetClass(address);

    string? ITraceRepository.GetRecordText(ulong address, TracePosition position) => At(position).GetRecordText(address);

    string? ITraceRepository.GetBufferRecordText(ulong buffer, int slot, TracePosition position)
        => At(position).GetBufferRecordText(buffer, slot);

    string? ITraceRepository.GetSymbolText(ulong address)
        => Trace.ModuleSymbols.Find(address) is { } found
            ? (found.IsString ? ReadLiteralText(address) : null) ?? found.Symbol
            : null;

    string? ITraceRepository.GetStaticClass(ulong address)
        => Trace.ModuleSymbols.GetDataName(address) is { } name ? StaticObjectResolver.GetClassName(name) : null;

    string? ITraceRepository.GetVtableClass(ulong vtable) => GetVtableClassName(vtable);

    string? IMemoryNameLookup.GetHoBtName(ulong hobtId) => Trace.StorageIds.GetHoBt(hobtId)?.Name;

    string? IMemoryNameLookup.GetObjectName(int objectId) => Trace.StorageIds.GetObjectName(objectId);

    string? ITraceRepository.GetColumnName(ulong hobtId, int columnId) => Trace.StorageIds.GetColumnName(hobtId, columnId);

    TypeInfo? ITraceRepository.GetKeyType(ulong hobtId, int keyOrdinal) => Trace.StorageIds.GetKeyType(hobtId, keyOrdinal);

    bool ITraceRepository.IsCompressed(ulong hobtId) => Trace.StorageIds.IsCompressed(hobtId);

    List<TracePoint> ITraceRepository.GetRowPoints(uint thread, TracePosition from, TracePosition to)
    {
        var returned = Trace.SourceTracks.RowReturns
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

        var writes = WriteEnds.Where(w => w.Thread == thread).Select(w => w.Point).ToList();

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

    List<(int Block, TraceSortPartType Type)> ITraceRepository.GetSortPages(ulong iterator)
        => TraceSortTableReader.GetPages(Trace.MemoryHistory, Trace.AddressMap, iterator);

    List<TracePageProbe> ITraceRepository.GetProbes(TraceSpan owner, GlobPattern function, Func<TraceSpan, bool> isClaimed)
        => ProbeReader.GetProbes(owner, function, isClaimed);

    internal void BuildOutputPaths() => OutputLinks.ReadAll();

    internal string? GetVtableClassName(ulong vtable)
        => Trace.VtableClasses.GetValueOrDefault(vtable)
           ?? (Trace.SharedVtables.TryGetValue(vtable, out var classes)
                   ? VtableResolver.GetSharedClass(classes, Trace.MemoryHistory.Layout)
                   : null);

    private List<TraceExecutor> ReadExecutors()
    {
        var paths = new MemoryHistoryCallPathResolver(Trace.MemoryHistory, Trace.Store.Timeline, Trace.Store.Calls);

        return TraceExecutorReader.Read(Trace.MemoryHistory,
                                        b => GetBlockClass(b) == TraceExecutorReader.ExecutorClass,
                                        paths.GetPath,
                                        GetVtableClass,
                                        a => Trace.ModuleSymbols.Find(a)?.Symbol);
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
        var stages = TraceStage.Build(Trace.Store.Timeline, Trace.Store);

        return [.. stages.Where(s => s.Role == TraceStageRole.Compilation).Select(s => TraceTree.Build(this, s, stages))];
    }

    private Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)> ReadIteratorWrappers()
    {
        var entries = Trace.AddressMap.GetEntries().Where(e => (e.VtableClassName ?? e.ClassName) is not null).ToList();

        var profiles = entries.Where(e => IteratorSymbolLookup.IsProfilingClass(e.VtableClassName ?? e.ClassName))
                              .ToLookup(e => e.Address);

        var iterators = entries.Where(e => e.Operation == AddressMapOperation.Constructed
                                           && IteratorSymbolLookup.IsIterator(e.VtableClassName ?? e.ClassName)
                                           && !IteratorSymbolLookup.IsProfilingClass(e.VtableClassName ?? e.ClassName))
                               .ToLookup(e => e.Address);

        var profileClass = profiles.SelectMany(p => p).Select(e => e.VtableClassName ?? e.ClassName).FirstOrDefault()
                           ?? IteratorSymbolLookup.ProfileClass;

        var wrappers = new Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)>();

        foreach (var group in Trace.PlanNodes.GroupBy(n => n.PlanObject))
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

    private ArgumentLayout? GetArgumentLayout(ulong function)
    {
        if (Trace.ModuleSymbols.GetSignature(function) is not { } signature)
        {
            return null;
        }

        var parameters = new List<string>();

        return FunctionSignature.TryParse(signature,
                                          Trace.ModuleSymbols.GetDecoratedName(function),
                                          null,
                                          parameters,
                                          out var functionType,
                                          out var returnType,
                                          out var hasReturnBuffer)
            ? ArgumentLayout.GetLayout(new FunctionSignature(parameters, functionType, returnType, hasReturnBuffer))
            : null;
    }

    private string? ReadLiteral(ulong address)
    {
        if (Trace.ModuleImages.Count == 0)
        {
            return null;
        }

        using var images = new ImageText(Trace.ModuleImages);

        Span<byte> bytes = stackalloc byte[LiteralBytes];

        var count = images.Read(address, bytes, isReadOnly: true);

        return count == 0 ? null : MemoryHistoryTextReader.GetLiteralLabel(bytes[..count]);
    }

    private string? ReadLiteralText(ulong address)
    {
        if (Trace.ModuleImages.Count == 0)
        {
            return null;
        }

        using var images = new ImageText(Trace.ModuleImages);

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
            ? Trace.Store.Timeline.CropTo(QueryRoots.ToHashSet<CallTreeNode>(ReferenceEqualityComparer.Instance)) ?? Trace.Store.Timeline
            : Trace.Store.Timeline;
}
