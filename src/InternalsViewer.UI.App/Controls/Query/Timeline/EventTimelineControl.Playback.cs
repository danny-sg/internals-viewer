using System.Diagnostics;
using InternalsViewer.Query.Events;
using InternalsViewer.Query.Events.Latches;
using InternalsViewer.Query.Helpers;
using InternalsViewer.UI.App.Services.Query;

namespace InternalsViewer.UI.App.Controls.Query.Timeline;

public sealed partial class EventTimelineControl
{
    private double _playheadTime;

    private double _playEndTime;

    private double _playRange;

    private double _playSpeed = 1;

    private bool _isPlaying;

    /// <summary>
    /// Raised when the playhead moves, with its position in microseconds
    /// </summary>
    public event Action<long>? PlayheadTimeChanged;

    public event Action<bool>? PlayStateChanged;

    public bool IsPlaying => _isPlaying;

    public double PlaySpeed
    {
        get => _playSpeed;
        set
        {
            _transport.SetSpeed(value);

            OnPlaySpeedChanged(value);
        }
    }

    private long LastPlayTick { get; set; }

    private bool IsCurrentEventAtPlayhead => _currentEvent >= 0 && _eventStarts[_currentEvent] == _playheadTime;

    public void MovePlayheadTo(long timeUs)
    {
        if (_definition.Events.Count == 0 || ToUs(_playheadTime) == timeUs)
        {
            return;
        }

        _playheadTime = Math.Clamp(timeUs / 1000.0, _minTime, _maxTime);

        SyncHandlesToPlayhead();

        FirePlayhead();

        EnsurePlayheadVisible();

        _skCanvas.Invalidate();
    }

    public void TogglePlay()
    {
        if (_isPlaying)
        {
            StopPlay();
        }
        else
        {
            StartPlay();
        }
    }

    public void Step(bool forward) => StepToAdjacentEvent(forward);

    private void OnPlayPauseRequested() => TogglePlay();

    private void OnStepRequested(bool forward) => Step(forward);

    private void OnPlaySpeedChanged(double speed) => _playSpeed = speed;

    private void OnThreadsToggled(bool showThreads)
    {
        _showThreads = showThreads;
        _skCanvas.Invalidate();
    }

    private void OnAudioToggled(bool enabled) => IsAudioEnabled = enabled;

    private void StepToAdjacentEvent(bool forward)
    {
        if (_eventStarts.Length == 0)
        {
            return;
        }

        var (lo, hi) = ActiveRange;

        var from = IsCurrentEventAtPlayhead
            ? _currentEvent
            : forward
                ? SortedSearch.FirstAfter(_eventStarts, _playheadTime) - 1
                : SortedSearch.FirstAtOrAfter(_eventStarts, _playheadTime);

        var target = forward
            ? Math.Max(from + 1, SortedSearch.FirstAtOrAfter(_eventStarts, lo))
            : Math.Min(from - 1, SortedSearch.FirstAfter(_eventStarts, hi) - 1);

        if (target < 0 || target >= _eventStarts.Length || _eventStarts[target] < lo || _eventStarts[target] > hi)
        {
            return;
        }

        SetCurrentEvent(target);

        _playheadTime = _eventStarts[target];

        SyncHandlesToPlayhead();

        FirePlayhead();

        EventSelected?.Invoke(_eventsByTime[target]);

        EnsurePlayheadVisible();

        _skCanvas.Invalidate();
    }

    private void UpdateCurrentEvent()
    {
        if (IsCurrentEventAtPlayhead)
        {
            return;
        }

        SetCurrentEvent(SortedSearch.FirstAfter(_eventStarts, _playheadTime) - 1);
    }

    private void SetCurrentEvent(int index) => _currentEvent = index;

    private void StartPlay()
    {
        if (_definition.Events.Count == 0)
        {
            return;
        }

        var (rangeStart, rangeEnd) = ActiveRange;

        _playEndTime = rangeEnd;

        _playRange = Math.Max(rangeEnd - rangeStart, 1e-6);

        if (_playheadTime < rangeStart || _playheadTime >= rangeEnd)
        {
            _playheadTime = rangeStart;
        }

        _isPlaying = true;

        SyncHandlesToPlayhead();
        FirePlayhead();

        _transport.SetPlaying(isPlaying: true);

        PlayStateChanged?.Invoke(true);

        LastPlayTick = Stopwatch.GetTimestamp();

        _playTimer.Start();

        _skCanvas.Invalidate();
    }

