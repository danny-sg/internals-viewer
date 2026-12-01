using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class TemplateArgumentDeriver
{
    private const int MinimumVariantCount = 2;

    public static IEnumerable<TemplateArgumentFinding> GetFindings(ExpressionGroup group, TemplateArgumentTable table)
    {
        foreach (var program in group.Programs)
        {
            foreach (var instruction in program.Instructions.Where(i => i.Variants.Count >= MinimumVariantCount))
            {
                var names = new List<(string Variant, TemplateName Name)>();

                foreach (var (variant, variantInstruction) in instruction.Variants)
                {
                    if (variantInstruction.Handler is { } handler && TemplateName.Parse(handler) is { } name)
                    {
                        names.Add((variant, name));
                    }
                }

                foreach (var shape in names.GroupBy(n => n.Name.Shape, StringComparer.Ordinal))
                {
                    if (GetFinding(group, program, instruction, [.. shape], table) is { } finding)
                    {
                        yield return finding;
                    }
                }
            }
        }
    }

    public static List<TemplateArgumentRule> GetRules(IReadOnlyList<TemplateArgumentFinding> findings,
                                                      TemplateArgumentTable table,
                                                      List<string> conflicts)
    {
        var rules = new List<TemplateArgumentRule>();

        foreach (var template in findings.GroupBy(f => (f.Template, f.ArgumentCount)))
        {
            var existing = table.GetRoles(template.Key.Template);

            var roles = existing is { } found && found.Count == template.Key.ArgumentCount
                ? found.ToList()
                : Enumerable.Repeat(TemplateArgumentRole.Keep, template.Key.ArgumentCount).ToList();

            var statuses = new List<ExpressionRuleStatus>();

            foreach (var position in template.GroupBy(f => f.Position))
            {
                if (!ExpressionRuleDeriver.TryMerge(position.SelectMany(f => f.GetNames()), out var names, out var conflict))
                {
                    conflicts.Add($"{template.Key.Template} Argument {position.Key + 1}: {conflict}");

                    continue;
                }

                if (names.Count == 0)
                {
                    continue;
                }

                var role = roles[position.Key];

                statuses.Add(GetStatus(role, names));

                foreach (var (value, name) in role.Names)
                {
                    names.TryAdd(value, name);
                }

                roles[position.Key] = TemplateArgumentRole.Named(names);
            }

            if (statuses.Count == 0)
            {
                continue;
            }

            var status = statuses.Contains(ExpressionRuleStatus.Conflict)
                ? ExpressionRuleStatus.Conflict
                : statuses.TrueForAll(s => s == ExpressionRuleStatus.Confirmed)
                    ? ExpressionRuleStatus.Confirmed
                    : ExpressionRuleStatus.New;

            rules.Add(new TemplateArgumentRule(template.Key.Template,
                                               roles,
                                               [.. template.Select(f => f.Source).Distinct()],
                                               status,
                                               existing is null ? null : TemplateArgumentRule.GetLine(template.Key.Template, existing)));
        }

        return [.. rules.OrderBy(r => r.Template, StringComparer.Ordinal)];
    }

    private static TemplateArgumentFinding? GetFinding(ExpressionGroup group,
                                                       AlignedProgram program,
                                                       AlignedInstruction instruction,
                                                       List<(string Variant, TemplateName Name)> shape,
                                                       TemplateArgumentTable table)
    {
        if (shape.Count < MinimumVariantCount)
        {
            return null;
        }

        var first = shape[0].Name;

        var positions = Enumerable.Range(0, first.Arguments.Length)
                                  .Where(p => shape.Exists(s => s.Name.Arguments[p] != first.Arguments[p]))
                                  .ToList();

        if (positions.Count != 1)
        {
            return null;
        }

        var position = positions[0];

        var role = table.GetRoles(first.Template) is { } roles && roles.Count == first.Arguments.Length
            ? roles[position]
            : TemplateArgumentRole.Keep;

        if (role.ArgumentType == TemplateArgumentType.SqlType)
        {
            return null;
        }

        var values = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (var (variant, name) in shape)
        {
            if (!role.TryGetValue(name.Arguments[position], out var value))
            {
                return null;
            }

            values[variant] = value;
        }

        return new TemplateArgumentFinding(group.Probe.Source,
                                           program.Owner,
                                           instruction.Index,
                                           first.Template,
                                           first.Arguments.Length,
                                           position,
                                           values);
    }

    private static ExpressionRuleStatus GetStatus(TemplateArgumentRole role, IReadOnlyDictionary<long, string> names)
        => role.ArgumentType != TemplateArgumentType.Named
            ? ExpressionRuleStatus.New
            : names.All(n => role.Names.TryGetValue(n.Key, out var name) && name == n.Value)
                ? ExpressionRuleStatus.Confirmed
                : ExpressionRuleStatus.Conflict;

    private sealed record TemplateName(string Prefix, string Template, string[] Arguments, string Suffix)
    {
        private const char TemplateStart = '<';

        private const char TemplateEnd = '>';

        private const char ArgumentSeparator = ',';

        private const char Underscore = '_';

        public string Shape => $"{Prefix}{Template}{TemplateStart}{Arguments.Length}{TemplateEnd}{Suffix}";

        public static TemplateName? Parse(string handler)
        {
            var start = handler.IndexOf(TemplateStart);

            var end = start < 0 ? -1 : handler.IndexOf(TemplateEnd, start);

            if (end < 0 || handler.AsSpan(start + 1, end - start - 1).Contains(TemplateStart))
            {
                return null;
            }

            var name = start;

            while (name > 0 && (char.IsLetterOrDigit(handler[name - 1]) || handler[name - 1] == Underscore))
            {
                name--;
            }

            return name == start
                ? null
                : new TemplateName(handler[..name],
                                   handler[name..start],
                                   handler[(start + 1)..end].Split(ArgumentSeparator),
                                   handler[(end + 1)..]);
        }
    }
}
