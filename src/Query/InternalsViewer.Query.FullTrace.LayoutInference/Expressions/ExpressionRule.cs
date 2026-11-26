using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record ExpressionRule(ExpressionParameter Parameter,
                                      string Pattern,
                                      IReadOnlyDictionary<long, string> Names,
                                      IReadOnlyList<string> Handlers,
                                      IReadOnlyList<string> Sources)
{
    private const string MatchKey = "Match";

    public ExpressionRuleStatus Status { get; init; }

    public string? Existing { get; init; }

    public bool IsPattern => Handlers.Count > 1 || Handlers[0] != Pattern;

    public string GetLine(string instructionClass, string handlerField)
        => string.Join('|',
                       MatchKey,
                       instructionClass,
                       Parameter.Name,
                       handlerField,
                       Pattern,
                       $"{{0:{Parameter.Reader}:names[{string.Join(';', Names.Select(n => $"{n.Key}={n.Value}"))}]}}");
}
