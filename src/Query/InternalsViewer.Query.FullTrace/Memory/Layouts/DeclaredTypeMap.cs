using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

internal sealed class DeclaredTypeMap
{
    private DeclaredTypeMap(Dictionary<int, (string Type, int Source, bool IsArray)> types)
    {
        Types = types;
    }

    public static DeclaredTypeMap Empty { get; } = new([]);

    private Dictionary<int, (string Type, int Source, bool IsArray)> Types { get; }

    public string? Get(int block) => Types.TryGetValue(block, out var found) ? found.Type : null;

    public int? GetSource(int block) => Types.TryGetValue(block, out var found) ? found.Source : null;

    public bool IsArray(int block) => Types.TryGetValue(block, out var found) && found.IsArray;

    public static DeclaredTypeMap Build(MemoryHistoryStore store, Func<int, string?> getClass, Func<int, string?> getContentClass)
    {
        var types = new Dictionary<int, (string Type, int Source, bool IsArray)>();

        var pending = new Queue<(int Block, string Type, bool IsArray)>();

        for (var block = 0; block < store.Blocks.Count; block++)
        {
            if (getClass(block) is { } type && HasTargets(store.Layout, type))
            {
                pending.Enqueue((block, type, false));
            }
        }

        while (pending.TryDequeue(out var source))
        {
            foreach (var target in GetTargets(store, source.Block, source.Type))
            {
                if (!types.ContainsKey(target.Block) && getClass(target.Block) is null && getContentClass(target.Block) is null)
                {
                    types[target.Block] = (target.Type, source.Block, target.IsArray);

                    pending.Enqueue(target);
                }
            }
        }

        return types.Count == 0 ? Empty : new DeclaredTypeMap(types);
    }

    private static bool HasTargets(EngineLayout layout, string type)
        => layout.GetFields(type).Exists(f => f is { Target: not null, IsArray: false });

    private static IEnumerable<(int Block, string Type, bool IsArray)> GetTargets(MemoryHistoryStore store, int block, string type)
    {
        var fields = store.Layout.GetFields(type).FindAll(f => f is { Target: not null, IsArray: false });

        var address = store.Blocks[block].Address;

        foreach (var write in store.GetWrites(block))
        {
            foreach (var field in fields)
            {
                if (write.Offset >= field.Offset + field.Length || write.Offset + write.Length <= field.Offset)
                {
                    continue;
                }

                var memory = new MemoryHistoryReader(store, write.Position);

                if (store.Layout.IsPresent(type, field, memory, address)
                    && memory.TryRead(address + (ulong)field.Offset, out ulong value)
                    && store.GetBlock(value, write.Position) is >= 0 and var target
                    && store.Blocks[target] is { IsStack: false } found
                    && found.Address == value)
                {
                    yield return (target, field.Target!, field.IsObjectArray);
                }
            }
        }
    }
}
