namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record TemplateArgumentFinding(string Source,
                                               string Owner,
                                               int Index,
                                               string Template,
                                               int ArgumentCount,
                                               int Position,
                                               IReadOnlyDictionary<string, long> Values)
{
    public bool IsShared => Values.Values.Distinct().Count() < Values.Count;

    public IEnumerable<(long Value, string Label)> GetNames()
        => Values.GroupBy(v => v.Value).Where(g => g.Count() == 1).Select(g => (g.Key, g.First().Key));
}
