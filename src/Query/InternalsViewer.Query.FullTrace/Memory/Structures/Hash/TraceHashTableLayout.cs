using InternalsViewer.Query.FullTrace.Memory.Layouts;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Hash;

public static class TraceHashTableLayout
{
    public const string GroupClass = "CHashWorkfilePartitionGroup";

    public const string PartitionClass = "CHashWorkfilePartitionInstance";

    internal const string WorktableGroupClass = "CHashWorktablePartitionGroup";

    internal const string ValueClass = "CValHash";

    public const int GroupsPerSide = 3;

    public static ulong GetListHead(EngineLayout layout, ulong group) => group + (ulong)layout.HashGroup.LastPartitionField.Offset;

    public static ulong GetPartitionLink(EngineLayout layout, ulong partition)
        => partition + (ulong)layout.HashPartition.PreviousPartitionField.Offset;

    public static ulong GetBucketAddress(EngineLayout layout, ulong page, int firstBucket, int bucket)
        => page + (ulong)((bucket - firstBucket) * layout.HashItem.Size);

    public static ulong GetItemAddress(EngineLayout layout, ulong page, int offset)
        => page + (ulong)(offset / layout.HashItem.Size * layout.HashItem.Size);

    public static int GetEndBucket(EngineLayout layout, TraceHashPartition partition, int firstBucket)
        => Math.Min(firstBucket + layout.HashItem.BucketsPerPage, partition.BucketCount);

    public static bool IsOnPage(EngineLayout layout, int bucket, int firstBucket)
        => bucket >= firstBucket && bucket < firstBucket + layout.HashItem.BucketsPerPage;
}
