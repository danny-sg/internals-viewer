using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Mcp.Models.Context.Queries;
using InternalsViewer.Mcp.Models.Context.Queries.Enums;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Calls.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Enums;
using InternalsViewer.Query.FullTrace.Timeline.Tracks;
using InternalsViewer.Query.FullTrace.Timeline.Tracks.Enums;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using InternalsViewer.UI.App.Services.Query.Trace;
using InternalsViewer.UI.App.Controls.Query.Trace.Timeline;
using InternalsViewer.UI.App.Controls.Query.Trace.Timeline.Enums;
using InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;

namespace InternalsViewer.UI.App.Views.Query.Trace.Timeline;

public sealed partial class QueryTraceTimelineTabView : ITraceTimelineController
{
    private const string PaneGroup = "Pane";

    private const string ScaleOptionGroup = "Scale";

    private const string MemoryOptionGroup = "Flame Chart Memory";

    private const string RegionGroup = "Highlight Regions";

    private const string HighlightPrefix = "highlight-";

    private const int MaximumSteps = 100;

    private static readonly TimelineOption[] TimelineOptions =
    [
        new("pane-operators",
            "Operators",
            PaneGroup,
            v => v.TraceTimeline.ShowOperators,
            (v, b) => v.SetPane(b, () => v.TraceTimeline.ShowOperators = b)),
        new("pane-memory",
            "Memory",
            PaneGroup,
            v => v.TraceTimeline.ShowMemoryHistory,
            (v, b) => v.SetPane(b, () => v.TraceTimeline.ShowMemoryHistory = b)),
        new("pane-calls",
            "Calls",
            PaneGroup,
            v => v.TraceTimeline.ShowFlameChart,
            (v, b) => v.SetPane(b, () => v.TraceTimeline.ShowFlameChart = b)),
        new("playing", "Playing", "Playback", v => v.TraceTimeline.IsPlaying, (v, b) => v.SetPlaying(b)),
        new("scale-position",
            "Position",
            ScaleOptionGroup,
            v => v.TraceTimeline.Axis == TraceTimelineAxis.Position,
            (v, _) => v.TraceTimeline.Axis = TraceTimelineAxis.Position,
            IsChoice: true),
        new("scale-instructions",
            "Instructions",
            ScaleOptionGroup,
            v => v.TraceTimeline.Axis == TraceTimelineAxis.Instructions,
            (v, _) => v.TraceTimeline.Axis = TraceTimelineAxis.Instructions,
            IsChoice: true),
        new("memory-none",
            "None",
            MemoryOptionGroup,
            v => !v.TraceTimeline.ShowMemory,
            (v, _) => v.TraceTimeline.SetMemory(null),
            IsChoice: true),
        new("memory-in-use",
            "In Use",
            MemoryOptionGroup,
            v => v.TraceTimeline.ShowMemory && v.TraceTimeline.MemoryMode == TraceTimelineMemoryMode.InUse,
            (v, _) => v.TraceTimeline.SetMemory(TraceTimelineMemoryMode.InUse),
            IsChoice: true),
        new("memory-allocated",
            "Allocated",
            MemoryOptionGroup,
            v => v.TraceTimeline.ShowMemory && v.TraceTimeline.MemoryMode == TraceTimelineMemoryMode.Allocated,
            (v, _) => v.TraceTimeline.SetMemory(TraceTimelineMemoryMode.Allocated),
            IsChoice: true),
        new("memory-writes",
            "Writes",
            "Memory History",
            v => v.TraceTimeline.ShowMemoryWrites,
            (v, b) => v.TraceTimeline.ShowMemoryWrites = b),
        new("memory-reads",
            "Reads",
            "Memory History",
            v => v.TraceTimeline.ShowMemoryReads,
            (v, b) => v.TraceTimeline.ShowMemoryReads = b),
        new("memory-size-to-fit",
            "Size to Fit",
            "Memory History",
            v => v.TraceTimeline.MemorySizeToFit,
            (v, b) => v.TraceTimeline.MemorySizeToFit = b),
        new("call-highlight-hover",
            "Call Highlight Hover",
            "Memory History",
            v => v.TraceTimeline.HighlightMemoryWriters,
            (v, b) => v.TraceTimeline.HighlightMemoryWriters = b),
        new("latching",
            "Latching",
            "Memory History",
            v => v.TraceTimeline.ShowBufferLatches,
            (v, b) => v.TraceTimeline.ShowBufferLatches = b),
        new("buffers", "BUF", "Memory History", v => v.TraceTimeline.ShowBuffers, (v, b) => v.TraceTimeline.ShowBuffers = b),
        new("call-stack", "Call Stack", "View", v => v.Tab?.IsCallStackVisible == true, (v, b) => v.Tab?.IsCallStackVisible = b),
        new("auto-zoom", "Auto-Zoom", "View", v => v.TraceTimeline.AutoZoom, (v, b) => v.TraceTimeline.AutoZoom = b),
        new("category-filter",
            "Category Filter",
            "View",
            v => v.CategoryFilter.IsPanelVisible,
            (v, b) => v.CategoryFilter.SetPanelVisible(b)),
        .. TraceTimelineControl.HighlightRegionLabels.Select(label => new TimelineOption(
            HighlightPrefix + label.ToLowerInvariant().Replace(' ', '-'),
            label,
            RegionGroup,
            v => v.TraceTimeline.IsHighlightRegionVisible(label),
            (v, b) => v.TraceTimeline.SetHighlightRegionVisible(label, b)))
    ];

