using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Operators;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Expressions;

internal static class ExpressionRuleDeriver
{
    private const string TemplateWildcard = "<*>";

    private const char TemplateStart = '<';

    private const char TemplateEnd = '>';

    private const char ScopeCharacter = ':';

    private const int MinimumVariantCount = 2;

    private const int MinimumHandlerCount = 2;

    public static ExpressionDerivation Derive(IReadOnlyList<ExpressionTrace> traces,
                                              IReadOnlyList<ExistingExpressionRule> existing,
                                              EngineLayout? layout)
    {
        var capture = traces[0].Capture;

        var groups = traces.GroupBy(t => (t.Probe.Family, t.Probe.Values)).Select(g => GetGroup([.. g])).ToList();

        var jumps = existing.Where(e => e.Key == ExpressionRuleReader.JumpKey && e.ClassName == capture.InstructionClass).ToList();

        var findings = groups.SelectMany(g => GetFindings(g, capture, jumps)).ToList();

        var conflicts = new List<string>();

        var rules = GetRules(findings, conflicts).Select(r => Compare(r, existing, capture)).ToList();

        var table = TemplateArgumentTable.Default;

        var templateFindings = groups.SelectMany(g => TemplateArgumentDeriver.GetFindings(g, table)).ToList();

        var templateRules = TemplateArgumentDeriver.GetRules(templateFindings, table, conflicts);

        var families = traces.GroupBy(t => (t.Probe.Family, t.Probe.Values)).Select(g => g.ToList()).ToList();

        var operatorFindings = families.SelectMany(OperatorFieldDeriver.GetFindings).ToList();

        var operatorRules = OperatorFieldDeriver.GetRules(operatorFindings, layout, conflicts);

        return new ExpressionDerivation(capture,
                                        [.. traces.Select(t => t.Probe.Name)],
                                        groups,
                                        findings,
                                        rules,
                                        templateFindings,
                                        templateRules,
                                        operatorFindings,
                                        operatorRules,
                                        [.. families.SelectMany(OperatorFieldDeriver.GetClassFindings)],
                                        conflicts);
    }

    public static bool TryMerge(IEnumerable<(long Value, string Label)> pairs,
                                out SortedDictionary<long, string> names,
                                out string? conflict)
    {
        names = new SortedDictionary<long, string>();

        conflict = null;

        var labels = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (var (value, label) in pairs)
        {
            if (names.TryGetValue(value, out var named) && named != label)
            {
                conflict = $"{ExpressionInstruction.GetValueText(value)} is both {named} and {label}";

                return false;
            }

            if (labels.TryGetValue(label, out var found) && found != value)
            {
                conflict = $"{label} is both {ExpressionInstruction.GetValueText(found)} and {ExpressionInstruction.GetValueText(value)}";

                return false;
            }

            names[value] = label;

            labels[label] = value;
        }

        return true;
    }

    private static ExpressionGroup GetGroup(List<ExpressionTrace> traces)
    {
        var variants = traces.Select(t => t.Probe.Variant).ToList();

        if (traces.Count < MinimumVariantCount)
        {
            return new ExpressionGroup(traces[0].Probe, variants, [], [], []);
        }

        var shared = GetShared(traces);

        var keyed = new Dictionary<(string Owner, int Occurrence), List<(string Variant, ExpressionProgram Program)>>();

        var unchanged = new List<string>();

        foreach (var trace in traces)
        {
            var left = new Dictionary<string, int>(shared, StringComparer.Ordinal);

            var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);

            var isChanged = false;

            foreach (var program in trace.Capture.Programs)
            {
                if (left.TryGetValue(program.Signature, out var count) && count > 0)
                {
                    left[program.Signature] = count - 1;

                    continue;
                }

                isChanged = true;

                var occurrence = occurrences.GetValueOrDefault(program.Owner);

                occurrences[program.Owner] = occurrence + 1;

                if (!keyed.TryGetValue((program.Owner, occurrence), out var programs))
                {
                    programs = [];

                    keyed[(program.Owner, occurrence)] = programs;
                }

                programs.Add((trace.Probe.Variant, program));
            }

            if (!isChanged)
            {
                unchanged.Add(trace.Probe.Variant);
            }
        }

