using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Replay;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.History.Labels;

[Trait("Category", "Unit")]
[Trait("Area", "Memory")]
public class MemoryHistoryLabelResolverTests
{
    private const ulong Values = 0x1F4_0000_1000;

    private const ulong Pointers = 0x1F4_0000_2000;

    private const string Variant = "CXVariantBase";

    [Fact]
    public void Pointers_To_The_Elements_Of_An_Array_Name_Each_Element_By_Its_Index()
    {
        var (labels, _) = CreateLabels(0x00, 0x20, 0x40);

        Assert.Equal("[CXVariantBase[0], CXVariantBase[1], CXVariantBase[2]]", labels.GetPointerTarget(Pointers, At(3)));
    }

    [Fact]
    public void A_List_Of_Pointers_To_The_Elements_Of_An_Array_Is_Named_By_The_Element_Type()
    {
        var (labels, store) = CreateLabels(0x00, 0x20, 0x40);

        Assert.Equal("Pointer<CXVariantBase>[]", labels.GetObjectLabel(GetBlock(store, Pointers)));
    }

    [Fact]
    public void A_Pointer_Into_An_Object_That_Is_Not_An_Array_Keeps_Its_Offset()
    {
        var (labels, _) = CreateLabels(0x00);

        Assert.Equal("[CXVariantBase, CXVariantBase +0x20, CXVariantBase +0x40]", labels.GetPointerTarget(Pointers, At(3)));
    }

    [Theory]
    [InlineData(0x60, "[CXVariantBase[0], CXVariantBase[1]]")]
    [InlineData(0x50, "[CXVariantBase, CXVariantBase +0x20]")]
    public void A_Block_Is_Only_An_Array_When_Its_Elements_Fill_It(ulong size, string expected)
    {
        var (labels, _) = CreateLabels(size, [0x00, 0x20], [Values, Values + 0x20]);

        Assert.Equal(expected, labels.GetPointerTarget(Pointers, At(3)));
    }

    [Fact]
    public void An_Array_With_Its_Count_Padded_To_16_Bytes_Is_Named_By_The_Object_Constructed_After_The_Padding()
    {
        var store = Build([Block(Values, 0x210)], [(2, Values, BitConverter.GetBytes(1ul))], isArray: true);

        var map = AddressMap.Build([new AddressEntry(Values + 0x10,
                                                     0,
                                                     0,
                                                     0,
                                                     At(3),
                                                     TracePosition.Unknown,
                                                     0,
                                                     9,
                                                     AddressMapOperation.Constructed,
                                                     "HoBtColumnAttribute")],
                                   _ => null);

        var labels = new MemoryHistoryLabelResolver(store, CreateTrace(store, map), 0);

        Assert.Equal("HoBtColumnAttribute[1]", labels.GetObjectLabel(0));
    }

    private static (MemoryHistoryLabelResolver Labels, MemoryHistoryStore Store) CreateLabels(params ulong[] objects)
        => CreateLabels(0x60, objects, [Values, Values + 0x20, Values + 0x40]);

    private static (MemoryHistoryLabelResolver Labels, MemoryHistoryStore Store) CreateLabels(ulong size, ulong[] objects, ulong[] pointers)
    {
        var store = Build([Block(Values, size), Block(Pointers, (ulong)pointers.Length * 8)],
                          [(2, Values, [1]), .. pointers.Select((p, i) => (2UL, Pointers + (ulong)i * 8, BitConverter.GetBytes(p)))]);

        var map = AddressMap.Build([.. objects.Select(o => new AddressEntry(Values + o,
                                                                            0,
                                                                            0,
                                                                            0,
                                                                            At(2),
                                                                            TracePosition.Unknown,
                                                                            0,
                                                                            9,
                                                                            AddressMapOperation.Visited,
                                                                            Variant))],
                                   _ => null);

        return (new MemoryHistoryLabelResolver(store, CreateTrace(store, map), 0), store);
    }

    private static TraceResult CreateTrace(MemoryHistoryStore store, AddressMap map)
        => new(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], [])))
        {
            MemoryHistory = store,
            AddressMap = map
        };
}
