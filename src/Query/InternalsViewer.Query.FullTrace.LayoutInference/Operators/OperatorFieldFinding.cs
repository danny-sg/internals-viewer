namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal sealed record OperatorFieldFinding(string Source,
                                            string ClassName,
                                            int Offset,
                                            int Length,
                                            IReadOnlyDictionary<string, long> Values)
{
    public bool IsShared => Values.Values.Distinct().Count() < Values.Count;

    public IEnumerable<(long Value, string Label)> GetNames()
        => Values.GroupBy(v => v.Value).Where(g => g.Count() == 1).Select(g => (g.Key, g.First().Key));
}
