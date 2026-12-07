using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Structures.Hash;

[Trait("Category", "Unit")]
public class TraceHashTableLayoutTests
{
    private const ulong Group = 0x10000;

    private const ulong Partition = 0x20000;

    private const ulong BucketPage = 0x50000;

    private static EngineLayout Layout => EngineLayout.Latest;

    private static int ItemSize => Layout.HashItem.Size;

    private static int BucketsPerPage => Layout.HashItem.BucketsPerPage;

    [Fact]
    public void The_Partition_List_Ends_At_The_Group_And_Links_Each_Partition_Through_Its_Previous_Partition()
        => Assert.Equal((Group + (ulong)Layout.HashGroup.LastPartitionField.Offset,
                         Partition + (ulong)Layout.HashPartition.PreviousPartitionField.Offset),
                        (TraceHashTableLayout.GetListHead(Layout, Group), TraceHashTableLayout.GetPartitionLink(Layout, Partition)));

    [Fact]
    public void A_Bucket_Is_One_Item_On_From_The_Bucket_Before_It_On_Its_Page()
        => Assert.Equal(BucketPage + 3 * (ulong)ItemSize,
                        TraceHashTableLayout.GetBucketAddress(Layout, BucketPage, BucketsPerPage, BucketsPerPage + 3));

    [Fact]
    public void An_Offset_On_A_Bucket_Page_Is_In_The_Item_That_Holds_It()
    {
        int[] offsets = [0, ItemSize - 1, ItemSize, 2 * ItemSize + 1];

        Assert.Equal([BucketPage, BucketPage, BucketPage + (ulong)ItemSize, BucketPage + 2 * (ulong)ItemSize],
                     offsets.Select(o => TraceHashTableLayout.GetItemAddress(Layout, BucketPage, o)));
    }

    [Fact]
    public void A_Bucket_Page_Ends_After_A_Page_Of_Buckets_Or_At_The_End_Of_A_Smaller_Partition()
    {
        var large = GetPartition(2 * BucketsPerPage);

        var small = GetPartition(BucketsPerPage / 2);

        Assert.Equal((BucketsPerPage, BucketsPerPage / 2),
                     (TraceHashTableLayout.GetEndBucket(Layout, large, 0), TraceHashTableLayout.GetEndBucket(Layout, small, 0)));
    }

    [Fact]
    public void A_Bucket_Is_On_The_Page_That_Starts_At_Or_Before_It_Until_The_Next_Page()
    {
        int[] buckets = [BucketsPerPage - 1, BucketsPerPage, 2 * BucketsPerPage - 1, 2 * BucketsPerPage];

        Assert.Equal([false, true, true, false], buckets.Select(b => TraceHashTableLayout.IsOnPage(Layout, b, BucketsPerPage)));
    }

    private static TraceHashPartition GetPartition(int bucketCount) => new(0, Partition, 0, (uint)bucketCount - 1, 0, 0, [], []);
}
