using System.Globalization;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class EvidenceCollector(TraceResult result,
                                        InferenceDefinition definition,
                                        LayoutEvidence evidence,
                                        IReadOnlyList<KnownValue> knownValues)
{
    public const string ChainSeparator = " > ";

    private const int MaximumInstances = 48;

    private const int MaximumSize = 0x1000;

    private const int MaximumDepth = 3;

    private const int MaximumSamples = 8;

    private const int PointerSize = sizeof(ulong);

    private const int NarrowSize = KnownValueMatcher.NarrowSize;

    private const int UpperShift = 32;

    private const int NoBlock = -1;

    private MemoryHistoryStore Store => result.MemoryHistory;

    private ValueClassifier Classifier { get; } = new(result);

    private KnownValueMatcher Matcher => field ??= new KnownValueMatcher(knownValues, Classifier.IsHeapAddress);

    private List<(int Size, KnownValue Value)> Found { get; } = [];

    private Dictionary<int, string?> Functions { get; } = [];

    private Dictionary<(string Structure, int Offset), string> FollowedNames { get; } = [];

    private Dictionary<string, int> Instances { get; } = new(StringComparer.Ordinal);

    private HashSet<int> Visited { get; } = [];

    private Queue<(int Block, string ClassName, int Owner, int Depth, string Origin)> Pending { get; } = [];

    public void Collect(string traceName)
    {
        evidence.Traces.Add(traceName);

        for (var block = 0; block < Store.Blocks.Count; block++)
        {
            if (Store.Blocks[block].WriteCount > 0 && Classifier.GetBlockClass(block) is { } className)
            {
                Pending.Enqueue((block, className, NoBlock, 0, string.Empty));
            }
        }

        while (Pending.TryDequeue(out var next))
        {
            var count = Instances.GetValueOrDefault(next.ClassName);

            if (count >= MaximumInstances || !Visited.Add(next.Block))
            {
                continue;
            }

            Instances[next.ClassName] = count + 1;

            var item = evidence.GetClass(next.ClassName);

            if (next.Origin.Length > 0)
            {
                item.Origins.Add(next.Origin);
            }

            CollectInstance(next.Block, item, next.Owner, next.Depth);
        }
    }

    private void CollectInstance(int block, ClassEvidence item, int owner, int depth)
    {
        var size = Store.Blocks[block].Size;

        var limit = Math.Min(size, MaximumSize);

        item.InstanceCount++;

        item.Size = Math.Max(item.Size, size);

        var data = new byte[size];

        var known = new bool[size];

        var written = new HashSet<int>();

        var samples = new Dictionary<int, (ulong Value, int Count)>();

        var chains = new Dictionary<int, List<string>>();

        var closed = new HashSet<int>();

        var structure = FieldInferrer.GetStructureName(item.ClassName);

        var counted = new HashSet<(int, int, string)>();

        var tracked = new List<TrackedMatch>();

        foreach (var write in Store.GetWrites(block))
        {
            if (write.Offset + write.Length > size)
            {
                continue;
            }

            Store.Apply(write, data, known);

            if (write.Type == MemoryHistoryAccessType.Read)
            {
                continue;
            }

            var writer = GetFunction(write.ReplayNodeIndex);

            if (!Matcher.IsEmpty)
            {
                CheckLaterValues(tracked, write.Offset, write.Length, data, known);

                Match(item, structure, write.Offset, write.Length, data, known, writer, counted, tracked);
            }

            for (var offset = write.Offset / PointerSize * PointerSize;
                 offset < write.Offset + write.Length && offset + PointerSize <= limit;
                 offset += PointerSize)
            {
                var slot = item.GetSlot(offset);

                if (written.Add(offset))
                {
                    slot.InstanceCount++;

                    if (writer is not null)
                    {
                        slot.AddFirstWriter(writer);
                    }
                }

                if (writer is not null)
                {
                    slot.AddWriter(writer);
                }

                if (known.AsSpan(offset, PointerSize).ContainsAnyExcept(true))
                {
                    continue;
                }

                var value = BitConverter.ToUInt64(data, offset);

                var previous = samples.TryGetValue(offset, out var sampled) ? sampled : (Value: ulong.MaxValue, Count: 0);

                if (value == previous.Value || previous.Count >= MaximumSamples)
                {
                    continue;
                }

                samples[offset] = (value, previous.Count + 1);

                var observation = Classifier.Classify(value, write.Position.Next, block, owner);

                slot.Add(observation);

                if (observation is { ValueType: ObservedValueType.Text, Text: { } text } && !Matcher.IsEmpty)
                {
                    MatchText(item, structure, offset, text, writer, counted);
                }

                if (observation is { ValueType: ObservedValueType.VirtualTable, ClassName: { } vtableClass } && !closed.Contains(offset))
                {
                    AddToChain(chains, closed, offset, vtableClass);
                }

                Follow(item, offset, block, depth, observation);
            }
        }

        AddReads(item, block, size, limit);

        foreach (var (offset, chain) in chains)
        {
            item.GetSlot(offset).AddChain(string.Join(ChainSeparator, chain));
        }
    }

    private void AddReads(ClassEvidence item, int block, int size, int limit)
    {
        foreach (var read in Store.GetReads(block))
        {
            if (read.Length <= 0 || read.Offset + read.Length > size)
            {
                continue;
            }

            var reader = GetFunction(read.ReplayNodeIndex);

            var first = read.Offset / PointerSize * PointerSize;

            var last = (read.Offset + read.Length - 1) / PointerSize * PointerSize;

            for (var offset = first; offset <= last && offset + PointerSize <= limit; offset += PointerSize)
            {
                if (reader is not null && (read.Count == 1 || offset == first || offset == last))
                {
                    item.GetSlot(offset).AddReader(reader);
                }
            }

            if (first != last || first + PointerSize > limit)
            {
                continue;
            }

            var slot = item.GetSlot(first);

            if (reader is not null)
            {
                slot.AddSoleReader(reader);
            }

            if (read.Count == 1)
            {
                slot.AddReadSize(read.Offset, read.Length);
            }
        }
    }

    private static void AddToChain(Dictionary<int, List<string>> chains, HashSet<int> closed, int offset, string className)
    {
        if (!chains.TryGetValue(offset, out var chain))
        {
            chain = [];

            chains[offset] = chain;
        }

        if (chain.Count > 0 && chain[^1] == className)
        {
            return;
        }

        if (chain.Contains(className))
        {
            closed.Add(offset);

            return;
        }

        chain.Add(className);
    }

    private static void CheckLaterValues(List<TrackedMatch> tracked, int start, int length, byte[] data, bool[] known)
    {
        foreach (var match in tracked)
        {
            var (offset, size) = (match.Evidence.Offset, match.Evidence.Size);

            if (offset >= start + length || start >= offset + size || !KnownValueMatcher.IsKnown(known, offset, size))
            {
                continue;
            }

            var value = KnownValueMatcher.Read(data, offset, size);

            if (value == match.Value || value == 0)
            {
                continue;
            }

            if (size == KnownValueMatcher.WideSize
                && match.Evidence.ValueType != KnownValueType.Double
                && (uint)value == (uint)match.Value)
            {
                match.Evidence.AddUpperValue(value >> UpperShift);

                if (!match.IsNarrowed)
                {
                    match.IsNarrowed = true;

                    match.Evidence.NarrowedCount++;
                }

                continue;
            }

            match.Evidence.AddLaterValue(value);

            if (!match.IsChanged)
            {
                match.IsChanged = true;

                match.Evidence.ChangedCount++;
            }
        }
    }

    private void Match(ClassEvidence item,
                       string structure,
                       int start,
                       int length,
                       byte[] data,
                       bool[] known,
                       string? writer,
                       HashSet<(int, int, string)> counted,
                       List<TrackedMatch> tracked)
    {
        for (var offset = Math.Max(0, start / NarrowSize * NarrowSize - NarrowSize);
             offset < start + length && offset + NarrowSize <= data.Length;
             offset += NarrowSize)
        {
            Found.Clear();

            Matcher.Match(item.ClassName, structure, data, known, offset, Found);

            foreach (var (size, value) in Found)
            {
                if (offset + size <= start)
                {
                    continue;
                }

                var match = Record(item, offset, size, value, writer, counted);

                if (!tracked.Exists(t => t.Evidence == match))
                {
                    tracked.Add(new TrackedMatch(match, KnownValueMatcher.Read(data, offset, size)));
                }
            }
        }
    }

    private void MatchText(ClassEvidence item,
                           string structure,
                           int offset,
                           string text,
                           string? writer,
                           HashSet<(int, int, string)> counted)
    {
        Found.Clear();

        Matcher.MatchText(item.ClassName, structure, text, Found);

        foreach (var (size, value) in Found)
        {
            Record(item, offset, size, value, writer, counted);
        }
    }

    private static MatchEvidence Record(ClassEvidence item,
                                        int offset,
                                        int size,
                                        KnownValue value,
                                        string? writer,
                                        HashSet<(int, int, string)> counted)
    {
        var match = item.GetMatch(offset, size, value);

        if (counted.Add((offset, size, value.Name)))
        {
            match.InstanceCount++;
        }

        match.Values.Add(value.Value);

        match.Sources.Add(value.Source);

        if (writer is not null)
        {
            match.AddWriter(writer);
        }

        return match;
    }

    private void Follow(ClassEvidence item, int offset, int block, int depth, ValueObservation observation)
    {
        if (observation is not { ValueType: ObservedValueType.Block, Offset: 0, Block: >= 0 } || depth >= MaximumDepth)
        {
            return;
        }

        var name = GetFollowedName(FieldInferrer.GetStructureName(item.ClassName), offset);

        item.GetSlot(offset).Followed.Add(name);

        Pending.Enqueue((observation.Block, name, block, depth + 1, $"{item.ClassName} 0x{offset:X2} ({observation.Site})"));
    }

    private string GetFollowedName(string structure, int offset)
    {
        if (!FollowedNames.TryGetValue((structure, offset), out var name))
        {
            name = evidence.Layout.GetFields(structure).Find(f => f.Offset == offset && f is { Target: not null, IsArray: false })?.Target
                   ?? $"{structure}+0x{offset.ToString("X", CultureInfo.InvariantCulture)}";

            FollowedNames[(structure, offset)] = name;
        }

        return name;
    }

    private string? GetFunction(int replayNodeIndex)
    {
        if (Functions.TryGetValue(replayNodeIndex, out var cached))
        {
            return cached;
        }

        var node = result.Store.Timeline.GetNode(replayNodeIndex);

        while (node is not null && definition.IsSkippedWriter(node.Symbol))
        {
            node = node.Parent;
        }

        var function = node?.Symbol is { Length: > 0 } symbol ? symbol : null;

        Functions[replayNodeIndex] = function;

        return function;
    }

    private sealed class TrackedMatch(MatchEvidence evidence, ulong value)
    {
        public MatchEvidence Evidence { get; } = evidence;

        public ulong Value { get; } = value;

        public bool IsChanged { get; set; }

        public bool IsNarrowed { get; set; }
    }
}
