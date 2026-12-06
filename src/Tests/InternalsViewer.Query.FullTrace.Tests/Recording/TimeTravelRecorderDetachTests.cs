using InternalsViewer.Query.FullTrace.Recording;
using InternalsViewer.Query.Recording;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Query.FullTrace.Tests.Recording;

public class TimeTravelRecorderDetachTests
{
    [Fact]
    public void WaitForDetachAsync_Returns_At_Once_When_Nothing_Was_Detached()
    {
        var recorder = CreateRecorder();

        Assert.True(recorder.WaitForDetachAsync(CancellationToken.None).IsCompletedSuccessfully);
    }

    [Fact]
    public async Task WaitForDetachAsync_Waits_Until_SQL_Server_Is_Back()
    {
        var recorder = CreateRecorder();

        var recording = new FakeRecording();

        var detaching = recorder.DetachAsync(recording);

        var waiting = recorder.WaitForDetachAsync(CancellationToken.None);

        Assert.False(waiting.IsCompleted);

        recording.Restarted.SetResult();

        await waiting;

        await detaching;
    }

    [Fact]
    public async Task WaitForDetachAsync_Does_Not_Throw_When_The_Restart_Failed()
    {
        var recorder = CreateRecorder();

        var recording = new FakeRecording();

        var detaching = recorder.DetachAsync(recording);

        recording.Restarted.SetException(new DebuggerException("SQL Server could not be restarted"));

        await recorder.WaitForDetachAsync(CancellationToken.None);

        await Assert.ThrowsAsync<DebuggerException>(() => detaching);
    }

    [Fact]
    public async Task WaitForDetachAsync_Stops_Waiting_When_Cancelled()
    {
        var recorder = CreateRecorder();

        var recording = new FakeRecording();

        var detaching = recorder.DetachAsync(recording);

        using var cancellation = new CancellationTokenSource();

        var waiting = recorder.WaitForDetachAsync(cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);

        recording.Restarted.SetResult();

        await detaching;
    }

    [Fact]
    public async Task DetachAsync_Disposes_The_Recording_Once_SQL_Server_Is_Back()
    {
        var recorder = CreateRecorder();

        var recording = new FakeRecording();

        var detaching = recorder.DetachAsync(recording);

        Assert.False(recording.IsDisposed);

        recording.Restarted.SetResult();

        await detaching;

        Assert.True(recording.IsDisposed);
    }

    private static TimeTravelRecorder CreateRecorder()
        => new(new WinDbgSettings(string.Empty), NullLogger<TimeTravelRecorder>.Instance);

    private sealed record WinDbgSettings(string WinDbgPath) : IWinDbgSettings;

    private sealed class FakeRecording : ITimeTravelRecording
    {
        public TaskCompletionSource Restarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsDisposed { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<TimeTravelTraceFile> StopAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task DetachAsync(CancellationToken cancellationToken) => Restarted.Task;

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;

            return ValueTask.CompletedTask;
        }
    }
}
