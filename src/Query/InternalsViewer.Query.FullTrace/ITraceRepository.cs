using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Query.FullTrace.Compilation;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Timeline.Spans;
using InternalsViewer.Query.FullTrace.Tree.Snapshots;

namespace InternalsViewer.Query.FullTrace;

internal interface ITraceRepository : IMemoryNameLookup
{
    MemoryHistoryStore MemoryHistory { get; }

    List<(ulong Address, string ClassName, uint Thread, TracePosition Position)> Constructions { get; }

    Dictionary<ulong, ulong> References { get; }

    Dictionary<ulong, (ulong Value, TracePosition Position)> BoundValues { get; }

    Dictionary<ulong, string> CallNames { get; }

    List<(ulong Source, ulong Target, TracePosition Position, string? Label)> Fills { get; }

    List<(ulong Writer, ulong Target, TracePosition Position)> Writers { get; }

    Dictionary<ulong, (ulong Iterator, string ClassName, TracePosition From)> IteratorWrappers { get; }

    List<TraceTreeLocal> Locals { get; }

    TraceTreeCallMap CallMap { get; }

    string? GetClass(ulong address, TracePosition position);

    string? GetRecordText(ulong address, TracePosition position);

    string? GetBufferRecordText(ulong buffer, int slot, TracePosition position);

    string? GetSymbolText(ulong address);

    string? GetStaticClass(ulong address);

    string? GetVtableClass(ulong vtable);

    string? GetColumnName(ulong hobtId, int columnId);

    TypeInfo? GetKeyType(ulong hobtId, int keyOrdinal);

    bool IsCompressed(ulong hobtId);

    List<TracePoint> GetRowPoints(uint thread, TracePosition from, TracePosition to);

    List<(int Block, TraceSortPartType Type)> GetSortPages(ulong iterator);

    List<TracePageProbe> GetProbes(TraceSpan owner, GlobPattern function, Func<TraceSpan, bool> isClaimed);

    TraceCompilation GetCompilation();

    TracePosition GetFirstWrite(int block, int offset);
}
