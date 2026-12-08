using System.Text;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.LayoutInference.Comparison;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Output;

internal static class ReportWriter
{
    private const string ReportExtension = ".report.txt";

    private const string CandidateExtension = ".candidates.psv";

    private const string Separator = ", ";

    private const string NewLine = "\r\n";

    private const int MaximumWriters = 3;

    private const int MaximumReaders = 3;

    private const int MaximumOrigins = 3;

    private const int OffsetWidth = 8;

    private const int StatusWidth = 11;

    private const int NameWidth = 34;

    private const int FieldTypeWidth = 34;

    private const int ConfidenceWidth = 8;

    private static readonly FieldStatus[] CandidateStatuses = [FieldStatus.New, FieldStatus.Typed, FieldStatus.Conflict];

    private static readonly ObservedValueType[] UnnamedValueTypes = [ObservedValueType.Number, ObservedValueType.Address];

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static List<string> Write(string output,
                                     LayoutEvidence evidence,
                                     List<FieldComparison> comparisons,
                                     List<BaseComparison> bases,
                                     List<MatchComparison> matches)
    {
        var name = evidence.Layout.Name;

        var report = Path.Combine(output, name + ReportExtension);

        var candidates = Path.Combine(output, name + CandidateExtension);

        File.WriteAllText(report, GetReport(evidence, comparisons, bases, matches), TextEncoding);

        File.WriteAllText(candidates, GetCandidates(evidence, comparisons, bases, matches), TextEncoding);

        return [report, candidates];
    }

    private static string GetReport(LayoutEvidence evidence,
                                    List<FieldComparison> comparisons,
                                    List<BaseComparison> bases,
                                    List<MatchComparison> matches)
    {
        var text = new StringBuilder();

        text.Append($"Layout Inference Report For {evidence.Layout.Name}{NewLine}");

        text.Append($"Traces: {string.Join(Separator, evidence.Traces)}{NewLine}");

        var summary = Enum.GetValues<FieldStatus>().Select(s => $"{s.GetDescription()} {comparisons.Count(c => c.Status == s)}");

        text.Append($"Summary: {string.Join(Separator, summary)}{NewLine}");

        if (matches.Count > 0)
        {
            var found = matches.GroupBy(m => m.Status).OrderBy(g => g.Key).Select(g => $"{g.Key.GetDescription()} {g.Count()}");

            text.Append($"Known Values: {string.Join(Separator, found)}{NewLine}");

            text.Append($"{NewLine}Known Values Found{NewLine}");

            var matchClasses = matches.GroupBy(m => m.Found.ClassName)
                                      .OrderBy(g => !IsInLayout(evidence, g.Key))
                                      .ThenBy(g => g.Key, StringComparer.Ordinal);

            foreach (var group in matchClasses)
            {
                text.Append($"  {group.Key}{NewLine}");

                foreach (var row in group.OrderBy(m => m.Found.Offset))
                {
                    text.Append(GetMatchRow(row));

                    text.Append(NewLine);
                }
            }
        }

        text.Append($"{NewLine}Inheritance From Constructor Order{NewLine}");

        foreach (var item in bases)
        {
            var layout = item.LayoutBase is { } layoutBase && item.Status != FieldStatus.Confirmed
                ? $" (Layout: {layoutBase})"
                : string.Empty;

            text.Append($"  {item.Status.GetDescription(),-StatusWidth}{item.ClassName} : {item.BaseName}{layout}{NewLine}");
        }

        var byClass = comparisons.ToLookup(c => c.ClassName);

        var classes = evidence.Classes.Values.OrderBy(c => !IsInLayout(evidence, c.ClassName))
                                             .ThenBy(c => c.ClassName, StringComparer.Ordinal);

        foreach (var item in classes)
        {
            var rows = byClass[item.ClassName].OrderBy(c => c.Offset).ToList();

            if (rows.Count == 0)
            {
                continue;
            }

            text.Append(NewLine);

            text.Append($"{item.ClassName} · {item.InstanceCount} Instances · {LayoutText.Hex(item.Size)} Bytes");

            if (item.Origins.Count > 0)
            {
                text.Append($" · Reached From {string.Join(Separator, item.Origins.Take(MaximumOrigins))}");
            }

            text.Append(NewLine);

            foreach (var row in rows)
            {
                text.Append(GetRow(row, item.Slots.GetValueOrDefault(row.Offset)));

                text.Append(NewLine);
            }
        }

        return text.ToString();
    }

