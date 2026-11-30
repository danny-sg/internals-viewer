using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.Events.Consolidation;
using InternalsViewer.Query.Events.Latches;
using InternalsViewer.Query.Events.Locks;
using InternalsViewer.Query.Events.Reads;
using InternalsViewer.Query.Events.Waits;

namespace InternalsViewer.Query.Tests.UnitTests.Events.Consolidation;

[Trait("Category", "Unit")]
public class IntervalCollapserTests
{
    [Fact]
    public void Latch_Release_Is_Folded_Into_Its_Acquire_Even_When_Captured_First()
    {
        // Capture order is unreliable: the release is buffered ahead of its acquire. The fold must still pair them by
        // latch address and move the release's hold duration onto the acquire.
        var release = Latch("latch_released", latchAddress: 500, timeUs: 1_000, durationUs: 75);

        var acquire = Latch("latch_acquired", latchAddress: 500, timeUs: 1_000, durationUs: 0);

        var result = IntervalCollapser.Collapse([release, acquire]);

        var kept = Assert.IsType<LatchEvent>(Assert.Single(result));

        Assert.Equal("latch_acquired", kept.Name);
        Assert.Equal(75, kept.DurationUs);
    }

    [Fact]
    public void Repeated_Holds_On_One_Latch_Pair_Positionally_In_Time_Order()
    {
        var acquire1 = Latch("latch_acquired", latchAddress: 500, timeUs: 1_000, durationUs: 0);

        var release1 = Latch("latch_released", latchAddress: 500, timeUs: 1_000, durationUs: 10);

        var acquire2 = Latch("latch_acquired", latchAddress: 500, timeUs: 2_000, durationUs: 0);

        var release2 = Latch("latch_released", latchAddress: 500, timeUs: 2_000, durationUs: 20);

        var result = IntervalCollapser.Collapse([acquire1, release1, acquire2, release2]);

        var acquires = result.OfType<LatchEvent>().Where(l => l.Name == "latch_acquired").OrderBy(l => l.TimeUs).ToList();

        Assert.Equal(2, acquires.Count);
        Assert.Equal(10, acquires[0].DurationUs);
        Assert.Equal(20, acquires[1].DurationUs);
    }

    [Fact]
    public void File_Read_Completed_Folds_Its_Size_Onto_The_Begin()
    {
        // Only the completed carries the size (the page range); the begin (offset only) must take it, and the completed
        // is dropped. They pair by offset.
        var begin = new FileEvent { Name = "file_read", IsRead = true, Offset = 8_192, Size = 0, TimeUs = 1_000 };

        var completed = new FileEvent { Name = "file_read_completed", IsRead = true, Offset = 8_192, Size = 4 * 8_192, TimeUs = 1_000 };

        var result = IntervalCollapser.Collapse([begin, completed]);

        var kept = Assert.IsType<FileEvent>(Assert.Single(result));

        Assert.Equal("file_read", kept.Name);
        Assert.Equal(4 * 8_192, kept.Size);
    }

    [Fact]
    public void Lock_Release_Is_Folded_Into_Its_Acquire_With_The_Elapsed_Hold()
    {
        // Locks carry no measured duration, so the fold gives the acquire the elapsed hold (release time less acquire
        // time) and drops the release. Paired by resource key even though the release was captured first.
        var release = Lock("lock_released", resourceKey: 900, timeUs: 5_000);

        var acquire = Lock("lock_acquired", resourceKey: 900, timeUs: 2_000);

        var result = IntervalCollapser.Collapse([release, acquire]);

        var kept = Assert.IsType<LockEvent>(Assert.Single(result));

        Assert.Equal("Lock", kept.Name);
        Assert.Equal(3_000, kept.DurationUs);
    }

