using InternalsViewer.Query.FullTrace.Tree.Templates.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Templates;

public sealed class TraceTreeTemplateLayer(List<TraceTreeTemplateRule> rules)
{
    private const char RuleSeparator = ';';

    public static TraceTreeTemplateLayer Empty { get; } = new([]);

    public List<TraceTreeTemplateRule> Rules { get; } = rules;

    public bool IsEmpty => Rules.Count == 0;

    internal string Signature => field ??= string.Join(RuleSeparator, Rules.Select(r => r.Line));

    public TraceTreeTemplateLayer Add(List<TraceTreeTemplateRule> added)
    {
        var rules = new List<TraceTreeTemplateRule>(Rules);

        foreach (var rule in added)
        {
            rules.RemoveAll(r => r.IsSameChoice(rule));

            rules.Add(rule);
        }

        return new TraceTreeTemplateLayer(rules);
    }

    public bool? GetCurrentCall(IReadOnlyList<string> classes)
    {
        bool? isVisible = null;

        foreach (var rule in Rules)
        {
            if (rule.RuleType is TraceTreeTemplateRuleType.CurrentCall or TraceTreeTemplateRuleType.HideCurrentCall
                && rule.Matches(classes))
            {
                isVisible = rule.RuleType == TraceTreeTemplateRuleType.CurrentCall;
            }
        }

        return isVisible;
    }

    public bool IsExpanded(IReadOnlyList<string> classes)
        => Rules.Exists(r => r.RuleType == TraceTreeTemplateRuleType.Expand && r.Matches(classes));

    public bool IsSummary(IReadOnlyList<string> classes)
        => Rules.Exists(r => r.RuleType == TraceTreeTemplateRuleType.Summary && r.Matches(classes));

    internal bool IsNotEmbedded(IReadOnlyList<string> classes)
        => Rules.Exists(r => r.RuleType == TraceTreeTemplateRuleType.NoEmbed && r.Matches(classes));

    public TraceTreeTemplateFields GetFields(IReadOnlyList<string> classes,
                                             List<(string Name, IReadOnlyList<string> Targets)> targets)
    {
        var shown = new HashSet<string>();

        var hidden = new HashSet<string>();

        foreach (var rule in Rules)
        {
            switch (rule.RuleType)
            {
                case TraceTreeTemplateRuleType.Show or TraceTreeTemplateRuleType.Hide when rule.Matches(classes):
                {
                    Set(rule.Field, rule.RuleType == TraceTreeTemplateRuleType.Show);

                    break;
                }
                case TraceTreeTemplateRuleType.ShowClass:
                {
                    foreach (var target in targets.Where(t => rule.Matches(t.Targets)))
                    {
                        Set(target.Name, true);
                    }

                    break;
                }
            }
        }

        return shown.Count + hidden.Count == 0 ? TraceTreeTemplateFields.Empty : new TraceTreeTemplateFields(shown, hidden);

        void Set(string field, bool isShown)
        {
            (isShown ? shown : hidden).Add(field);

            (isShown ? hidden : shown).Remove(field);
        }
    }
}
