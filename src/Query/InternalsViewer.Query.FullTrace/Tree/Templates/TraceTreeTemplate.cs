namespace InternalsViewer.Query.FullTrace.Tree.Templates;

public sealed record TraceTreeTemplate(string Name, List<TraceTreeTemplateRule> Rules)
{
    public bool IsUser { get; init; }
}
