namespace InternalsViewer.Query.FullTrace.Iterators;

public static class IteratorText
{
    public static string? GetDetail(IteratorTarget? target)
        => target is { Operator.PlanNodeIdentifier: not null } ? $"{target.TypeName} › {target.Label}" : null;
}
