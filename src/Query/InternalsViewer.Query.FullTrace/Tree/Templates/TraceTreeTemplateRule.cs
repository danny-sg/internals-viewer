using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Tree.Templates.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Templates;

public sealed record TraceTreeTemplateRule(TraceTreeTemplateRuleType RuleType, GlobPattern Class, string Field = "")
{
    public string Line => Field.Length == 0
        ? $"{RuleType.GetDescription()}{DefinitionFile.Separator}{Class.Text}"
        : $"{RuleType.GetDescription()}{DefinitionFile.Separator}{Class.Text}{DefinitionFile.Separator}{Field}";

    internal bool Matches(IReadOnlyList<string> classes)
    {
        foreach (var className in classes)
        {
            if (Class.Matches(className))
            {
                return true;
            }
        }

        return false;
    }

    internal bool IsSameChoice(TraceTreeTemplateRule other)
        => GetChoice(RuleType) == GetChoice(other.RuleType)
           && string.Equals(Class.Text, other.Class.Text, StringComparison.OrdinalIgnoreCase)
           && Field == other.Field;

    private static TraceTreeTemplateRuleType GetChoice(TraceTreeTemplateRuleType ruleType)
        => ruleType switch
        {
            TraceTreeTemplateRuleType.Hide => TraceTreeTemplateRuleType.Show,
            TraceTreeTemplateRuleType.HideCurrentCall => TraceTreeTemplateRuleType.CurrentCall,
            TraceTreeTemplateRuleType.Summary => TraceTreeTemplateRuleType.Expand,
            _ => ruleType
        };
}
