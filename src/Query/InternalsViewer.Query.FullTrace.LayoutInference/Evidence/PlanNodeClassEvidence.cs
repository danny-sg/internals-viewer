namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class PlanNodeClassEvidence(string className)
{
    public string ClassName { get; } = className;

    public List<PlanNodeInstance> Instances { get; } = [];

    public HashSet<FieldAccess> Reads { get; } = [];

    public HashSet<FieldAccess> Writes { get; } = [];
}
