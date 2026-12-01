using System;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.UI.App.Controls.Query.Trace.Indicator.Enums;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Indicator;

public sealed record TraceIndicator<TTarget>(Guid Id, TraceIndicatorStep<TTarget>[] Steps);

public sealed record TraceIndicatorStep<TTarget>(TTarget[] Targets, string Comment, bool HasNext, TracePoint? Playhead = null);

public readonly record struct TraceIndicatorResult(TraceIndicatorClose Reason, int Step, int Steps);
