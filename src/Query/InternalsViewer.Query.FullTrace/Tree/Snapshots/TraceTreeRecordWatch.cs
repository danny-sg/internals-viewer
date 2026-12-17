using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeRecordWatch(ulong Holder, int Block, MemoryField Pointer, MemoryField? Slot, int[] FillBlocks)
{
    public bool Equals(TraceTreeRecordWatch? other)
        => other is not null
           && Holder == other.Holder
           && Block == other.Block
           && Pointer == other.Pointer
           && Slot == other.Slot
           && FillBlocks.AsSpan().SequenceEqual(other.FillBlocks);

    public override int GetHashCode() => HashCode.Combine(Holder, Block, Pointer, Slot);
}
