using InternalsViewer.Query.FullTrace.Calls.Tree;

namespace InternalsViewer.UI.App.Controls.Query.Trace.Timeline;

public readonly record struct TraceIndicatorTarget(CallTreeNode Node, int CallIndex, string? Label);
