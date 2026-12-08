using System.Buffers.Binary;
using System.Globalization;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Output;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Inference;

internal sealed class PlanAttributeInferrer(InferenceDefinition definition, LayoutEvidence evidence, FieldInferrer inferrer)
{
    private const int MaximumSize = 0x1000;

    private const int PointerSize = sizeof(ulong);

    private const int BitCount = 8;

    private const int ConfidentInstances = 3;

    private const int MaximumFunctions = 3;

    private const int BooleanValueCount = 2;

    private const string Separator = ", ";

    private const string TrueText = "true";

    private const string FalseText = "false";

    private const string YesName = "Yes";

    private const string NoName = "No";

    private const string SetText = "Set";

    private const string ClearText = "Clear";

    private const string BitmapFormat = "{0:byte:bitmap}";

    private const string MergedReadText = "In A Merged Read";

    private static readonly int[] Widths = [sizeof(long), sizeof(int), sizeof(short)];

    private static readonly char[] ReservedCharacters = [';', '=', '[', ']', '{', '}', '|'];

    private static readonly string[] ChoiceConverters = [":names[", ":enum[", ":flags[", ":bitmap"];

    public List<MatchedField> Infer()
    {
        var found = evidence.PlanNodeClasses.Values.SelectMany(FindClass).ToList();

        return [.. found.GroupBy(c => (c.ClassName, c.Offset, c.Bit))
                        .Select(g => GetMatchedField([.. g.OrderByDescending(c => c.InstanceCount)
                                                          .ThenBy(c => c.Attribute, StringComparer.Ordinal)],
                                                     found))];
    }

    private IEnumerable<Correlation> FindClass(PlanNodeClassEvidence item)
    {
        var skipped = GetSkippedMask(item.ClassName);

        var attributes = item.Instances.SelectMany(i => i.Node.Attributes.Keys).Distinct().Order(StringComparer.Ordinal).ToList();

        foreach (var attribute in attributes)
        {
            List<Sample> samples = [.. item.Instances.Where(i => i.Node.Attributes.ContainsKey(attribute))
                                                     .Select(i => new Sample(i, i.Node.Attributes[attribute]))];

            if (Filter(samples).Count == 0)
            {
                continue;
            }

            foreach (var correlation in Correlate(item, skipped, attribute, samples))
            {
                yield return correlation;
            }
        }
    }

    private IEnumerable<Correlation> Correlate(PlanNodeClassEvidence item, bool[] skipped, string attribute, List<Sample> samples)
    {
        var size = Math.Min(samples.Max(s => s.Instance.Data.Length), MaximumSize);

        var agreeing = new SortedSet<int>();

        for (var offset = 0; offset < size; offset++)
        {
            if (skipped[offset] || GetKnownSamples(samples, offset, 1) is not { Count: > 0 } known)
            {
                continue;
            }

            var position = offset;

            if (IsMapping(known, s => s.Instance.Data[position]))
            {
                agreeing.Add(offset);

                continue;
            }

            if (known.Select(s => s.Value).Distinct().Count() != BooleanValueCount)
            {
                continue;
            }

            for (var bit = 0; bit < BitCount; bit++)
            {
                var shift = bit;

                if (IsMapping(known, s => s.Instance.Data[position] >> shift & 1))
                {
                    yield return GetCorrelation(item.ClassName, attribute, offset, 1, bit, known, s => s.Instance.Data[position] >> shift & 1);
                }
            }
        }

        var used = new HashSet<int>();

        foreach (var offset in agreeing.Where(o => !used.Contains(o)))
        {
            var (width, known) = GetWidth(item, samples, agreeing, offset);

            for (var index = 0; index < width; index++)
            {
                used.Add(offset + index);
            }

            yield return GetCorrelation(item.ClassName, attribute, offset, width, null, known, s => ReadSigned(s.Instance.Data, offset, width));
        }
    }

    private (int Width, List<Sample> Known) GetWidth(PlanNodeClassEvidence item, List<Sample> samples, SortedSet<int> agreeing, int offset)
    {
        var merged = Array.Find(Widths, w => offset % w == 0 && Enumerable.Range(offset, w).All(agreeing.Contains));

        var read = item.Reads.Where(r => r is { IsExact: true } && r.Offset == offset && Widths.Contains(r.Length) && offset % r.Length == 0)
                             .GroupBy(r => r.Length)
                             .OrderByDescending(g => g.Count())
                             .Select(g => g.Key)
                             .FirstOrDefault();

        foreach (var width in new[] { Math.Max(merged, read), merged }.Where(w => w > 1).Distinct())
        {
            if (GetKnownSamples(samples, offset, width) is { Count: > 0 } known
                && IsMapping(known, s => ReadSigned(s.Instance.Data, offset, width)))
            {
                return (width, known);
            }
        }

        return (1, GetKnownSamples(samples, offset, 1));
    }

