using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.LayoutInference.Comparison;
using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Output;

internal static class EvidenceWriter
{
    private const string EvidenceExtension = ".evidence.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly UTF8Encoding TextEncoding = new(false);

    public static string Write(string output,
                               LayoutEvidence evidence,
                               List<FieldComparison> comparisons,
                               List<BaseComparison> bases,
                               List<MatchComparison> matches,
                               Func<ClassEvidence, IReadOnlyList<string>> getChain)
    {
        var path = Path.Combine(output, evidence.Layout.Name + EvidenceExtension);

        var byClass = comparisons.ToLookup(c => c.ClassName);

        var classes = evidence.Classes.Values.Select(c => GetClass(evidence, c, byClass[c.ClassName], getChain(c)));

        var document = new EvidenceDocument(evidence.Layout.Name,
                                            evidence.Traces,
                                            [.. bases.Select(GetBase)],
                                            [.. matches.OrderBy(m => m.Found.ClassName, StringComparer.Ordinal)
                                                       .ThenBy(m => m.Found.Offset)
                                                       .Select(GetMatch)],
                                            [.. classes]);

        File.WriteAllText(path, JsonSerializer.Serialize(document, Options), TextEncoding);

        return path;
    }

    private static EvidenceBase GetBase(BaseComparison item)
        => new(item.ClassName, item.BaseName, item.LayoutBase, item.Status.GetDescription(), item.InstanceCount);

    private static EvidenceMatch GetMatch(MatchComparison row)
    {
        var found = row.Found;

        var existing = row.Existing is { } field
            ? new EvidenceLayoutField(field.Name, LayoutText.GetFieldType(field), row.DeclaredIn, field.Writers)
            : null;

        return new EvidenceMatch(found.ClassName,
                                 FieldInferrer.GetStructureName(found.ClassName),
                                 LayoutText.Hex(found.Offset),
                                 row.IsEmbedded ? row.Structure : null,
                                 row.IsEmbedded ? LayoutText.Hex(row.Offset) : null,
                                 found.Size,
                                 row.Status.GetDescription(),
                                 existing,
                                 found.Name,
                                 found.LayoutFieldType,
                                 found.ValueType.GetDescription(),
                                 found.Values,
                                 found.Sources,
                                 found.Confidence.GetDescription(),
                                 found.InstanceCount,
                                 found.Writers,
                                 found.Evidence,
                                 found.DeclaredIn,
                                 row.Note.Length > 0 ? row.Note : null);
    }

    private static EvidenceClass GetClass(LayoutEvidence evidence,
                                          ClassEvidence item,
                                          IEnumerable<FieldComparison> comparisons,
                                          IReadOnlyList<string> chain)
    {
        var structure = FieldInferrer.GetStructureName(item.ClassName);

        return new EvidenceClass(item.ClassName,
                                 structure,
                                 evidence.Layout.GetFields(structure).Count > 0,
                                 item.InstanceCount,
                                 LayoutText.Hex(item.Size),
                                 [.. item.Origins],
                                 chain,
                                 [.. comparisons.OrderBy(c => c.Offset).Select(c => GetField(c, item.Slots.GetValueOrDefault(c.Offset)))]);
    }

    private static EvidenceField GetField(FieldComparison row, SlotEvidence? slot)
    {
        var existing = row.Existing is { } field
            ? new EvidenceLayoutField(field.Name, LayoutText.GetFieldType(field), row.DeclaredIn, field.Writers)
            : null;

        var inferred = row.Inferred is { } found
            ? new EvidenceInferredField(found.Name,
                                        found.LayoutFieldType,
                                        found.ValueType.GetDescription(),
                                        found.Target,
                                        found.Confidence.GetDescription(),
                                        found.InstanceCount,
                                        found.Writers,
                                        found.Evidence,
                                        found.Interface,
                                        found.DeclaredIn)
            : null;

        var readers = slot is { Readers.Count: > 0 }
            ? slot.Readers.OrderByDescending(r => r.Value).Select(r => r.Key).ToList()
            : null;

        var readSizes = slot is { ReadSizes.Count: > 0 }
            ? slot.ReadSizes.OrderByDescending(s => s.Value)
                            .Select(s => new EvidenceReadSize(LayoutText.Hex(s.Key.Offset), s.Key.Size, s.Value))
                            .ToList()
            : null;

        var note = row.Note.Length > 0 ? row.Note : null;

        return new EvidenceField(LayoutText.Hex(row.Offset), row.Status.GetDescription(), existing, inferred, readers, readSizes, note);
    }

    private sealed record EvidenceDocument(string Layout,
                                           IReadOnlyList<string> Traces,
                                           IReadOnlyList<EvidenceBase> Bases,
                                           IReadOnlyList<EvidenceMatch> Matches,
                                           IReadOnlyList<EvidenceClass> Classes);

    private sealed record EvidenceBase(string Class, string Base, string? LayoutBase, string Status, int Instances);

    private sealed record EvidenceMatch(string Class,
                                        string Structure,
                                        string Offset,
                                        string? EmbeddedIn,
                                        string? EmbeddedOffset,
                                        int Size,
                                        string Status,
                                        EvidenceLayoutField? Layout,
                                        string Name,
                                        string FieldType,
                                        string Value,
                                        IReadOnlyList<string> Values,
                                        IReadOnlyList<string> Sources,
                                        string Confidence,
                                        int Instances,
                                        IReadOnlyList<string> Writers,
                                        string Evidence,
                                        string? DeclaredIn,
                                        string? Note);

    private sealed record EvidenceClass(string Class,
                                        string Structure,
                                        bool InLayout,
                                        int Instances,
                                        string Size,
                                        IReadOnlyList<string> Origins,
                                        IReadOnlyList<string> Chain,
                                        IReadOnlyList<EvidenceField> Fields);

    private sealed record EvidenceField(string Offset,
                                        string Status,
                                        EvidenceLayoutField? Layout,
                                        EvidenceInferredField? Inferred,
                                        IReadOnlyList<string>? Readers,
                                        IReadOnlyList<EvidenceReadSize>? ReadSizes,
                                        string? Note);

    private sealed record EvidenceReadSize(string Offset, int Size, int Count);

    private sealed record EvidenceLayoutField(string Name, string FieldType, string? DeclaredIn, IReadOnlyList<string> Writers);

    private sealed record EvidenceInferredField(string Name,
                                                string FieldType,
                                                string Value,
                                                string? Target,
                                                string Confidence,
                                                int Instances,
                                                IReadOnlyList<string> Writers,
                                                string Evidence,
                                                string? Interface,
                                                string? DeclaredIn);
}
