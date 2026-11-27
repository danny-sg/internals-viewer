using System.Text;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.LayoutInference.Expressions;
using InternalsViewer.Query.FullTrace.LayoutInference.Operators;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Output;

internal static class ExpressionReportWriter
{
    private const string ReportExtension = ".expressions.txt";

    private const string CandidateExtension = ".expressions.psv";

    private const string NewLine = "\r\n";

    private const string Separator = ", ";

    private const string Indent = "  ";

    private const string DetailIndent = "         ";

    private const string NoneText = "None";

    private const int IndexWidth = 4;

    private const int HandlerWidth = 64;

    private const int CountWidth = 6;

    private const int ParameterWidth = 14;

    private const int StatusWidth = 11;

    private const int MinimumVariantCount = 2;

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static List<string> Write(string output, ExpressionDerivation derivation)
    {
        var name = derivation.Capture.Layout;

        var report = Path.Combine(output, name + ReportExtension);

        var candidates = Path.Combine(output, name + CandidateExtension);

        File.WriteAllText(report, GetReport(derivation), TextEncoding);

        File.WriteAllText(candidates, GetCandidates(derivation), TextEncoding);

        return [report, candidates];
    }

    private static string GetReport(ExpressionDerivation derivation)
    {
        var text = new StringBuilder();

        var capture = derivation.Capture;

        text.Append($"Expression Derivation Report For {capture.Layout}{NewLine}");

        text.Append($"Families: {string.Join(Separator, derivation.Groups.Select(g => g.Probe.Family).Distinct())}{NewLine}");

        text.Append($"{NewLine}Rules{NewLine}");

        if (derivation.Rules.Count == 0)
        {
            text.Append($"{Indent}{NoneText}{NewLine}");
        }

        foreach (var rule in derivation.Rules)
        {
            var padding = new string(' ', Indent.Length + StatusWidth);

            var line = rule.GetLine(capture.InstructionClass, capture.HandlerField);

            text.Append($"{Indent}{rule.Status.GetDescription(),-StatusWidth}{line}{NewLine}");

            if (rule.IsPattern)
            {
                text.Append($"{padding}Handlers: {string.Join(Separator, rule.Handlers)}{NewLine}");
            }

            text.Append($"{padding}From: {string.Join(Separator, rule.Sources)}{NewLine}");

            if (rule.Existing is { } existing)
            {
                text.Append($"{padding}Existing: {existing}{NewLine}");
            }
        }

        text.Append($"{NewLine}Template Arguments{NewLine}");

        if (derivation.TemplateRules.Count == 0)
        {
            text.Append($"{Indent}{NoneText}{NewLine}");
        }

        foreach (var rule in derivation.TemplateRules)
        {
            var padding = new string(' ', Indent.Length + StatusWidth);

            text.Append($"{Indent}{rule.Status.GetDescription(),-StatusWidth}{rule.Line}{NewLine}");

            text.Append($"{padding}From: {string.Join(Separator, rule.Sources)}{NewLine}");

            if (rule.Existing is { } existing)
            {
                text.Append($"{padding}Existing: {existing}{NewLine}");
            }
        }

        text.Append($"{NewLine}Operator Fields{NewLine}");

        if (derivation.OperatorRules.Count == 0)
        {
            text.Append($"{Indent}{NoneText}{NewLine}");
        }

        foreach (var rule in derivation.OperatorRules)
        {
            var padding = new string(' ', Indent.Length + StatusWidth);

            text.Append($"{Indent}{rule.Status.GetDescription(),-StatusWidth}{rule.Line}{NewLine}");

            text.Append($"{padding}From: {string.Join(Separator, rule.Sources)}{NewLine}");

            if (rule.Existing is { } existing)
            {
                text.Append($"{padding}Existing: {existing}{NewLine}");
            }
        }

        AppendLines(text, "Conflicts", derivation.Conflicts);

        AppendLines(text,
                    "Shared Values",
                    [
                        .. derivation.Findings.Where(f => f.Functions is null && !f.IsDistinct).Select(GetFindingText),
                        .. derivation.TemplateFindings.Where(f => f.IsShared).Select(GetFindingText),
                        .. derivation.OperatorFindings.Where(f => f.IsShared).Select(GetFindingText)
                    ]);

        AppendLines(text, "Function Parameters", [.. derivation.Findings.Where(f => f.Functions is not null).Select(GetFindingText)]);

        AppendLines(text,
                    "Handlers By Variant",
                    [
                        .. from g in derivation.Groups
                           from p in g.Programs
                           from i in p.Instructions
                           let handlers = GetHandlerText(i)
                           where handlers is not null
                           select $"{g.Probe.Source}, {p.Owner} {i.Index}: {handlers}"
                    ]);

        AppendLines(text,
                    "Operators By Variant",
                    [.. derivation.OperatorClasses.Select(c => $"{c.Source}, {c.ClassName}: {string.Join(Separator, c.Variants)}")]);

        foreach (var group in derivation.Groups)
        {
            AppendGroup(text, group, capture.Parameters);
        }

        return text.ToString();
    }

