using System.Collections.Concurrent;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;
using InternalsViewer.Query.FullTrace.Memory.History.Values;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed partial class TraceCompileTree
{
    private const int SurveyCount = 8;

    private ConcurrentDictionary<int, List<TraceCompileTreeObject>> Starts { get; } = new();

    private ConcurrentDictionary<(int Root, int Block, int Offset), List<(TracePosition Position, ulong Address)>> RunAddresses { get; }
        = new();

    private ConcurrentDictionary<(int Root, string Fields), TraceCompileRunMap> RunMaps { get; } = new();

    internal List<TraceCompileTreeObject> GetStarts(int root)
    {
        ClearStaleCaches();

        return root == AllStages ? [] : Starts.GetOrAdd(root, FindStarts);
    }

    internal List<(TracePosition Position, ulong Address)> GetRunAddresses(int root, ulong slot, TracePosition at)
    {
        if (Store.GetBlock(slot, at) is not (>= 0 and var block))
        {
            return [];
        }

        var offset = (int)(slot - Store.Blocks[block].Address);

        return RunAddresses.GetOrAdd((root, block, offset), k => FindRunAddresses(k.Root, slot, k.Block, k.Offset));
    }

    internal TraceCompileRunMap GetRunMap(int root, TraceCompileFields fields)
    {
        ClearStaleCaches();

        return RunMaps.GetOrAdd((root, fields.Signature), _ => Survey(root, fields));
    }

    private TraceCompileRunMap Survey(int root, TraceCompileFields fields)
    {
        var map = new TraceCompileRunMap();

        foreach (var position in GetSurveyPositions(root))
        {
            new TraceCompileSnapshotBuilder.ExecutionBuilder(this, position, root, fields, Labels, survey: map).Survey();
        }

        return map;
    }

    private List<TracePosition> GetSurveyPositions(int root)
    {
        var span = Stages[root].Span;

        var changes = Changes.Select(c => c.Point.Position)
                             .Where(p => span.From.Position <= p && p <= span.To.Position)
                             .ToList();

        var spread = Enumerable.Range(0, changes.Count == 0 ? 0 : SurveyCount)
                               .Select(i => changes[(2 * i + 1) * changes.Count / (2 * SurveyCount)]);

        return [.. spread.Prepend(GetReferencePosition(root)).Distinct()];
    }

    private List<TraceCompileTreeObject> FindStarts(int root)
    {
        var stage = Stages[root].Name;

        if (Definition.GetStart(stage) is not { } type)
        {
            return [];
        }

        var at = GetReferencePosition(root);

        var memory = new MemoryHistoryReader(Store, at);

        var live = Objects.Where(o => o.IsLive(at)).OrderBy(o => o.FromPosition).ToList();

        var candidates = live.Where(o => o.Type == type).ToList();

        return candidates.Find(c => IsLeading(c, memory, at)) is { } start
            ? [start]
            : [.. candidates.Take(1),
               .. live.Where(o => o.Type is not (TraceCompileNodeType.Statement or TraceCompileNodeType.CompiledExpression)
                                  && Definition.IsRoot(stage, o.Type))];
    }

    private TracePosition GetReferencePosition(int root) => RunPoint?.Position ?? Stages[root].Span.From.Position;

    private bool IsLeading(TraceCompileTreeObject item, MemoryHistoryReader memory, TracePosition at)
        => Store.Layout.GetFields(item.ClassName)
                       .Exists(f => f is { Target: not null, IsPointer: true }
                                    && memory.TryRead(item.Address + (ulong)f.Offset, out ulong pointer)
                                    && pointer != 0
                                    && Definition.GetNodeType(GetClass(pointer, at) ?? f.Target) == TraceCompileNodeType.Iterator);

    private List<(TracePosition Position, ulong Address)> FindRunAddresses(int root, ulong slot, int block, int offset)
    {
        var span = Stages[root].Span;

        var positions = Store.GetWrites(block, offset, sizeof(ulong), span.From.Position, span.To.Position)
                             .Select(w => w.Position)
                             .Prepend(span.From.Position);

        var found = new HashSet<ulong>();

        var addresses = new List<(TracePosition Position, ulong Address)>();

        foreach (var position in positions)
        {
            if (new MemoryHistoryReader(Store, position).TryRead(slot, out ulong address) && address != 0 && found.Add(address))
            {
                addresses.Add((position, address));
            }
        }

        return addresses;
    }
}
