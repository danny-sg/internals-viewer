using InternalsViewer.Query.FullTrace.LayoutInference.Known;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal sealed class ProbeMetadata
{
    private const char ReferenceStart = '{';

    private const char ReferenceEnd = '}';

    private const string ProbeSource = "Probe ";

    public List<KnownValue> Values { get; } = [];

    private Dictionary<string, string> References { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void AddValue(string name, string value, string source)
    {
        if (KnownValue.Parse(name, value, null, source) is { } known && Values.TrueForAll(v => v != known))
        {
            Values.Add(known);
        }
    }

    public void AddReference(string reference, string value) => References.TryAdd(reference, value);

    public List<KnownValue> Resolve(Probe probe)
    {
        var values = new List<KnownValue>();

        foreach (var find in probe.Finds)
        {
            var text = find.Value;

            if (text.Length > 1 && text[0] == ReferenceStart && text[^1] == ReferenceEnd)
            {
                var reference = text[1..^1].Trim();

                text = References.TryGetValue(reference, out var found)
                    ? found
                    : throw new ProbeException($"Probe {probe.Name} refers to {reference}, which the database does not have. It has "
                                               + string.Join(", ", References.Keys.Order(StringComparer.Ordinal)));
            }

            var value = KnownValue.Parse(find.Name, text, find.ClassPattern, ProbeSource + probe.Name)
                        ?? throw new ProbeException($"Probe {probe.Name} looks for {find.Value}, which is not a number, page or text");

            values.Add(value);
        }

        values.AddRange(Values);

        return values;
    }
}
