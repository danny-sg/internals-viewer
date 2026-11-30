using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class MatchEvidence(int offset, int size, string name, KnownValueType valueType)
{
    private const int MaximumSamples = 4;

    public int Offset { get; } = offset;

    public int Size { get; } = size;

    public string Name { get; } = name;

    public KnownValueType ValueType { get; } = valueType;

    public int InstanceCount { get; set; }

    public int ChangedCount { get; set; }

    public int NarrowedCount { get; set; }

    public SortedSet<string> Values { get; } = new(StringComparer.Ordinal);

    public SortedSet<string> Sources { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> Writers { get; } = new(StringComparer.Ordinal);

    public List<ulong> LaterValues { get; } = [];

    public List<ulong> UpperValues { get; } = [];

    public void AddWriter(string writer) => Writers[writer] = Writers.GetValueOrDefault(writer) + 1;

    public void AddLaterValue(ulong value) => AddSample(LaterValues, value);

    public void AddUpperValue(ulong value) => AddSample(UpperValues, value);

    private static void AddSample(List<ulong> samples, ulong value)
    {
        if (samples.Count < MaximumSamples && !samples.Contains(value))
        {
            samples.Add(value);
        }
    }
}