    public McpTraceTimeline GetState()
    {
        var hidden = Settings.TraceTimelineHiddenTickTrackSet;

        return new McpTraceTimeline
        {
            Axis = TraceTimeline.Axis.ToString(),
            IsPlaying = TraceTimeline.IsPlaying,
            SearchText = string.IsNullOrEmpty(TraceTimeline.SearchText) ? null : TraceTimeline.SearchText,
            SearchMatches = TraceTimeline.SearchMatchCount,
            SelectedNode = TraceTimeline.GetSelectedCall()?.Node,
            SelectedCallIndex = TraceTimeline.GetSelectedCall()?.CallIndex ?? -1,
            PinnedPositions = TraceTimeline.PinnedPositionCount,
            Indicator = TraceTimeline.Indicator is { } indicator ? GetIndicator(indicator, TraceTimeline.IndicatorStep) : null,
            Options = [.. TimelineOptions.Select(o => new McpOption(o.Key, o.Label, o.Group, o.Get(this), IsChoice: o.IsChoice))],
            Tracks =
            [
                .. (TraceTimeline.TickTracks ?? []).Select(t => GetTrack(t, hidden))
            ]
        };
    }

    public void SetOption(string key, bool enabled)
    {
        var option = TimelineOptions.FirstOrDefault(o => string.Equals(o.Key, key, StringComparison.OrdinalIgnoreCase))
                     ?? throw new InvalidOperationException($"No Trace Timeline option '{key}'.");

        if (option.IsChoice && !enabled)
        {
            throw new InvalidOperationException($"{option.Label} is one of a choice and cannot be turned off.");
        }

        option.Set(this, enabled);
    }

    public void SetTrackVisible(string name, bool isVisible)
    {
        var track = (TraceTimeline.TickTracks ?? []).FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException($"No track '{name}'.");

        OnTickTrackVisibilityChanged(track.Name, isVisible);
    }

    public void Step(McpStepMode mode, string? track, bool forward, int count)
    {
        var stepMode = mode switch
        {
            McpStepMode.SameCall => PlayheadStepMode.SameCall,
            McpStepMode.Track => PlayheadStepMode.Track,
            _ => PlayheadStepMode.Call
        };

        if (stepMode == PlayheadStepMode.SameCall && TraceTimeline.GetSelectedCall() is null)
        {
            throw new InvalidOperationException("No call is selected.");
        }

        if (stepMode == PlayheadStepMode.Track && TraceTimeline.GetStepTrack(track) is null)
        {
            throw new InvalidOperationException($"The {track} track is hidden or has no ticks.");
        }

        for (var index = 0; index < Math.Clamp(count, 1, MaximumSteps); index++)
        {
            TraceTimeline.StepPlayhead(forward, stepMode, track);
        }
    }

    public void Search(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            SetSearchVisible(false);

            return;
        }

        SetSearchVisible(true);

        SearchBar.Text = text;

