using System.Buffers.Binary;
using System.Text;
using InternalsViewer.Query.FullTrace.Memory.History;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

internal sealed class MagicBytesMatcher(MemoryHistoryStore store)
{
    private const string MagicField = "Magic";

    private static (string ClassName, uint Magic)[] Pages { get; } =
    [
        ("CBpSoftPartitionPageHeader", GetMagic("BPSP")),
        ("CBpOverflowBucketPage", GetMagic("BPOP"))
    ];

    private Dictionary<(int Offset, uint Magic), string> ClassNames
        => field ??= Pages.ToDictionary(p => (store.Layout.GetStructure(p.ClassName).Get(MagicField).Offset, p.Magic), p => p.ClassName);

    private int[] Offsets => field ??= [.. ClassNames.Keys.Select(k => k.Offset).Distinct()];

    private BlockCache<string?> Names => field ??= new(FindClassName);

    public string? GetClassName(int block) => Names.Get(block);

    private static uint GetMagic(string magic) => BinaryPrimitives.ReadUInt32LittleEndian(Encoding.ASCII.GetBytes(magic));

    private string? FindClassName(int block)
    {
        foreach (var write in store.GetWrites(block))
        {
            foreach (var offset in Offsets)
            {
                if (store.TryGetWrittenValue(write, offset, out var magic) && ClassNames.TryGetValue((offset, magic), out var className))
                {
                    return className;
                }
            }
        }

        return null;
    }
}
