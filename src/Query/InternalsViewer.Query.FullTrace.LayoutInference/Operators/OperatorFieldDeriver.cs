using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Expressions;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal static class OperatorFieldDeriver
{
    private const int MinimumVariantCount = 2;

    private const int MinimumNameCount = 2;

    private const int MinimumFindingCount = 2;

    private const long ValueLimit = 0x10000;

    private const string PlaceholderName = "Field";

    public static IEnumerable<OperatorFieldFinding> GetFindings(IReadOnlyList<ExpressionTrace> traces)
    {
        var captures = GetCaptures(traces);

        if (captures.Count < MinimumVariantCount)
        {
            yield break;
        }

        var source = traces[0].Probe.Source;

        foreach (var className in captures.SelectMany(c => c.Objects).Select(o => o.ClassName).Distinct().Order(StringComparer.Ordinal))
        {
            var held = captures.Select(c => (c.Variant,
                                             Slots: c.Objects.Where(o => o.ClassName == className)
                                                             .SelectMany(o => o.Slots)
                                                             .ToLookup(s => (s.Offset, s.Length), s => s.Value)))
                               .Where(c => c.Slots.Count > 0)
                               .ToList();

            if (held.Count < MinimumVariantCount)
            {
                continue;
            }

            foreach (var slot in held.SelectMany(h => h.Slots.Select(s => s.Key)).Distinct().OrderBy(s => s.Offset).ThenBy(s => s.Length))
            {
                if (GetFinding(source, className, slot, held) is { } finding)
                {
                    yield return finding;
                }
            }
        }
    }

    public static IEnumerable<OperatorClassFinding> GetClassFindings(IReadOnlyList<ExpressionTrace> traces)
    {
        var captures = GetCaptures(traces);

        if (captures.Count < MinimumVariantCount)
        {
            yield break;
        }

        var classes = captures.Select(c => (c.Variant, Classes: c.Objects.Select(o => o.ClassName).ToHashSet(StringComparer.Ordinal)))
                              .ToList();

        foreach (var className in classes.SelectMany(c => c.Classes).Distinct().Order(StringComparer.Ordinal))
        {
            List<string> variants = [.. classes.Where(c => c.Classes.Contains(className)).Select(c => c.Variant)];

            if (variants.Count < classes.Count)
            {
                yield return new OperatorClassFinding(traces[0].Probe.Source, className, variants);
            }
        }
    }

    public static List<OperatorFieldRule> GetRules(IReadOnlyList<OperatorFieldFinding> findings,
                                                   EngineLayout? layout,
                                                   List<string> conflicts)
    {
        var rules = new List<OperatorFieldRule>();

        foreach (var slot in findings.GroupBy(f => (f.ClassName, f.Offset, f.Length)))
        {
            var (className, offset, length) = slot.Key;

            var structure = FieldInferrer.GetStructureName(className);

            var field = layout?.GetFields(structure).Find(f => f.Offset <= offset && offset < f.Offset + f.Length);

            var existing = field?.Format is { } format ? ExpressionRuleReader.ReadNames(format.Text) : null;

            if (field is not null && (existing is not { Count: > 0 } || field.Offset != offset))
            {
                continue;
            }

            if (!ExpressionRuleDeriver.TryMerge(slot.SelectMany(f => f.GetNames()), out var names, out var conflict))
            {
                if (existing is not null || slot.Count(f => f.GetNames().Count() >= MinimumNameCount) >= MinimumFindingCount)
                {
                    conflicts.Add($"{className} {OperatorFieldRule.GetOffsetText(offset)}: {conflict}");
                }

                continue;
            }

            if (names.Count < MinimumNameCount)
            {
                continue;
            }

            var status = existing is not null && names.Keys.All(existing.ContainsKey)
                ? ExpressionRuleStatus.Confirmed
                : ExpressionRuleStatus.New;

            foreach (var (value, name) in existing ?? [])
            {
                names.TryAdd(value, name);
            }

            rules.Add(new OperatorFieldRule(className,
                                            field?.Name ?? $"{PlaceholderName} {OperatorFieldRule.GetOffsetText(offset)}",
                                            offset,
                                            field?.Length ?? length,
                                            names,
                                            [.. slot.Select(f => f.Source).Distinct()],
                                            status,
                                            field is null || layout is null ? null : GetLine(layout, structure, field)));
        }

        return [.. rules.OrderBy(r => r.ClassName, StringComparer.Ordinal).ThenBy(r => r.Offset)];
    }

    private static List<(string Variant, IReadOnlyList<OperatorObject> Objects)> GetCaptures(IReadOnlyList<ExpressionTrace> traces)
        => [.. traces.Where(t => t.Operators is not null).Select(t => (t.Probe.Variant, t.Operators!.Objects))];

    private static OperatorFieldFinding? GetFinding(string source,
                                                    string className,
                                                    (int Offset, int Length) slot,
                                                    List<(string Variant, ILookup<(int Offset, int Length), long> Slots)> held)
    {
        var sets = held.Where(h => h.Slots.Contains(slot)).Select(h => (h.Variant, Values: h.Slots[slot].ToHashSet())).ToList();

        if (sets.Count < MinimumVariantCount)
        {
            return null;
        }

        var background = new HashSet<long>(sets[0].Values);

        foreach (var (_, values) in sets.Skip(1))
        {
            background.IntersectWith(values);
        }

        var singles = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (var (variant, values) in sets)
        {
            values.ExceptWith(background);

            if (values.Count == 1)
            {
                singles[variant] = values.First();
            }
        }

        return singles.Count >= MinimumVariantCount
               && singles.Values.Distinct().Count() > 1
               && singles.Values.All(v => v is > -ValueLimit and < ValueLimit)
            ? new OperatorFieldFinding(source, className, slot.Offset, slot.Length, singles)
            : null;
    }

    private static string GetLine(EngineLayout layout, string structure, MemoryField field)
    {
        var declaredIn = layout.GetClassNames(structure).FirstOrDefault(c => layout.GetStructure(c).Fields.Contains(field)) ?? structure;

        var offset = OperatorFieldRule.GetOffsetText(field.Offset);

        return $"{declaredIn}|{field.Name}|{offset}|{field.Length}|{EngineLayoutReader.GetFieldType(field)}";
    }
}