    private static string GetRow(FieldComparison row, SlotEvidence? slot)
    {
        var inferred = row.Inferred;

        var name = row.Existing is { } existing
            ? existing.Name + (inferred is null || inferred.Name == existing.Name ? string.Empty : $" ({inferred.Name})")
            : inferred!.Name;

        var layoutFieldType = row.Existing is { } field ? LayoutText.GetFieldType(field) : null;

        var fieldType = layoutFieldType is not null
            ? layoutFieldType + (inferred is null || inferred.LayoutFieldType == layoutFieldType
                                     ? string.Empty
                                     : $" -> {inferred.LayoutFieldType}")
            : inferred!.LayoutFieldType;

        var details = new List<string>();

        if (row.DeclaredIn is { } declaredIn && declaredIn != FieldInferrer.GetStructureName(row.ClassName))
        {
            details.Add($"From {declaredIn}");
        }
        else if (inferred?.DeclaredIn is { } constructedIn && constructedIn != row.ClassName)
        {
            details.Add($"Set By {constructedIn} Constructor");
        }

        if (inferred is not null)
        {
            details.Add(inferred.Evidence);

            details.Add(string.Join(Separator, inferred.Writers.Take(MaximumWriters)));
        }

        if (slot is { Readers.Count: > 0 })
        {
            var readers = slot.Readers.OrderByDescending(r => r.Value).Select(r => r.Key).Take(MaximumReaders);

            details.Add($"Read By {string.Join(Separator, readers)}");
        }

        if (slot is { ReadSizes.Count: > 0 })
        {
            var sizes = slot.ReadSizes.OrderByDescending(s => s.Value).Select(s => $"{s.Key.Size} Bytes At {LayoutText.Hex(s.Key.Offset)}");

            details.Add($"Read As {string.Join(Separator, sizes)}");
        }

        if (row.Note.Length > 0)
        {
            details.Add(row.Note);
        }

        var confidence = inferred?.Confidence.GetDescription() ?? string.Empty;

        return $"  {LayoutText.Hex(row.Offset),-OffsetWidth}{row.Status.GetDescription(),-StatusWidth}{name,-NameWidth} "
               + $"{fieldType,-FieldTypeWidth} {confidence,-ConfidenceWidth}{string.Join(" | ", details.Where(d => d.Length > 0))}";
    }

    private static string GetMatchRow(MatchComparison row)
    {
        var found = row.Found;

        var fieldType = $"{found.LayoutFieldType} ({found.Size})";

        var details = new List<string> { found.Evidence, string.Join(Separator, found.Writers.Take(MaximumWriters)), row.Note };

        if (row.DeclaredIn is { } declaredIn && declaredIn != FieldInferrer.GetStructureName(found.ClassName))
        {
            details.Insert(0, $"From {declaredIn}");
        }

        if (row.IsEmbedded)
        {
            details.Insert(0, $"{row.Structure} {LayoutText.Hex(row.Offset)}");
        }

        return $"    {LayoutText.Hex(found.Offset),-OffsetWidth}{row.Status.GetDescription(),-StatusWidth}{found.Name,-NameWidth} "
               + $"{fieldType,-FieldTypeWidth} {found.Confidence.GetDescription(),-ConfidenceWidth}"
               + string.Join(" | ", details.Where(d => d.Length > 0));
    }

    private static string GetCandidates(LayoutEvidence evidence,
                                        List<FieldComparison> comparisons,
                                        List<BaseComparison> bases,
                                        List<MatchComparison> matches)
    {
        var text = new StringBuilder();

        text.Append($"# Candidate lines for {evidence.Layout.Name}, inferred from {string.Join(Separator, evidence.Traces)}{NewLine}");

        text.Append($"# Review each line before copying it into the layout file. Conflicts are left commented out, and numbers are only"
                    + $" in the report.{NewLine}");

        var matched = AppendMatches(text, matches);

        var written = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in bases.Where(b => b.Status != FieldStatus.Confirmed))
        {
            var className = FieldInferrer.GetStructureName(item.ClassName);

            var baseName = FieldInferrer.GetStructureName(item.BaseName);

            var lines = new List<string> { $"Base|{className}|{baseName}" };

            if (item.LayoutBase is { } layoutBase && layoutBase != baseName)
            {
                lines.Add($"Base|{baseName}|{layoutBase}");
            }

            var declared = item.LayoutBase ?? "None";

            text.Append($"# {item.Status.GetDescription()}: constructed after {item.BaseName}, layout base {declared}{NewLine}");

            foreach (var line in lines.Where(written.Add))
            {
                text.Append(item.Status == FieldStatus.Conflict ? $"# {line}{NewLine}" : $"{line}{NewLine}");
            }
        }

