namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ParameterFinding(string Source,
                                        string Owner,
                                        int Index,
                                        string Handler,
                                        ExpressionParameter Parameter,
                                        IReadOnlyDictionary<string, long> Values,
                                        IReadOnlyDictionary<string, string>? Functions)
{
    public bool IsDistinct => Values.Values.Distinct().Count() == Values.Count;
}