    private void StopPlay()
    {
        _playTimer.Stop();

        _isPlaying = false;

        _transport.SetPlaying(isPlaying: false);

        PlayStateChanged?.Invoke(false);
    }

    private void OnPlayTimerTick(object? sender, object e)
    {
        var now = Stopwatch.GetTimestamp();

        var elapsed = Stopwatch.GetElapsedTime(LastPlayTick, now);

        LastPlayTick = now;

        _playheadTime += PlaybackStepHelper.GetStep(_playRange, BasePlayDurationMs, elapsed, _playSpeed);

        if (_playheadTime >= _playEndTime)
        {
            _playheadTime = _playEndTime;

            SyncHandlesToPlayhead();
            FirePlayhead();

            _skCanvas.Invalidate();

            StopPlay();

            return;
        }

        SyncHandlesToPlayhead();

        FirePlayhead();

        _skCanvas.Invalidate();
    }

    /// <summary>
    /// Emits the in-scope time window (microseconds)
    /// </summary>
    private void EmitScope()
    {
        long fromUs, toUs;

        if (SelectionActive)
        {
            fromUs = ToUs(Math.Min(_startTime, _endTime));
            toUs = ToUs(Math.Max(_startTime, _endTime));
        }
        else
        {
            fromUs = ToUs(_minTime);
            toUs = ToUs(_playheadTime);
        }

        // Smooth play ticks many times per pixel; only notify when the scope actually changes.
        if (fromUs == _scopeFromUs && toUs == _scopeToUs)
        {
            return;
        }

        _scopeFromUs = fromUs;
        _scopeToUs = toUs;
        ScopeChanged?.Invoke(fromUs, toUs);
    }

    private void FirePlayhead()
    {
        // Emit the scope first so a consumer reacting to the playhead sees the current window
        EmitScope();

        UpdateCurrentEvent();

        var playheadUs = ToUs(_playheadTime);

        if (playheadUs != _playheadUs)
        {
            var previousUs = _playheadUs;
            _playheadUs = playheadUs;
            PlayheadTimeChanged?.Invoke(playheadUs);

            if (IsAudioEnabled)
            {
                PlayAudioForCurrentPosition(previousUs, playheadUs);
            }
        }

        RulerChanged?.Invoke();
    }

    private void PlayAudioForCurrentPosition(long fromUs, long toUs)
    {
        var lo = Math.Min(fromUs, toUs);
        var hi = Math.Max(fromUs, toUs);

        SweepEvents(_readEventsByTime, 
                    lo, 
                    hi,
                    io => _audioPlayer.PlayPlink(TimelineAudioPlayer.FrequencyForObject(io.ObjectId)));

        if (_bands.IndexOf(typeof(LatchEvent)) >= 0)
        {
            SweepEvents(_latchEventsByTime,
                        lo,
                        hi,
                        latch => _audioPlayer.PlayLatchTick(TimelineAudioPlayer.FrequencyForObject(latch.ObjectId)));
        }

        SweepEvents(_fileReadEventsByTime, lo, hi, _ => _audioPlayer.PlayFileRumble());
    }

    private static void SweepEvents<T>(T[] eventsByTime, long lo, long hi, Action<T> play) where T : EngineEvent
    {
        if (eventsByTime.Length == 0)
        {
            return;
        }

        // Binary search for the first event with TimeUs > lo.
        var left = 0;
        var right = eventsByTime.Length - 1;

        while (left < right)
        {
            var mid = (left + right) >> 1;

            if (eventsByTime[mid].TimeUs <= lo)
            {
                left = mid + 1;
            }
            else
            {
                right = mid;
            }
        }

        if (eventsByTime[left].TimeUs <= lo)
        {
            return;
        }

        for (var i = left; i < eventsByTime.Length; i++)
        {
            var ev = eventsByTime[i];

            if (ev.TimeUs > hi)
            {
                break;
            }

            play(ev);
        }
    }
}
