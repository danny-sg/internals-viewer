using InternalsViewer.UI.App.Helpers;

namespace InternalsViewer.UI.App.Tests.Helpers;

[Trait("Category", "Unit")]
[Trait("Area", "Helpers")]
public class ShutdownCancellationTests
{
    [Fact]
    public async Task Idle_Work_Is_Not_Cancelled_And_Nothing_Is_Waited_For()
    {
        var idle = new FakeWork(isBusy: false);

        Assert.False(ShutdownCancellation.HasWork([idle]));
        Assert.True(await ShutdownCancellation.CancelAndWaitAsync([idle], TimeSpan.FromSeconds(30)));
        Assert.Equal(0, idle.Cancels);
    }

    [Fact]
    public async Task Busy_Work_Is_Cancelled_And_The_Wait_Ends_When_Its_Cleanup_Finishes()
    {
        var busy = new FakeWork(isBusy: true);
        var idle = new FakeWork(isBusy: false);

        Assert.True(ShutdownCancellation.HasWork([idle, busy]));

        var wait = ShutdownCancellation.CancelAndWaitAsync([idle, busy], TimeSpan.FromSeconds(30));

        Assert.Equal(1, busy.Cancels);
        Assert.Equal(0, idle.Cancels);
        Assert.False(wait.IsCompleted);

        busy.Finish();

        Assert.True(await wait);
    }

    [Fact]
    public async Task Cleanup_That_Never_Finishes_Is_Given_Up_On_After_The_Timeout()
    {
        var stuck = new FakeWork(isBusy: true);

        Assert.False(await ShutdownCancellation.CancelAndWaitAsync([stuck], TimeSpan.FromMilliseconds(50)));
        Assert.Equal(1, stuck.Cancels);
    }

    [Fact]
    public async Task Cleanup_That_Throws_Does_Not_Stop_The_Close()
    {
        var throwing = new FakeWork(isBusy: true);

        var wait = ShutdownCancellation.CancelAndWaitAsync([throwing], TimeSpan.FromSeconds(30));

        throwing.Fail();

        Assert.True(await wait);
    }

    [Fact]
    public async Task A_Tab_Closed_While_Busy_Is_Cancelled_And_The_Close_Still_Waits_For_Its_Cleanup()
    {
        var closed = new ClosedWork();
        var tab = new FakeWork(isBusy: true);

        closed.Close(tab);

        Assert.Equal(1, tab.Cancels);
        Assert.True(ShutdownCancellation.HasWork([], closed.Unfinished));

        var wait = ShutdownCancellation.CancelAndWaitAsync([], TimeSpan.FromSeconds(30), closed.Unfinished);

        Assert.False(wait.IsCompleted);

        tab.Finish();

        Assert.True(await wait);
        Assert.Empty(closed.Unfinished);
        Assert.False(ShutdownCancellation.HasWork([], closed.Unfinished));
    }

    [Fact]
    public void A_Tab_Closed_While_Idle_Is_Not_Cancelled()
    {
        var closed = new ClosedWork();
        var tab = new FakeWork(isBusy: false);

        closed.Close(tab);

        Assert.Equal(0, tab.Cancels);
        Assert.Empty(closed.Unfinished);
    }

    [Fact]
    public async Task A_Closed_Tab_Cleanup_That_Never_Finishes_Is_Given_Up_On_After_The_Timeout()
    {
        var closed = new ClosedWork();

        closed.Close(new FakeWork(isBusy: true));

        Assert.False(await ShutdownCancellation.CancelAndWaitAsync([], TimeSpan.FromMilliseconds(50), closed.Unfinished));
    }

    [Fact]
    public void The_Wait_Covers_The_Recorder_Stop_Timeout_Plus_A_Margin()
        => Assert.True(ShutdownCancellation.CleanupTimeout > TimeSpan.FromSeconds(30));

    private sealed class FakeWork(bool isBusy) : ICancellableWork
    {
        private readonly TaskCompletionSource _cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Cancels { get; private set; }

        public bool IsBusy => isBusy;

        public Task CancelAsync()
        {
            Cancels++;

            return _cleanup.Task;
        }

        public void Finish() => _cleanup.SetResult();

        public void Fail() => _cleanup.SetException(new InvalidOperationException("cleanup failed"));
    }
}
