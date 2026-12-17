using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Probes;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Operators;

internal static class OperatorReader
{
    private const int PointerSize = sizeof(ulong);

    private const int ValueSize = sizeof(int);

    private const int MaximumSize = 0x400;

    public static OperatorCapture Read(TraceResult trace, InferenceDefinition definition, ProbeWindow window)
    {
        var store = trace.MemoryHistory;

        var classifier = new ValueClassifier(trace);

        List<Construction> called =
        [
            .. trace.AddressMap.GetEntries()
                    .Where(e => e.Operation == AddressMapOperation.Constructed)
                    .Select(e => new Construction(e.Address,
                                                  e.VtableClassName ?? e.ClassName,
                                                  e.FromPosition,
                                                  store.GetBlock(e.Address, e.FromPosition)))
                    .Where(c => c.Block >= 0 && !store.Blocks[c.Block].IsStack)
        ];

        var constructions = called.Concat(GetStamped(trace, definition, window, called))
                                  .OrderBy(c => c.Position)
                                  .ToList();

        var blocks = constructions.ToLookup(c => c.Block);

        var instances = new List<Instance>();

        foreach (var construction in constructions.Where(c => window.Contains(c.Position)
                                                              && c.ClassName is { } name
                                                              && definition.IsOperator(name)))
        {
            var item = store.Blocks[construction.Block];

            var start = (int)(construction.Address - item.Address);

            var next = blocks[construction.Block].Select(c => (int)(c.Address - item.Address))
                                                 .Where(o => o > start)
                                                 .DefaultIfEmpty(item.Size)
                                                 .Min();

            instances.Add(new Instance(construction, start, Math.Min(next - start, MaximumSize)));
        }

        var sizes = instances.GroupBy(i => i.ClassName).ToDictionary(g => g.Key, g => g.Min(i => i.Extent), StringComparer.Ordinal);

        List<OperatorObject> objects =
        [
            .. instances.Select(i => Read(store, classifier, blocks[i.Construction.Block], i, sizes[i.ClassName], window))
        ];

        return new OperatorCapture(store.Layout.Name, definition.OperatorText, objects);
    }

    private static IEnumerable<Construction> GetStamped(TraceResult trace,
                                                        InferenceDefinition definition,
                                                        ProbeWindow window,
                                                        List<Construction> called)
    {
        var blocks = trace.MemoryHistory.Blocks;

        var starts = called.Where(c => c.Address == blocks[c.Block].Address).Select(c => c.Block).ToHashSet();

        for (var index = 0; index < blocks.Count; index++)
        {
            var item = blocks[index];

            if (item.IsStack || starts.Contains(index) || !window.Contains(item.FromPosition))
            {
                continue;
            }

            if (trace.Repository.GetVtableClass(index) is { } className && definition.IsOperator(className))
            {
                yield return new Construction(item.Address, className, item.FromPosition, index);
            }
        }
    }

    private static OperatorObject Read(MemoryHistoryStore store,
                                       ValueClassifier classifier,
                                       IEnumerable<Construction> blockConstructions,
                                       Instance instance,
                                       int size,
                                       ProbeWindow window)
    {
        var construction = instance.Construction;

        var item = store.Blocks[construction.Block];

        var end = blockConstructions.Where(c => c.Position > construction.Position
                                                && c.Address >= construction.Address
                                                && c.Address < construction.Address + (ulong)size)
                                    .Select(c => (TracePosition?)c.Position)
                                    .FirstOrDefault()
                  ?? (item.ToPosition.IsKnown ? item.ToPosition : null);

        if (!window.IsWhole && (end is not { } found || found > window.To))
        {
            end = window.To.Next;
        }

        var data = new byte[size];

        var known = new bool[size];

        foreach (var write in store.GetWrites(construction.Block))
        {
            if (write.Type == MemoryHistoryAccessType.Read
                || write.Position < construction.Position
                || end is { } last && write.Position >= last)
            {
                continue;
            }

            var first = Math.Max(write.Offset, instance.Start);

            var limit = Math.Min(write.Offset + write.Length, instance.Start + size);

            if (first >= limit)
            {
                continue;
            }

            store.CopyBytes(write, first - write.Offset, data.AsSpan(first - instance.Start, limit - first));

            known.AsSpan(first - instance.Start, limit - first).Fill(true);
        }

        return new OperatorObject(instance.ClassName, size, GetSlots(classifier, data, known));
    }

    private static List<OperatorSlot> GetSlots(ValueClassifier classifier, byte[] data, bool[] known)
    {
        var slots = new List<OperatorSlot>();

        for (var offset = PointerSize; offset < data.Length; offset += PointerSize)
        {
            if (offset + PointerSize <= data.Length
                && !known.AsSpan(offset, PointerSize).Contains(false)
                && classifier.IsAddress(BitConverter.ToUInt64(data, offset)))
            {
                continue;
            }

            AddSlots(slots, data, known, offset);

            AddSlots(slots, data, known, offset + ValueSize);
        }

        return slots;
    }

    private static void AddSlots(List<OperatorSlot> slots, byte[] data, bool[] known, int offset)
    {
        if (offset + ValueSize <= data.Length && !known.AsSpan(offset, ValueSize).Contains(false))
        {
            slots.Add(new OperatorSlot(offset, ValueSize, BitConverter.ToInt32(data, offset)));

            return;
        }

        for (var index = offset; index < Math.Min(offset + ValueSize, data.Length); index++)
        {
            if (known[index])
            {
                slots.Add(new OperatorSlot(index, sizeof(byte), data[index]));
            }
        }
    }

    private sealed record Construction(ulong Address, string? ClassName, TracePosition Position, int Block);

    private sealed record Instance(Construction Construction, int Start, int Extent)
    {
        public string ClassName => Construction.ClassName!;
    }
}
