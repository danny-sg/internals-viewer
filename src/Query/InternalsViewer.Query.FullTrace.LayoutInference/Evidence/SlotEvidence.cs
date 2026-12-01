using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class SlotEvidence(int offset)
{
    private const int MaximumSamples = 6;

    public int Offset { get; } = offset;

    public int InstanceCount { get; set; }

    public Dictionary<ObservedValueType, int> ValueTypeCounts { get; } = [];

    public Dictionary<string, int> Targets { get; } = new(StringComparer.Ordinal);

    public SortedSet<int> TargetOffsets { get; } = [];

    public Dictionary<string, int> Elements { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> Writers { get; } = new(StringComparer.Ordinal);

    public List<string> Texts { get; } = [];

    public List<ulong> Numbers { get; } = [];

    public List<string> Sites { get; } = [];

    public SortedSet<string> Followed { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> Interfaces { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> Chains { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> FirstWriters { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> Readers { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> SoleReaders { get; } = new(StringComparer.Ordinal);

    public Dictionary<(int Offset, int Size), int> ReadSizes { get; } = [];

    public int GetCount(ObservedValueType valueType) => ValueTypeCounts.GetValueOrDefault(valueType);

    public void AddWriter(string writer) => Writers[writer] = Writers.GetValueOrDefault(writer) + 1;

    public void AddFirstWriter(string writer) => FirstWriters[writer] = FirstWriters.GetValueOrDefault(writer) + 1;

    public void AddReader(string reader) => Readers[reader] = Readers.GetValueOrDefault(reader) + 1;

    public void AddSoleReader(string reader) => SoleReaders[reader] = SoleReaders.GetValueOrDefault(reader) + 1;

    public void AddReadSize(int offset, int size) => ReadSizes[(offset, size)] = ReadSizes.GetValueOrDefault((offset, size)) + 1;

    public void AddChain(string chain) => Chains[chain] = Chains.GetValueOrDefault(chain) + 1;

    public void Add(ValueObservation observation)
    {
        ValueTypeCounts[observation.ValueType] = GetCount(observation.ValueType) + 1;

        if (observation.Interface is { } face)
        {
            Interfaces[face] = Interfaces.GetValueOrDefault(face) + 1;
        }

        switch (observation.ValueType)
        {
            case ObservedValueType.Object or ObservedValueType.VirtualTable when observation.ClassName is { } className:
                Targets[className] = Targets.GetValueOrDefault(className) + 1;

                TargetOffsets.Add(observation.Offset);
                break;

            case ObservedValueType.List:
                foreach (var element in observation.Elements ?? [])
                {
                    Elements[element] = Elements.GetValueOrDefault(element) + 1;
                }

                break;

            case ObservedValueType.Text:
                AddSample(Texts, observation.Text!);
                break;

            case ObservedValueType.Self or ObservedValueType.Owner:
                TargetOffsets.Add(observation.Offset);
                break;

            case ObservedValueType.Number or ObservedValueType.Address:
                AddSample(Numbers, observation.Number);
                break;

            case ObservedValueType.Block when observation.Site is { } site:
                AddSample(Sites, site);
                break;
        }
    }

    private static void AddSample<T>(List<T> samples, T value)
    {
        if (samples.Count < MaximumSamples && !samples.Contains(value))
        {
            samples.Add(value);
        }
    }
}