    [Fact]
    public void Repeated_Lock_Holds_On_One_Resource_Pair_In_Time_Order_Regardless_Of_Capture_Order()
    {
        // Two acquire/release cycles on the SAME resource, captured fully out of order (both releases ahead of both
        // acquires). The fold buckets acquires and releases by key separately, sorts each by time and zips positionally,
        // so hold 1 = [1000,1500] and hold 2 = [3000,3800] — never a cross-paired [1000,3800].
        var release1 = Lock("lock_released", resourceKey: 7, timeUs: 1_500);

        var release2 = Lock("lock_released", resourceKey: 7, timeUs: 3_800);

        var acquire1 = Lock("lock_acquired", resourceKey: 7, timeUs: 1_000);

        var acquire2 = Lock("lock_acquired", resourceKey: 7, timeUs: 3_000);

        var result = IntervalCollapser.Collapse([release2, release1, acquire2, acquire1]);

        var holds = result.OfType<LockEvent>().OrderBy(l => l.TimeUs).ToList();

        Assert.Equal(2, holds.Count);
        Assert.All(holds, h => Assert.Equal("Lock", h.Name));
        Assert.Equal(500, holds[0].DurationUs); // 1000 -> 1500
        Assert.Equal(800, holds[1].DurationUs); // 3000 -> 3800
    }

    [Fact]
    public void An_Acquire_With_No_Release_Is_Left_Unpaired_As_An_Open_Hold()
    {
        // The other lock in the batch has both ends; the lone acquire must survive as an open (unfolded) acquire, not
        // steal the unrelated release.
        var acquire = Lock("lock_acquired", resourceKey: 10, timeUs: 1_000);

        var pairedAcquire = Lock("lock_acquired", resourceKey: 20, timeUs: 2_000);

        var pairedRelease = Lock("lock_released", resourceKey: 20, timeUs: 2_500);

        var result = IntervalCollapser.Collapse([pairedRelease, acquire, pairedAcquire]).OfType<LockEvent>().ToList();

        var open = Assert.Single(result, l => l.Resource.Key == 10);

        Assert.Equal("lock_acquired", open.Name);
        Assert.Equal(0, open.DurationUs);

        var folded = Assert.Single(result, l => l.Resource.Key == 20);

        Assert.Equal("Lock", folded.Name);
    }

    [Fact]
    public void Locks_On_Different_Resources_Are_Not_Paired()
    {
        var acquire = Lock("lock_acquired", resourceKey: 1, timeUs: 1_000);

        var release = Lock("lock_released", resourceKey: 2, timeUs: 2_000);

        var result = IntervalCollapser.Collapse([acquire, release]);

        Assert.Equal(2, result.Count);
    }

    private static LockEvent Lock(string name, ulong resourceKey, long timeUs) => new()
    {
        Name = name,
        Resource = new LockResource { Key = resourceKey },
        TimeUs = timeUs,
    };

    [Fact]
    public void The_Folded_End_Is_Owned_By_The_Begin_That_Consumed_It()
    {
        // The End leaves the stream, but it carries its own call stack (the release path) and that work belongs to the
        // Begin that survived. Anything scoping by the surviving events — the crop's call-stack keep set — reaches it
        // through here; without it the End's frames are pruned and the tree loses every release/completion path.
        var acquire = Latch("latch_acquired", latchAddress: 500, timeUs: 1_000, durationUs: 0);

        var release = Latch("latch_released", latchAddress: 500, timeUs: 1_100, durationUs: 75);

        var result = IntervalCollapser.Collapse([acquire, release]);

        var kept = Assert.IsType<LatchEvent>(Assert.Single(result));

        Assert.Same(release, kept.FoldedFrom);
    }

    [Fact]
    public void An_Unpaired_Begin_Owns_Nothing()
    {
        var acquire = Latch("latch_acquired", latchAddress: 500, timeUs: 1_000, durationUs: 0);

        var result = IntervalCollapser.Collapse([acquire]);

        Assert.Null(Assert.IsType<LatchEvent>(Assert.Single(result)).FoldedFrom);
    }