    private static void AppendLines(StringBuilder text, string title, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        text.Append($"{NewLine}{title}{NewLine}");

        foreach (var line in lines)
        {
            text.Append($"{Indent}{line}{NewLine}");
        }
    }

    private static void AppendGroup(StringBuilder text, ExpressionGroup group, IReadOnlyList<ExpressionParameter> parameters)
    {
        text.Append($"{NewLine}{group.Probe.Source}{NewLine}");

        text.Append($"{Indent}Variants: {string.Join(Separator, group.Variants)}{NewLine}");

        if (group.Variants.Count < MinimumVariantCount)
        {
            text.Append($"{Indent}Needs a trace of another variant to compare with{NewLine}");

            return;
        }

        foreach (var program in group.Programs)
        {
            text.Append($"{Indent}Program: {program.Owner}, aligned to {program.Reference}{NewLine}");

            AppendHeader(text, parameters);

            foreach (var instruction in program.Instructions)
            {
                AppendInstruction(text, instruction.Index, instruction.Reference, parameters.Count);

                if (GetHandlerText(instruction) is { } handlers)
                {
                    text.Append($"{DetailIndent}Handler: {handlers}{NewLine}");
                }

                var same = instruction.Variants.Where(v => v.Value.Handler == instruction.Reference.Handler).ToList();

                for (var index = 0; index < parameters.Count; index++)
                {
                    var texts = same.Select(v => (v.Key, Text: v.Value.GetText(index))).ToList();

                    if (texts.Select(t => t.Text).Distinct(StringComparer.Ordinal).Count() > 1)
                    {
                        var values = string.Join(Separator, texts.Select(t => $"{t.Key} {t.Text}"));

                        text.Append($"{DetailIndent}{parameters[index].Name}: {values}{NewLine}");
                    }
                }

                var missing = group.Variants.Where(v => program.Maps.ContainsKey(v) && !instruction.Variants.ContainsKey(v)).ToList();

                if (missing.Count > 0)
                {
                    text.Append($"{DetailIndent}Not In: {string.Join(Separator, missing)}{NewLine}");
                }
            }

            foreach (var extra in program.Extras)
            {
                text.Append($"{DetailIndent}Only In {extra.Variant}: {extra.Index} {extra.Instruction.HandlerText}{NewLine}");
            }
        }

        foreach (var (variant, program) in group.Singles)
        {
            text.Append($"{Indent}Program Only In {variant}: {program.Owner}{NewLine}");

            AppendHeader(text, parameters);

            for (var index = 0; index < program.Instructions.Count; index++)
            {
                AppendInstruction(text, index, program.Instructions[index], parameters.Count);
            }
        }

        if (group.Unchanged.Count > 0)
        {
            text.Append($"{Indent}No Program Changed: {string.Join(Separator, group.Unchanged)}{NewLine}");
        }
    }

    private static void AppendHeader(StringBuilder text, IReadOnlyList<ExpressionParameter> parameters)
    {
        text.Append($"{Indent}{"Index",IndexWidth}  {"Handler",-HandlerWidth} {"Count",CountWidth}");

        foreach (var parameter in parameters)
        {
            text.Append($" {parameter.Name,ParameterWidth}");
        }

        text.Append(NewLine);
    }

    private static void AppendInstruction(StringBuilder text, int index, ExpressionInstruction instruction, int parameterCount)
    {
        text.Append($"{Indent}{index,IndexWidth}  {instruction.HandlerText,-HandlerWidth} {instruction.Count,CountWidth}");

        for (var parameter = 0; parameter < parameterCount; parameter++)
        {
            text.Append($" {instruction.GetText(parameter),ParameterWidth}");
        }

        text.Append(NewLine);
    }

