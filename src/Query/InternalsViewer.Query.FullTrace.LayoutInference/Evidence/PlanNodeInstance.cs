using InternalsViewer.Query.FullTrace.LayoutInference.Known;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed record PlanNodeInstance(string Trace, PlanNode Node, byte[] Data, bool[] Known);
