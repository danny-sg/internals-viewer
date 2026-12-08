namespace InternalsViewer.Query.FullTrace.LayoutInference.Known;

internal sealed record PlanNode(int NodeId, string Source, Dictionary<string, string> Attributes);
