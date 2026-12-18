using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures;
using InternalsViewer.Query.FullTrace.Memory.Structures.Pages;

namespace InternalsViewer.Query.FullTrace;

public sealed class TraceState : ITraceMemoryReader
{
    internal TraceState(TraceResult trace, TracePosition position)
    {
        Trace = trace;

        Position = position;
    }

    public TraceResult Trace { get; }

    public TracePosition Position { get; }

    public EngineLayout Layout => Trace.MemoryHistory.Layout;

    private MemoryHistoryReader Memory => field ??= new MemoryHistoryReader(Trace.MemoryHistory, Position);

    public int Read(ulong address, Span<byte> destination) => Memory.Read(address, destination);

    public T? GetStructure<T>(ulong address) where T : class, ITraceStructure<T> => T.Read(this, address);

    public string? GetClass(ulong address)
        => (Trace.AddressMap.GetEntry(address, Position) is { } entry && !IsFromEarlierBlock(entry)
               ? entry.VtableClassName ?? entry.ClassName
               : null)
           ?? GetVtableClass(address);

    public string? GetInterfaceName(ulong address)
        => Memory.TryRead(address, out ulong vtable) ? Trace.Repository.GetVtableBase(vtable) : null;

    internal string? GetVtableClass(ulong address)
        => Memory.TryRead(address, out ulong vtable) && vtable != 0 ? Trace.Repository.GetVtableClassName(vtable) : null;

    public List<ulong>? GetArray(ulong address, int maximumCount)
    {
        var block = address == 0 ? -1 : Memory.GetBlock(address);

        if (block < 0)
        {
            return null;
        }

        var end = Trace.MemoryHistory.Blocks[block].Address + (ulong)Trace.MemoryHistory.Blocks[block].Size;

        var count = (int)Math.Min((end - address) / sizeof(ulong), (ulong)maximumCount);

        var values = new List<ulong>(count);

        for (var index = 0; index < count; index++)
        {
            values.Add(Memory.TryRead(address + (ulong)(index * sizeof(ulong)), out ulong value) ? value : 0);
        }

        return values;
    }

    internal RowIdentifier? GetFrameRow(ulong address)
        => Trace.BufferPool.GetFrameReference(address, Position) is { } reference
           && Trace.BufferPool.GetPageLayout(reference.Page, reference.DatabaseId)?.GetSlot(reference.Offset) is { } slot
            ? new RowIdentifier(reference.Page, (ushort)slot)
            : null;

    internal string? GetRecordText(ulong address)
        => (GetFrameRow(address) is { } row ? RowIdentifierText.GetText(row) : null)
           ?? WorkfilePageReader.GetRecordText(Trace.MemoryHistory, address, Position);

    internal string? GetBufferRecordText(ulong buffer, int slot)
        => slot >= 0 && Trace.BufferPool.GetReference(buffer, Position) is { IsBuffer: true } reference
            ? RowIdentifierText.GetText(reference.Page, slot)
            : null;

    private bool IsFromEarlierBlock(AddressMapEntry entry)
        => Trace.MemoryHistory.GetBlock(entry.Address, Position) is >= 0 and var block
           && Trace.MemoryHistory.Blocks[block] is var item
           && entry.Address != item.Address
           && entry.FromPosition < item.FromPosition;
}
