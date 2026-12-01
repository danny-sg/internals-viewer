using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal sealed record TemplateArgumentRule(string Template,
                                            IReadOnlyList<TemplateArgumentRole> Roles,
                                            IReadOnlyList<string> Sources,
                                            ExpressionRuleStatus Status,
                                            string? Existing)
{
    private const char RoleSeparator = ',';

    public string Line => GetLine(Template, Roles);

    public static string GetLine(string template, IEnumerable<TemplateArgumentRole> roles)
        => $"{template}|{string.Join(RoleSeparator, roles)}";
}