    [Fact]
    public void Concurrent_Waits_On_One_Resource_Pair_Per_Task()
    {
        // Two parallel workers wait on the same resource with overlapping intervals. Pairing per resource alone would
        // zip the first begin with the first end regardless of owner, swapping the measured durations between them.
        var beginA = Wait(task: 1, resource: 900, isEnd: false, timeUs: 1_000, durationUs: 0);

        var beginB = Wait(task: 2, resource: 900, isEnd: false, timeUs: 1_100, durationUs: 0);

        var endB = Wait(task: 2, resource: 900, isEnd: true, timeUs: 1_200, durationUs: 100);

        var endA = Wait(task: 1, resource: 900, isEnd: true, timeUs: 1_400, durationUs: 400);

        var result = IntervalCollapser.Collapse([beginA, beginB, endB, endA]);

        Assert.Equal(400, Assert.Single(result.OfType<WaitEvent>(), w => w.TaskAddress == 1).DurationUs);
        Assert.Equal(100, Assert.Single(result.OfType<WaitEvent>(), w => w.TaskAddress == 2).DurationUs);
    }

    [Fact]
    public void A_Wait_End_With_No_Begin_Starts_At_Its_End_Time_Less_Its_Duration()
    {
        // Full Trace captures only the end of some waits. The end is stamped when the wait finished (t=2s) and carries the whole
        // duration (1s), so the wait occupies [1s, 2s], not [2s, 3s].
        var end = Wait(task: 1, resource: 900, isEnd: true, timeUs: 2_000_000, durationUs: 1_000_000);

        var result = IntervalCollapser.Collapse([end]);

        var wait = Assert.IsType<WaitEvent>(Assert.Single(result));

        Assert.Equal(1_000_000, wait.TimeUs);
        Assert.Equal(1_000_000, wait.DurationUs);
    }

    [Fact]
    public void A_Paired_Wait_Keeps_The_Begin_Time()
    {
        var begin = Wait(task: 1, resource: 900, isEnd: false, timeUs: 1_000_000, durationUs: 0);

        var end = Wait(task: 1, resource: 900, isEnd: true, timeUs: 2_000_000, durationUs: 1_000_000);

        var result = IntervalCollapser.Collapse([begin, end]);

        var wait = Assert.IsType<WaitEvent>(Assert.Single(result));

        Assert.Equal(1_000_000, wait.TimeUs);
        Assert.Equal(1_000_000, wait.DurationUs);
    }

    [Fact]
    public void Only_The_Surplus_Wait_End_Is_Moved_When_Ends_Outnumber_Begins()
    {
        var begin = Wait(task: 1, resource: 900, isEnd: false, timeUs: 1_000, durationUs: 0);

        var pairedEnd = Wait(task: 1, resource: 900, isEnd: true, timeUs: 1_500, durationUs: 500);

        var surplusEnd = Wait(task: 1, resource: 900, isEnd: true, timeUs: 5_000, durationUs: 2_000);

        var result = IntervalCollapser.Collapse([begin, pairedEnd, surplusEnd]);

        var waits = result.OfType<WaitEvent>().OrderBy(w => w.TimeUs).ToList();

        Assert.Equal(2, waits.Count);
        Assert.Equal(1_000, waits[0].TimeUs);
        Assert.Equal(500, waits[0].DurationUs);
        Assert.Equal(3_000, waits[1].TimeUs);
        Assert.Equal(2_000, waits[1].DurationUs);
    }

    [Fact]
    public void A_Wait_End_Without_A_Resource_Is_Also_Moved_To_Its_Start()
    {
        var end = new WaitEvent { Name = "Wait", IsEnd = true, TimeUs = 10_000, DurationUs = 4_000 };

        var result = IntervalCollapser.Collapse([end]);

        Assert.Equal(6_000, Assert.Single(result).TimeUs);
    }

