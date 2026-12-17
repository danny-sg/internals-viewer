using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.MemoryObject;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.Export;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Timeline.Tracks;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Symbols.Search;
using InternalsViewer.Query.FullTrace.Timeline.Lifetimes;

namespace InternalsViewer.Query.FullTrace;

public sealed record TraceResult(CallTree CallTree, TraceStore Store) : IRunExtra
{
    public IteratorPlanLink PlanLink { get; init; } = IteratorPlanLink.Empty;

    public OperatorFrameMap OperatorFrames { get; init; } = OperatorFrameMap.Empty;

    internal IReadOnlyList<IteratorPlanNode> PlanNodes { get; init; } = [];

    public HoBtAccessMap HoBtAccess { get; init; } = HoBtAccessMap.Empty;

    public AllocationIndex Allocation { get; init; } = AllocationIndex.Empty;

    public TraceOperatorLifetimeList Lifetimes { get; init; } = TraceOperatorLifetimeList.Empty;

    public AddressMap AddressMap { get; init; } = AddressMap.Empty;

    public SchemaProvider? Schema { get; set; }

    public IReadOnlyDictionary<ulong, string> VtableClasses { get; init; } = new Dictionary<ulong, string>();

    internal Dictionary<ulong, string[]> SharedVtables { get; init; } = [];

    internal IReadOnlyList<TraceModule> ModuleImages { get; init; } = [];

    internal ModuleSymbolIndex ModuleSymbols { get; init; } = ModuleSymbolIndex.Empty;

    public MemoryObjectMap MemoryObjects { get; init; } = MemoryObjectMap.Empty;

    public TraceBufferPool BufferPool { get; init; } = TraceBufferPool.Empty;

    internal TracePageReadList PageReads { get; init; } = TracePageReadList.Empty;

    public TracePageAccessList PageAccesses { get; init; } = TracePageAccessList.Empty;

    public MemoryHistoryStore MemoryHistory { get; init; } = MemoryHistoryStore.Empty;

    internal Version? ServerVersion { get; init; }

    public TraceSourceTrackMap SourceTracks
    {
        get => field ??= new TraceSourceTrackMap(Store.Timeline, Store.Calls, Lifetimes);
        init;
    }

    public TraceRepository Repository
        => field is { } repository && ReferenceEquals(repository.Trace, this) ? repository : field = new TraceRepository(this);
}