        var rows = comparisons.Where(c => CandidateStatuses.Contains(c.Status) && c.Inferred is not null)
                              .Where(c => c.Inferred!.Confidence != InferenceConfidence.Low)
                              .Where(c => !UnnamedValueTypes.Contains(c.Inferred!.ValueType))
                              .Select(c => (ClassName: FieldInferrer.GetStructureName(c.Inferred!.DeclaredIn ?? c.ClassName), Row: c))
                              .GroupBy(r => (r.ClassName, r.Row.Offset))
                              .Select(g => g.OrderByDescending(r => r.Row.Inferred!.Confidence)
                                            .ThenByDescending(r => r.Row.Inferred!.InstanceCount)
                                            .First())
                              .OrderBy(r => r.ClassName, StringComparer.Ordinal)
                              .ThenBy(r => r.Row.Offset);

        foreach (var (className, row) in rows.Where(r => !matched.Contains((r.ClassName, r.Row.Offset))))
        {
            var inferred = row.Inferred!;

            var name = row.Existing?.Name ?? inferred.Name;

            var writers = string.Join(",", inferred.Writers.Take(MaximumWriters));

            var line = $"{className}|{name}|{LayoutText.Hex(row.Offset)}|8|{inferred.LayoutFieldType}||{writers}";

            text.Append($"# {row.Status.GetDescription()}, {inferred.Confidence.GetDescription()}: {inferred.Evidence}{NewLine}");

            text.Append(row.Status == FieldStatus.Conflict ? $"# {line}{NewLine}" : $"{line}{NewLine}");
        }

        return text.ToString();
    }

    private static HashSet<(string ClassName, int Offset)> AppendMatches(StringBuilder text, List<MatchComparison> matches)
    {
        var rows = matches.Where(m => m.Status != FieldStatus.Confirmed)
                          .Select(m => (ClassName: GetCandidateClass(m), Row: m))
                          .GroupBy(r => (r.ClassName, r.Row.Offset))
                          .Select(g => g.OrderByDescending(r => r.Row.Found.Confidence)
                                        .ThenByDescending(r => r.Row.Found.InstanceCount)
                                        .First())
                          .OrderBy(r => r.ClassName, StringComparer.Ordinal)
                          .ThenBy(r => r.Row.Offset)
                          .ToList();

        if (rows.Count > 0)
        {
            text.Append($"# Known values and plan attributes found in the trace{NewLine}");
        }

        foreach (var (className, row) in rows)
        {
            var found = row.Found;

            var writers = string.Join(",", found.Writers.Take(MaximumWriters));

            var line = $"{className}|{found.Name}|{LayoutText.Hex(row.Offset)}|{found.Size}|{found.LayoutFieldType}||{writers}";

            var note = row.Note.Length > 0 ? $", {row.Note}" : string.Empty;

            text.Append($"# {row.Status.GetDescription()}, {found.Confidence.GetDescription()}: {found.Evidence}{note}{NewLine}");

            text.Append(row.Status == FieldStatus.Conflict ? $"# {line}{NewLine}" : $"{line}{NewLine}");
        }

        return [.. rows.Select(r => (r.ClassName, r.Row.Offset))];
    }

    private static string GetCandidateClass(MatchComparison row)
        => row.IsEmbedded ? row.Structure : FieldInferrer.GetStructureName(row.Found.DeclaredIn ?? row.Found.ClassName);

    private static bool IsInLayout(LayoutEvidence evidence, string className)
        => evidence.Layout.GetFields(FieldInferrer.GetStructureName(className)).Count > 0;
}
