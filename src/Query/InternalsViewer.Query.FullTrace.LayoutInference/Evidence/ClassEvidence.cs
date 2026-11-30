using InternalsViewer.Query.FullTrace.LayoutInference.Known;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class ClassEvidence(string className)
{
    public string ClassName { get; } = className;

    public int InstanceCount { get; set; }

    public int Size { get; set; }

    public SortedSet<string> Origins { get; } = new(StringComparer.Ordinal);

    public SortedDictionary<int, SlotEvidence> Slots { get; } = [];

    public Dictionary<(int Offset, int Size, string Name), MatchEvidence> Matches { get; } = [];

    public MatchEvidence GetMatch(int offset, int size, KnownValue value)
    {
        if (!Matches.TryGetValue((offset, size, value.Name), out var match))
        {
            match = new MatchEvidence(offset, size, value.Name, value.ValueType);

            Matches[(offset, size, value.Name)] = match;
        }

        return match;
    }

    public SlotEvidence GetSlot(int offset)
    {
        if (!Slots.TryGetValue(offset, out var slot))
        {
            slot = new SlotEvidence(offset);

            Slots[offset] = slot;
        }

        return slot;
    }
}