    private List<Sample> GetKnownSamples(List<Sample> samples, int offset, int width)
        => Filter([.. samples.Where(s => KnownValueMatcher.IsKnown(s.Instance.Known, offset, width))]);

    private List<Sample> Filter(List<Sample> samples)
    {
        List<Sample> kept = [.. samples.GroupBy(s => s.Value, StringComparer.Ordinal)
                                       .Where(g => g.Select(s => s.Instance.Trace).Distinct().Count() >= definition.PlanMinimumTraces)
                                       .SelectMany(g => g)];

        return kept.Select(s => s.Value).Distinct().Count() >= BooleanValueCount ? kept : [];
    }

    private static bool IsMapping(List<Sample> samples, Func<Sample, long> read)
    {
        var forward = new Dictionary<string, long>(StringComparer.Ordinal);

        var backward = new Dictionary<long, string>();

        foreach (var sample in samples)
        {
            var raw = read(sample);

            if ((forward.TryGetValue(sample.Value, out var held) && held != raw)
                || (backward.TryGetValue(raw, out var value) && value != sample.Value))
            {
                return false;
            }

            forward[sample.Value] = raw;

            backward[raw] = sample.Value;
        }

        return true;
    }

    private bool[] GetSkippedMask(string className)
    {
        var skipped = new bool[MaximumSize];

        foreach (var field in evidence.Layout.GetFields(FieldInferrer.GetStructureName(className)).Where(IsSettled))
        {
            for (var offset = field.Offset; offset < Math.Min(field.Offset + field.Length, MaximumSize); offset++)
            {
                skipped[offset] = true;
            }
        }

        if (evidence.Classes.GetValueOrDefault(className) is not { } item)
        {
            return skipped;
        }

        foreach (var slot in item.Slots.Values.Where(IsPointerSlot))
        {
            for (var offset = slot.Offset; offset < Math.Min(slot.Offset + PointerSize, MaximumSize); offset++)
            {
                skipped[offset] = true;
            }
        }

        return skipped;
    }

    private static bool IsSettled(MemoryField field)
        => field.Structure is null
           && field.Decoder is null
           && !(field.Format?.Text is { } text && ChoiceConverters.Any(c => text.Contains(c, StringComparison.Ordinal)));

    private static bool IsPointerSlot(SlotEvidence slot)
        => slot.ValueTypeCounts.Where(k => k.Key != ObservedValueType.Null).ToList() is { Count: > 0 } observed
           && observed.MaxBy(k => k.Value).Key != ObservedValueType.Number;

