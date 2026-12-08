using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal sealed class PlanNodeCollector(TraceResult result,
                                        InferenceDefinition definition,
                                        LayoutEvidence evidence,
                                        ValueClassifier classifier,
                                        FunctionLookup functions,
                                        Dictionary<int, PlanNode> nodes)
{
    private MemoryHistoryStore Store => result.MemoryHistory;

    public (int ObjectCount, int RepeatedCount) Collect(string traceName)
    {
        if (nodes.Count == 0)
        {
            return (0, 0);
        }

        var objects = new List<NodeObject>();

        for (var block = 0; block < Store.Blocks.Count; block++)
        {
            if (Store.Blocks[block].WriteCount > 0
                && classifier.GetBlockClass(block) is { } className
                && GetNodeObject(block, className) is { } found)
            {
                objects.Add(found);
            }
        }

        var owners = objects.Where(o => o.IsNode).ToLookup(o => o.Value);

        var repeated = owners.Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();

        var addresses = objects.Where(o => o.IsNode && !repeated.Contains(o.Value))
                               .ToDictionary(o => Store.Blocks[o.Block].Address, o => (int)o.Value);

        var count = 0;

        foreach (var item in objects)
        {
            int? nodeId = item.IsNode
                ? repeated.Contains(item.Value) ? null : (int)item.Value
                : addresses.TryGetValue(item.Value, out var linked) ? linked : null;

            if (nodeId is not { } id || !nodes.TryGetValue(id, out var node))
            {
                continue;
            }

            Add(item, new PlanNodeInstance(traceName, node, item.Data, item.Known));

            count++;
        }

        return (count, repeated.Count);
    }

    private NodeObject? GetNodeObject(int block, string className)
    {
        var nodeField = definition.GetPlanNodeField(className);

        var fieldName = nodeField ?? definition.GetPlanNodeLinkField(className);

        if (fieldName is null
            || evidence.Layout.GetFields(FieldInferrer.GetStructureName(className)).Find(f => f.Name == fieldName) is not { } field)
        {
            return null;
        }

        var size = Store.Blocks[block].Size;

        var data = new byte[size];

        var known = new bool[size];

        foreach (var write in Store.GetWrites(block))
        {
            if (write.Offset + write.Length <= size)
            {
                Store.Apply(write, data, known);
            }
        }

        return IsField(field, size) && KnownValueMatcher.IsKnown(known, field.Offset, field.Length)
            ? new NodeObject(block, className, data, known, nodeField is not null, KnownValueMatcher.Read(data, field.Offset, field.Length))
            : null;
    }

    private static bool IsField(MemoryField field, int size)
        => field.Length is sizeof(uint) or sizeof(ulong) && field.Offset + field.Length <= size;

    private void Add(NodeObject item, PlanNodeInstance instance)
    {
        var target = evidence.GetPlanNodeClass(item.ClassName);

        target.Instances.Add(instance);

        foreach (var write in Store.GetWrites(item.Block))
        {
            if (write.Type != MemoryHistoryAccessType.Read && functions.Get(write.ReplayNodeIndex) is { } writer)
            {
                target.Writes.Add(new FieldAccess(write.Offset, write.Length, true, writer));
            }
        }

        foreach (var read in Store.GetReads(item.Block))
        {
            if (read.Length > 0 && functions.Get(read.ReplayNodeIndex) is { } reader)
            {
                target.Reads.Add(new FieldAccess(read.Offset, read.Length, read.Count == 1, reader));
            }
        }
    }

    private sealed record NodeObject(int Block, string ClassName, byte[] Data, bool[] Known, bool IsNode, ulong Value);
}
