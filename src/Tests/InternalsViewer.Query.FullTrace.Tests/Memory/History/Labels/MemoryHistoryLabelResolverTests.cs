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

    private static (MemoryHistoryLabelResolver Labels, MemoryHistoryStore Store) CreateLabels(params ulong[] objects)
    {
        var store = Build([Block(Values, 0x60), Block(Pointers, 0x18)],
                          [(2, Values, [1]),
                           (2, Pointers, BitConverter.GetBytes(Values)),
                           (2, Pointers + 0x08, BitConverter.GetBytes(Values + 0x20)),
                           (2, Pointers + 0x10, BitConverter.GetBytes(Values + 0x40))]);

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

        var trace = new TraceResult(new CallTree(), new TraceStore(new ReplayCallLog().Build(), new ReplaySpans().Build([], [])))
        {
            MemoryHistory = store,
            AddressMap = map
        };

        return (new MemoryHistoryLabelResolver(store, trace, 0), store);
    }
}