    private static long ReadSigned(byte[] data, int offset, int width) => width switch
    {
        sizeof(long) => BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(offset)),
        sizeof(int) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset)),
        sizeof(short) => BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset)),
        _ => data[offset]
    };

    private static Correlation GetCorrelation(string className,
                                              string attribute,
                                              int offset,
                                              int size,
                                              int? bit,
                                              List<Sample> samples,
                                              Func<Sample, long> read)
    {
        List<CorrelatedValue> values = [.. samples.GroupBy(s => s.Value, StringComparer.Ordinal)
                                                  .Select(g => new CorrelatedValue(g.Key, read(g.First()), g.Count()))
                                                  .OrderBy(v => v.Raw)];

        return new Correlation(className,
                               attribute,
                               offset,
                               size,
                               bit,
                               values,
                               samples.Count,
                               [.. samples.Select(s => s.Instance.Trace).Distinct().Order(StringComparer.Ordinal)]);
    }

    private MatchedField GetMatchedField(List<Correlation> group, List<Correlation> all)
    {
        var primary = group[0];

        var item = evidence.PlanNodeClasses[primary.ClassName];

        var others = group.Skip(1).Select(c => GetName(c.Attribute)).ToList();

        var details = new List<string> { GetAgreement(primary) };

        if (others.Count > 0)
        {
            details.Add($"Also Agrees With {string.Join(Separator, others)}");
        }

        var readers = GetFunctions(item.Reads, primary);

        if (readers.Count > 0)
        {
            details.Add($"Read By {string.Join(Separator, readers.Take(MaximumFunctions))}");
        }

        details.AddRange(GetLinks(primary, all, item));

        var confidence = others.Count == 0 && primary.Values.TrueForAll(v => v.InstanceCount >= ConfidentInstances)
            ? InferenceConfidence.High
            : InferenceConfidence.Medium;

        var declaredIn = evidence.Classes.TryGetValue(primary.ClassName, out var classEvidence)
            ? inferrer.GetDeclaringClass(classEvidence, primary.Offset)
            : null;

        return new MatchedField(primary.ClassName,
                                primary.Offset,
                                primary.Size,
                                KnownValueType.Attribute,
                                GetName(primary.Attribute),
                                confidence,
                                primary.InstanceCount,
                                [.. primary.Values.Select(v => $"{GetValueName(v.Value)} = {GetRawText(primary, v)}")],
                                primary.Traces,
                                GetFunctions(item.Writes, primary),
                                string.Join(Separator, details),
                                declaredIn,
                                primary.Bit is null ? GetFormat(primary) : BitmapFormat);
    }

    private string GetAgreement(Correlation correlation)
    {
        var bit = correlation.Bit is { } index ? $"Bit {index.ToString(CultureInfo.InvariantCulture)} " : string.Empty;

        var values = correlation.Values.Select(v => $"{GetValueName(v.Value)} = {GetRawText(correlation, v)} "
                                                    + $"({v.InstanceCount.ToString(CultureInfo.InvariantCulture)})");

        return $"{bit}Agrees With {GetName(correlation.Attribute)} In {correlation.InstanceCount.ToString(CultureInfo.InvariantCulture)} "
               + $"Instances From {correlation.Traces.Count.ToString(CultureInfo.InvariantCulture)} Traces: {string.Join(Separator, values)}";
    }

    private static string GetRawText(Correlation correlation, CorrelatedValue value)
        => correlation.Bit is null ? value.Raw.ToString(CultureInfo.InvariantCulture) : value.Raw == 0 ? ClearText : SetText;

    private static List<string> GetFunctions(HashSet<FieldAccess> accesses, Correlation correlation)
        => [.. accesses.Where(a => a.Covers(correlation.Offset, correlation.Size))
                       .Select(a => a.Function)
                       .Distinct()
                       .Order(StringComparer.Ordinal)];

    private IEnumerable<string> GetLinks(Correlation correlation, List<Correlation> all, PlanNodeClassEvidence item)
    {
        var readers = GetReaders(item.Reads, correlation);

        var writers = GetFunctions(item.Writes, correlation);

        var others = all.Where(c => c.Attribute == correlation.Attribute && c.ClassName != correlation.ClassName)
                        .OrderBy(c => c.ClassName, StringComparer.Ordinal)
                        .ThenBy(c => c.Offset);

        foreach (var other in others)
        {
            var target = evidence.PlanNodeClasses[other.ClassName];

            var location = $"{other.ClassName} {LayoutText.Hex(other.Offset)}";

            if (GetLink(GetFunctions(target.Writes, other), readers) is { } passedTo)
            {
                yield return $"Passed To {location} By {passedTo}";
            }

            if (GetLink(writers, GetReaders(target.Reads, other)) is { } passedFrom)
            {
                yield return $"Passed From {location} By {passedFrom}";
            }
        }
    }

    private static Dictionary<string, bool> GetReaders(HashSet<FieldAccess> reads, Correlation correlation)
    {
        var readers = new Dictionary<string, bool>(StringComparer.Ordinal);

        foreach (var read in reads)
        {
            var isCovered = read.Covers(correlation.Offset, correlation.Size);

            if (isCovered || read.Spans(correlation.Offset, correlation.Size))
            {
                readers[read.Function] = isCovered || readers.GetValueOrDefault(read.Function);
            }
        }

        return readers;
    }

    private static string? GetLink(List<string> writers, Dictionary<string, bool> readers)
        => writers.Where(readers.ContainsKey)
                  .OrderByDescending(f => readers[f])
                  .Select(f => readers[f] ? f : $"{f} {MergedReadText}")
                  .FirstOrDefault();

    private string GetFormat(Correlation correlation)
    {
        var reader = correlation.Size switch
        {
            sizeof(long) => "long",
            sizeof(int) => "int",
            sizeof(short) => "short",
            _ => "byte"
        };

        var names = correlation.Values.Select(v => (v.Raw, Name: GetValueName(v.Value))).ToList();

        return names.Exists(n => n.Name.IndexOfAny(ReservedCharacters) >= 0)
            ? $"{{0:{reader}}}"
            : $"{{0:{reader}:names[{string.Join(';', names.Select(n => $"{n.Raw.ToString(CultureInfo.InvariantCulture)}={n.Name}"))}]}}";
    }

    private string GetName(string attribute) => definition.Expand(InferenceDefinition.GetWords(attribute));

    private string GetValueName(string value)
    {
        if (string.Equals(value, TrueText, StringComparison.OrdinalIgnoreCase))
        {
            return YesName;
        }

        if (string.Equals(value, FalseText, StringComparison.OrdinalIgnoreCase))
        {
            return NoName;
        }

        return value.Any(char.IsLower)
            ? definition.Expand(InferenceDefinition.GetWords(value))
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.ToLowerInvariant());
    }

    private readonly record struct Sample(PlanNodeInstance Instance, string Value);

    private sealed record CorrelatedValue(string Value, long Raw, int InstanceCount);

    private sealed record Correlation(string ClassName,
                                      string Attribute,
                                      int Offset,
                                      int Size,
                                      int? Bit,
                                      List<CorrelatedValue> Values,
                                      int InstanceCount,
                                      List<string> Traces);
}