    [Fact]
    public void Concurrent_Shared_Holds_On_One_Latch_Pair_Per_Task()
    {
        // Shared-mode latches are held by several tasks at once on one address, so acquire/release pair per owning
        // task — per address alone the overlapping holds cross-pair.
        var acquireA = TaskLatch("latch_acquired", task: 1, latchAddress: 500, timeUs: 1_000, durationUs: 0);

        var acquireB = TaskLatch("latch_acquired", task: 2, latchAddress: 500, timeUs: 1_100, durationUs: 0);

        var releaseB = TaskLatch("latch_released", task: 2, latchAddress: 500, timeUs: 1_200, durationUs: 100);

        var releaseA = TaskLatch("latch_released", task: 1, latchAddress: 500, timeUs: 1_400, durationUs: 400);

        var result = IntervalCollapser.Collapse([acquireA, acquireB, releaseB, releaseA]);

        Assert.Equal(400, Assert.Single(result.OfType<LatchEvent>(), l => l.TaskAddress == 1).DurationUs);
        Assert.Equal(100, Assert.Single(result.OfType<LatchEvent>(), l => l.TaskAddress == 2).DurationUs);
    }

    [Fact]
    public void File_Reads_On_Different_Files_At_The_Same_Offset_Pair_Per_File()
    {
        // The same offset exists in every database file, so a multi-file scan has concurrent reads at one offset. Each
        // begin must take its own file's completed size, not whichever completion sorts first.
        var beginFile1 = new FileEvent { Name = "file_read", IsRead = true, FileId = 1, Offset = 81_920, TimeUs = 1_000 };

        var beginFile3 = new FileEvent { Name = "file_read", IsRead = true, FileId = 3, Offset = 81_920, TimeUs = 1_100 };

        var completedFile3 = new FileEvent { Name = "file_read_completed", IsRead = true, FileId = 3, Offset = 81_920, Size = 8_192, TimeUs = 1_200 };

        var completedFile1 = new FileEvent { Name = "file_read_completed", IsRead = true, FileId = 1, Offset = 81_920, Size = 4 * 8_192, TimeUs = 1_400 };

        var result = IntervalCollapser.Collapse([beginFile1, beginFile3, completedFile3, completedFile1]);

        Assert.Equal(4 * 8_192, Assert.Single(result.OfType<FileEvent>(), f => f.FileId == 1).Size);
        Assert.Equal(8_192, Assert.Single(result.OfType<FileEvent>(), f => f.FileId == 3).Size);
    }

    [Fact]
    public void A_Write_Completion_Does_Not_Close_A_Read_At_The_Same_Offset()
    {
        // Only file_write_completed is captured (no write begin), so every write completion is an orphan end — it must
        // not steal a read begin's slot at the same offset.
        var readBegin = new FileEvent { Name = "file_read", IsRead = true, FileId = 1, Offset = 81_920, TimeUs = 1_000 };

        var writeCompleted = new FileEvent { Name = "file_write_completed", IsRead = false, FileId = 1, Offset = 81_920, Size = 8_192, TimeUs = 1_100 };

        var result = IntervalCollapser.Collapse([readBegin, writeCompleted]);

        Assert.Equal(2, result.Count);
        Assert.Equal(0, Assert.Single(result.OfType<FileEvent>(), f => f.IsRead).Size);
    }

    private static WaitEvent Wait(ulong task, ulong resource, bool isEnd, long timeUs, long durationUs) => new()
    {
        Name = "Wait",
        TaskAddress = task,
        WaitResource = resource,
        IsEnd = isEnd,
        TimeUs = timeUs,
        DurationUs = durationUs,
    };

    private static LatchEvent TaskLatch(string name, ulong task, ulong latchAddress, long timeUs, long durationUs)
    {
        var latch = Latch(name, latchAddress, timeUs, durationUs);

        latch.TaskAddress = task;

        return latch;
    }

    private static LatchEvent Latch(string name, ulong latchAddress, long timeUs, long durationUs) => new()
    {
        Name = name,
        LatchClass = LatchClass.BUF,
        LatchMode = LatchMode.SH,
        LatchAddress = latchAddress,
        PageAddress = new PageAddress(1, 100),
        TimeUs = timeUs,
        DurationUs = durationUs,
    };
}
