using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeRecordWatch(ulong Holder, int Block, MemoryField Pointer, MemoryField? Slot, int[] FillBlocks);