        TraceTimeline.SearchText = text;
    }

    public void StepSearch(bool forward, int count)
    {
        if (string.IsNullOrEmpty(TraceTimeline.SearchText) || !TraceTimeline.HasSearchMatches)
        {
            throw new InvalidOperationException("There are no search matches.");
        }

        for (var index = 0; index < Math.Clamp(count, 1, MaximumSteps); index++)
        {
            TraceTimeline.StepSearch(forward);
        }
    }

    public void SelectCall(CallTreeNode node, int callIndex, bool zoom)
    {
        if (!TraceTimeline.SelectCall(node, callIndex, zoom))
        {
            throw new InvalidOperationException("That call is not visible in the Trace Timeline.");
        }
    }

    public void Zoom(bool toSelection)
    {
        if (!toSelection)
        {
            TraceTimeline.ZoomToFit();

            return;
        }

        var call = TraceTimeline.GetSelectedCall() ?? throw new InvalidOperationException("No call is selected.");

        TraceTimeline.ZoomToCall(call.Node, call.CallIndex);
    }

    public void PinPositions(TracePoint[] points) => TraceTimeline.PinPositions(points);

    public void SetScope(TracePosition? from, TracePosition? to) => TraceTimeline.SetTrim(from, to);

    public Guid ShowIndicator(McpIndicatorRequest request)
    {
        var indicator = new TraceIndicator(Guid.NewGuid(), [.. request.Steps.Select(GetStep)]);

        TraceTimeline.ShowIndicator(indicator);

        return indicator.Id;
    }

    public async Task<McpIndicatorResult?> WaitForIndicatorAsync(Guid id, TimeSpan timeout)
    {
        var closed = TraceTimeline.GetIndicatorClose(id) ?? throw new InvalidOperationException($"No indicator {id}.");

        try
        {
            var result = await closed.WaitAsync(timeout);

            return new McpIndicatorResult(GetClose(result.Reason), result.Step, result.Steps);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    public bool ClearIndicator() => TraceTimeline.CloseIndicator(TraceIndicatorClose.Cleared);

    private static TraceIndicatorStep GetStep(McpIndicatorStep step)
        => new([.. step.Targets.Select(t => new TraceIndicatorTarget(t.Node, t.CallIndex, t.Label))],
               step.Comment,
               step.HasNext,
               step.Playhead);

    private static McpIndicator GetIndicator(TraceIndicator indicator, int step)
    {
        var shown = indicator.Steps[step];

        return new McpIndicator(indicator.Id, shown.Comment, shown.Targets.Length, shown.HasNext, step, indicator.Steps.Length);
    }

    private static McpIndicatorClose GetClose(TraceIndicatorClose close) => close switch
    {
        TraceIndicatorClose.Next => McpIndicatorClose.Next,
        TraceIndicatorClose.Stopped => McpIndicatorClose.Stopped,
        TraceIndicatorClose.Replaced => McpIndicatorClose.Replaced,
        TraceIndicatorClose.Cleared => McpIndicatorClose.Cleared,
        _ => McpIndicatorClose.Gone
    };

    private static McpTimelineTrack GetTrack(TraceTickTrack track, IReadOnlySet<string> hidden)
        => new(track.Name,
               track.IsCustom,
               !hidden.Contains(track.Name),
               track.Series.Count,
               track.Rules.FirstOrDefault(r => r.Module.Length > 0)?.Module ?? string.Empty,
               string.Join(", ", track.Rules.Select(GetFunctionText).Distinct()),
               [.. track.Rules.SelectMany(r => r.Conditions).Select(DescribeCondition)]);

    private static string GetFunctionText(TraceTrackRule rule)
        => rule.Source == TraceTickSourceType.Call ? rule.Function : rule.Source.GetDescription();

    private static string DescribeCondition(TraceCallCondition condition)
    {
        var subject = condition.Target switch
        {
            TraceConditionTarget.Argument => $"arg {condition.Argument?.Index}",
            TraceConditionTarget.Return => "return",
            _ => condition.Target.ToString()
        };

        return $"{subject} {condition.Operator} {condition.Value}";
    }

    private void SetPane(bool isVisible, Action set)
    {
        var visible = new[] { TraceTimeline.ShowOperators, TraceTimeline.ShowMemoryHistory, TraceTimeline.ShowFlameChart }.Count(v => v);

        if (!isVisible && visible <= 1)
        {
            throw new InvalidOperationException("At least one pane must stay visible.");
        }

        set();
    }

    private void SetPlaying(bool isPlaying)
    {
        if (TraceTimeline.IsPlaying != isPlaying)
        {
            TraceTimeline.TogglePlay();
        }
    }

    private sealed record TimelineOption(string Key,
                                         string Label,
                                         string Group,
                                         Func<QueryTraceTimelineTabView, bool> Get,
                                         Action<QueryTraceTimelineTabView, bool> Set,
                                         bool IsChoice = false);
}