        return new ExpressionGroup(traces[0].Probe,
                                   variants,
                                   [.. keyed.Where(k => k.Value.Count > 1).Select(k => ExpressionAligner.Align(k.Key.Owner, k.Value))],
                                   [.. keyed.Where(k => k.Value.Count == 1).Select(k => k.Value[0])],
                                   unchanged);
    }

    private static Dictionary<string, int> GetShared(List<ExpressionTrace> traces)
    {
        var counts = traces.Select(t => t.Capture.Programs.CountBy(p => p.Signature).ToDictionary(StringComparer.Ordinal)).ToList();

        return counts[0].ToDictionary(c => c.Key, c => counts.Min(d => d.GetValueOrDefault(c.Key)), StringComparer.Ordinal);
    }

    private static IEnumerable<ParameterFinding> GetFindings(ExpressionGroup group,
                                                             ExpressionCapture capture,
                                                             List<ExistingExpressionRule> jumps)
    {
        var parameters = capture.Parameters;

        foreach (var program in group.Programs)
        {
            foreach (var instruction in program.Instructions.Where(i => i.Variants.Count > 1 && i.Reference.Handler is not null))
            {
                for (var index = 0; index < parameters.Count; index++)
                {
                    var handler = instruction.Reference.Handler!;

                    var parameter = parameters[index];

                    if (IsJump(jumps, capture, parameter, handler))
                    {
                        continue;
                    }

                    if (GetFinding(group, program, instruction, parameter, index) is { } finding)
                    {
                        yield return finding;
                    }
                }
            }
        }
    }

    private static bool IsJump(List<ExistingExpressionRule> jumps, ExpressionCapture capture, ExpressionParameter parameter, string handler)
        => jumps.Exists(j => j.Field == parameter.Name && j.ConditionField == capture.HandlerField && j.Condition.Matches(handler));

    private static ParameterFinding? GetFinding(ExpressionGroup group,
                                                AlignedProgram program,
                                                AlignedInstruction instruction,
                                                ExpressionParameter parameter,
                                                int index)
    {
        var handler = instruction.Reference.Handler!;

        var variants = instruction.Variants.Where(v => v.Value.Handler == handler).ToDictionary(v => v.Key, v => v.Value);

        if (variants.Count < MinimumVariantCount
            || (parameter.IsOperand && ExpressionInstructionLookup.IsOperandAccess(instruction.Reference.Count, handler)))
        {
            return null;
        }

        var texts = variants.ToDictionary(v => v.Key, v => v.Value.GetText(index));

        if (texts.Values.Distinct(StringComparer.Ordinal).Count() == 1)
        {
            return null;
        }

        var values = variants.ToDictionary(v => v.Key, v => v.Value.Values[index]);

        if (variants.Values.Any(v => v.Functions[index] is not null))
        {
            return new ParameterFinding(group.Probe.Source, program.Owner, instruction.Index, handler, parameter, values, texts);
        }

        if (values.Values.Any(ExpressionInstruction.IsAddress) || program.IsJump(instruction.Index, values))
        {
            return null;
        }

        return new ParameterFinding(group.Probe.Source, program.Owner, instruction.Index, handler, parameter, values, null);
    }

    private static List<ExpressionRule> GetRules(List<ParameterFinding> findings, List<string> conflicts)
    {
        var handlers = new List<ExpressionRule>();

        foreach (var group in findings.Where(f => f.Functions is null).GroupBy(f => (f.Parameter.Name, f.Handler)))
        {
            var distinct = group.Where(f => f.IsDistinct).ToList();

            if (distinct.Count == 0)
            {
                continue;
            }

            if (TryMerge(distinct.SelectMany(f => f.Values.Select(v => (v.Value, v.Key))), out var names, out var conflict))
            {
                handlers.Add(new ExpressionRule(distinct[0].Parameter,
                                                group.Key.Handler,
                                                names,
                                                [group.Key.Handler],
                                                [.. distinct.Select(f => f.Source).Distinct()]));
            }
            else
            {
                conflicts.Add($"{group.Key.Handler} {group.Key.Name}: {conflict}");
            }
        }

        var rules = new List<ExpressionRule>();

        foreach (var group in handlers.GroupBy(h => (h.Parameter.Name, Pattern: GetPattern(h.Pattern))))
        {
            var clusters = GetClusters([.. group.OrderByDescending(h => h.Names.Count)]);

            var largest = clusters.OrderByDescending(c => c.Count).First();

            if (largest.Count < MinimumHandlerCount || group.Key.Pattern == largest[0].Pattern)
            {
                rules.AddRange(group);

                continue;
            }

            TryMerge(GetPairs(largest), out var names, out _);

            rules.Add(new ExpressionRule(largest[0].Parameter,
                                         group.Key.Pattern,
                                         names,
                                         [.. largest.SelectMany(h => h.Handlers)],
                                         [.. largest.SelectMany(h => h.Sources).Distinct()]));

            rules.AddRange(clusters.Where(c => c != largest).SelectMany(c => c));
        }

        return [.. rules.OrderBy(r => r.IsPattern)
                        .ThenBy(r => r.Pattern, StringComparer.Ordinal)
                        .ThenBy(r => r.Parameter.Name, StringComparer.Ordinal)];
    }

    private static List<List<ExpressionRule>> GetClusters(List<ExpressionRule> handlers)
    {
        var clusters = new List<List<ExpressionRule>>();

        foreach (var handler in handlers)
        {
            var cluster = clusters.Find(c => TryMerge(GetPairs(c.Append(handler)), out _, out _));

            if (cluster is null)
            {
                clusters.Add([handler]);
            }
            else
            {
                cluster.Add(handler);
            }
        }

        return clusters;
    }

    private static IEnumerable<(long Value, string Label)> GetPairs(IEnumerable<ExpressionRule> rules)
        => rules.SelectMany(r => r.Names.Select(n => (n.Key, n.Value)));

    private static ExpressionRule Compare(ExpressionRule rule, IReadOnlyList<ExistingExpressionRule> existing, ExpressionCapture capture)
    {
        var statuses = new List<ExpressionRuleStatus>();

        string? line = null;

        foreach (var handler in rule.Handlers)
        {
            var found = existing.FirstOrDefault(e => e.Key == ExpressionRuleReader.MatchKey
                                                     && e.ClassName == capture.InstructionClass
                                                     && e.Field == rule.Parameter.Name
                                                     && e.ConditionField == capture.HandlerField
                                                     && e.Condition.Matches(handler));

            if (found is null)
            {
                statuses.Add(ExpressionRuleStatus.New);

                continue;
            }

            line ??= found.Line;

            statuses.Add(rule.Names.All(n => found.Names.TryGetValue(n.Key, out var label) && label == n.Value)
                             ? ExpressionRuleStatus.Confirmed
                             : ExpressionRuleStatus.Conflict);
        }

        var status = statuses.Contains(ExpressionRuleStatus.Conflict)
            ? ExpressionRuleStatus.Conflict
            : statuses.TrueForAll(s => s == ExpressionRuleStatus.Confirmed)
                ? ExpressionRuleStatus.Confirmed
                : ExpressionRuleStatus.New;

        return rule with { Status = status, Existing = line };
    }

    private static string GetPattern(string handler)
    {
        var scope = GetScopeIndex(handler);

        if (scope < 0)
        {
            return handler;
        }

        var owner = handler[..scope];

        var start = owner.IndexOf(TemplateStart);

        return start > 0 && owner[^1] == TemplateEnd ? $"{owner[..start]}{TemplateWildcard}{handler[scope..]}" : handler;
    }

    private static int GetScopeIndex(string handler)
    {
        var depth = 0;

        var found = -1;

        for (var index = 0; index < handler.Length - 1; index++)
        {
            switch (handler[index])
            {
                case TemplateStart:
                    depth++;
                    break;

                case TemplateEnd:
                    depth--;
                    break;

                case ScopeCharacter when depth == 0 && handler[index + 1] == ScopeCharacter:
                    found = index;

                    index++;
                    break;
            }
        }

        return found;
    }
}
