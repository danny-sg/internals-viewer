using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Compilation;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace.Tests;

internal sealed class FakeTraceRepository(MemoryHistoryStore store) : ITraceRepository
{
    public MemoryHistoryStore MemoryHistory => store;

    public List<(ulong Address, string ClassName, uint Thread, TracePosition Position)> Constructions { get; init; } = [];

    public Dictionary<ulong, ulong> References { get; init; } = [];

    public Dictionary<ulong, (ulong Value, TracePosition Position)> BoundValues { get; init; } = [];

    public Dictionary<ulong, string> CallNames { get; init; } = [];

    public List<(ulong Source, ulong Target, TracePosition Position, string? Label)> Fills { get; init; } = [];

    public List<(ulong Writer, ulong Target, TracePosition Position)> Writers { get; init; } = [];

    public Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)> IteratorWrappers { get; init; } = [];

    public List<TraceTreeLocal> Locals { get; init; } = [];

    public TraceTreeCallMap CallMap { get; init; } = TraceTreeCallMapHelper.Empty;

    public TraceCompilation Compilation { get; init; } = TraceCompilation.Empty;

    public Func<ulong, TracePosition, string?>? GetClass { get; init; }

    public Func<ulong, TracePosition, string?>? GetRecordText { get; init; }

    public Func<ulong, int, TracePosition, string?>? GetBufferRecordText { get; init; }

    public Func<ulong, string?>? GetSymbolText { get; init; }

    public Func<ulong, string?>? GetStaticClass { get; init; }

    public SchemaProvider? Schema { get; init; }

    public Func<uint, TracePosition, TracePosition, List<TracePoint>>? GetRowPoints { get; init; }

    public Func<ulong, List<(int Block, TraceSortPartType Type)>>? GetSortPages { get; init; }

    public Func<TraceSpan, GlobPattern, Func<TraceSpan, bool>, List<TracePageProbe>>? GetProbes { get; init; }

    private TraceResult Trace
        => field ??= new(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], [])))
        {
            MemoryHistory = store
        };

    TraceState ITraceRepository.At(TracePosition position) => Trace.Repository.At(position);

    string? ITraceRepository.GetClass(ulong address, TracePosition position) => GetClass?.Invoke(address, position);

    string? ITraceRepository.GetRecordText(ulong address, TracePosition position) => GetRecordText?.Invoke(address, position);

    string? ITraceRepository.GetBufferRecordText(ulong buffer, int slot, TracePosition position)
        => GetBufferRecordText?.Invoke(buffer, slot, position);

    string? ITraceRepository.GetSymbolText(ulong address) => GetSymbolText?.Invoke(address);

    string? ITraceRepository.GetStaticClass(ulong address) => GetStaticClass?.Invoke(address);

    string? ITraceRepository.GetVtableClass(ulong vtable)
        => GetSymbolText?.Invoke(vtable) is { } symbol ? VtableResolver.GetClassName(symbol) : null;

    List<TracePoint> ITraceRepository.GetRowPoints(uint thread, TracePosition from, TracePosition to)
        => GetRowPoints?.Invoke(thread, from, to) ?? [];

    List<(int Block, TraceSortPartType Type)> ITraceRepository.GetSortPages(ulong iterator) => GetSortPages?.Invoke(iterator) ?? [];

    List<TracePageProbe> ITraceRepository.GetProbes(TraceSpan owner, GlobPattern function, Func<TraceSpan, bool> isClaimed)
        => GetProbes?.Invoke(owner, function, isClaimed) ?? [];

    TraceCompilation ITraceRepository.GetCompilation() => Compilation;

    TracePosition ITraceRepository.GetFirstWrite(int block, int offset) => store.GetFirstWrite(block, offset);
}
