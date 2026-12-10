namespace InternalsViewer.Query.FullTrace.Tree.Templates;

public sealed record TraceTreeTemplateFields(HashSet<string> Shown, HashSet<string> Hidden)
{
    public static TraceTreeTemplateFields Empty { get; } = new([], []);
}
