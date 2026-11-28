using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace InternalsViewer.UI.App.Helpers;

/// <summary>
/// Work that has to be cancelled, and cleaned up after, before the app closes.
/// </summary>
public interface ICancellableWork
{
    /// <summary>
    /// True while a query, a trace recording or a trace load is running.
    /// </summary>
    bool IsBusy { get; }

    /// <summary>
    /// Starts the same cancel the Cancel button uses. The task completes when the cleanup has finished.
    /// </summary>
    Task CancelAsync();
}

public static class ShutdownCancellation
{
    /// <summary>
    /// How long closing the window waits for cancelled work to clean up. Cancelling a Full Trace recording stops
    /// the recorder (up to 30 seconds, see TimeTravelRecording.DisposeTimeout) and then drops the Extended Events
    /// session, so this allows that plus a margin. A recorder that is still stopping after this exits by itself
    /// when the app does.
    /// </summary>
    public static readonly TimeSpan CleanupTimeout = TimeSpan.FromSeconds(35);

    /// <summary>
    /// True if any work is busy, so the caller has to cancel the close and wait.
    /// </summary>
    public static bool HasWork(IEnumerable<ICancellableWork> work, IEnumerable<Task>? closed = null)
        => work.Any(w => w.IsBusy) || (closed?.Any(t => !t.IsCompleted) ?? false);

    /// <summary>
    /// Cancels every busy item and waits for all of them to finish cleaning up, but no longer than the timeout.
    /// Cleanups that closed tabs started earlier (see <see cref="ClosedWork"/>) are waited for as well.
    /// Returns false if the timeout ended the wait.
    /// </summary>
    public static async Task<bool> CancelAndWaitAsync(IEnumerable<ICancellableWork> work,
                                                      TimeSpan timeout,
                                                      IEnumerable<Task>? closed = null)
    {
        var cleanups = work.Where(w => w.IsBusy).Select(w => FinishAsync(w)).ToList();

        cleanups.AddRange((closed ?? []).Where(t => !t.IsCompleted));

        if (cleanups.Count == 0)
        {
            return true;
        }

        using var delay = new CancellationTokenSource();

        var all = Task.WhenAll(cleanups);

        var finished = await Task.WhenAny(all, Task.Delay(timeout, delay.Token));

        delay.Cancel();

        return finished == all;
    }

    internal static async Task FinishAsync(ICancellableWork work)
    {
        try
        {
            await work.CancelAsync();
        }
        catch (Exception)
        {
            // The close goes ahead whatever the cleanup does.
        }
    }
}

/// <summary>
/// Cleanups started by tabs that were closed while busy. The tab is gone, so the window can no longer find its work,
/// but the cleanup (recorder stop, Extended Events drop) may still be running when the app closes.
/// </summary>
public sealed class ClosedWork
{
    private readonly List<Task> _cleanups = [];

    /// <summary>
    /// Cancels the work if it is busy and remembers its cleanup. Call before the work is disposed.
    /// </summary>
    public void Close(ICancellableWork work)
    {
        _cleanups.RemoveAll(t => t.IsCompleted);

        if (work.IsBusy)
        {
            _cleanups.Add(ShutdownCancellation.FinishAsync(work));
        }
    }

    public IReadOnlyList<Task> Unfinished => [.. _cleanups.Where(t => !t.IsCompleted)];
}