    private static string? GetHandlerText(AlignedInstruction instruction)
        => instruction.Variants.Values.Select(v => v.Handler).Distinct().Count() > 1
            ? string.Join(Separator, instruction.Variants.Select(v => $"{v.Key} {v.Value.HandlerText}"))
            : null;

    private static string GetFindingText(ParameterFinding finding)
    {
        var values = finding.Values.Select(v => $"{v.Key} {finding.Functions?[v.Key] ?? ExpressionInstruction.GetValueText(v.Value)}");

        return $"{finding.Handler} {finding.Parameter.Name}: {string.Join(Separator, values)} ({finding.Source})";
    }

    private static string GetFindingText(TemplateArgumentFinding finding)
    {
        var values = finding.Values.Select(v => $"{v.Key} {ExpressionInstruction.GetValueText(v.Value)}");

        return $"{finding.Template} Argument {finding.Position + 1}: {string.Join(Separator, values)} ({finding.Source})";
    }

    private static string GetFindingText(OperatorFieldFinding finding)
    {
        var values = finding.Values.Select(v => $"{v.Key} {ExpressionInstruction.GetValueText(v.Value)}");

        var offset = OperatorFieldRule.GetOffsetText(finding.Offset);

        return $"{finding.ClassName} {offset} ({finding.Length}): {string.Join(Separator, values)} ({finding.Source})";
    }

    private static string GetCandidates(ExpressionDerivation derivation)
    {
        var capture = derivation.Capture;

        var text = new StringBuilder();

        text.Append($"# Expression parameter rules derived from the expression probes for {capture.Layout}, unreviewed{NewLine}");

        text.Append($"# Approved lines go in CompilationTree_All.definition.psv. The first Match line whose handler pattern fits{NewLine}");

        text.Append($"# an instruction applies, so a line for one handler goes before a pattern that covers it{NewLine}");

        foreach (var rule in derivation.Rules)
        {
            text.Append($"#{NewLine}");

            text.Append($"# Status: {rule.Status.GetDescription()}{NewLine}");

            if (rule.IsPattern)
            {
                text.Append($"# Handlers: {string.Join(Separator, rule.Handlers)}{NewLine}");
            }

            text.Append($"# From: {string.Join(Separator, rule.Sources)}{NewLine}");

            if (rule.Existing is { } existing)
            {
                text.Append($"# Existing: {existing}{NewLine}");
            }

            text.Append($"{rule.GetLine(capture.InstructionClass, capture.HandlerField)}{NewLine}");
        }

        if (derivation.TemplateRules.Count > 0)
        {
            text.Append($"#{NewLine}");

            text.Append($"# Template argument lines. Approved lines go in TemplateArguments_All.definition.psv, where each one{NewLine}");

            text.Append($"# replaces the line for its template{NewLine}");
        }

        foreach (var rule in derivation.TemplateRules)
        {
            text.Append($"#{NewLine}");

            text.Append($"# Status: {rule.Status.GetDescription()}{NewLine}");

            text.Append($"# From: {string.Join(Separator, rule.Sources)}{NewLine}");

            if (rule.Existing is { } existing)
            {
                text.Append($"# Existing: {existing}{NewLine}");
            }

            text.Append($"{rule.Line}{NewLine}");
        }

        if (derivation.OperatorRules.Count > 0)
        {
            text.Append($"#{NewLine}");

            text.Append($"# Operator field lines for {capture.Layout}. Approved lines go in the Layout preview files, kept{NewLine}");

            text.Append($"# in step across versions as the layout-review skill describes. A Field 0x.. name is a placeholder{NewLine}");
        }

        foreach (var rule in derivation.OperatorRules)
        {
            text.Append($"#{NewLine}");

            text.Append($"# Status: {rule.Status.GetDescription()}{NewLine}");

            text.Append($"# From: {string.Join(Separator, rule.Sources)}{NewLine}");

            if (rule.Existing is { } existing)
            {
                text.Append($"# Existing: {existing}{NewLine}");
            }

            text.Append($"{rule.Line}{NewLine}");
        }

        foreach (var conflict in derivation.Conflicts)
        {
            text.Append($"#{NewLine}# Conflict: {conflict}{NewLine}");
        }

        return text.ToString();
    }
}
