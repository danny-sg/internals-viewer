using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;
using InternalsViewer.Query.Memory;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Allocation;

[Trait("Category", "Unit")]
public class AllocationFunctionTests
{
    [Theory]
    [InlineData("CMemThread<CMemObj>::Alloc", AllocationOperation.Allocate, 1, -1, 1ul)]
    [InlineData("CMemObj::Alloc", AllocationOperation.Allocate, 1, -1, 1ul)]
    [InlineData("CMemThread<CMemProc>::Realloc", AllocationOperation.Reallocate, 2, 1, 1ul)]
    [InlineData("CMemThread<CMemAligned<CMemObj> >::Free", AllocationOperation.Free, -1, 1, 1ul)]
    [InlineData("operator new", AllocationOperation.Allocate, 0, -1, 1ul)]
    [InlineData("operator delete[]", AllocationOperation.Free, -1, 0, 1ul)]
    [InlineData("MemoryClerkInternal::AllocatePages", AllocationOperation.Allocate, 1, -1, 8192ul)]
    [InlineData("MemoryClerkInternal::FreePages", AllocationOperation.Free, 2, 1, 8192ul)]
    [InlineData("MemoryClerkInternal::AllocateReservedPages", AllocationOperation.Allocate, 1, -1, 8192ul)]
    [InlineData("MemoryClerkInternal::FreeReservedPages", AllocationOperation.Free, 2, 1, 8192ul)]
    [InlineData("MemoryObjectFactory::CreateMemObject", AllocationOperation.Create, -1, -1, 1ul)]
    [InlineData("CQryMemManager::AllocatePages", AllocationOperation.Allocate, 1, -1, 8192ul)]
    [InlineData("CQryMemManager::FreePages", AllocationOperation.Free, 2, 1, 8192ul)]
    [InlineData("CHashWorkfilePartitionInstance::PvAllocateHashBucketPage", AllocationOperation.Allocate, -1, -1, 8192ul)]
    [InlineData("CHashWorkfilePartitionInstance::FreeHashBucketPage", AllocationOperation.Free, -1, 1, 1ul)]
    public void An_Allocator_Is_Recognised_By_Its_Name(string symbol,
                                                       AllocationOperation operation,
                                                       int sizeSlot,
                                                       int pointerSlot,
                                                       ulong unit)
    {
        var function = AllocationFunction.Classify(0x1000, symbol);

        Assert.Equal((operation, sizeSlot, pointerSlot, unit),
                     (function!.Operation, function.SizeArgumentSlot, function.PointerArgumentSlot, function.Unit));
    }

    [Theory]
    [InlineData("CMemThread<CMemFixed>::FreeToMark")]
    [InlineData("CMemProcCache<CStrPtr,10>::AllocateMemory")]
    [InlineData("CQScanHashNew::Alloc")]
    [InlineData("CMemObj::Release")]
    public void Other_Functions_Are_Not_Allocators(string symbol) => Assert.Null(AllocationFunction.Classify(0x1000, symbol));

    [Fact]
    public void Bytes_Are_Read_From_The_Size_Argument()
    {
        var call = new TraceArgumentCall(At(1), 1, true, [0xA0, 3, 100, 0], 0);

        Assert.Equal(3ul, AllocationFunction.Classify(0x1000, "CMemObj::Alloc")!.GetByteCount(call));
        Assert.Equal(100ul, AllocationFunction.Classify(0x1000, "CMemObj::Realloc")!.GetByteCount(call));
        Assert.Equal(3ul * 8192, AllocationFunction.Classify(0x1000, "MemoryClerkInternal::AllocatePages")!.GetByteCount(call));
        Assert.Equal(0ul, AllocationFunction.Classify(0x1000, "CMemObj::Free")!.GetByteCount(call));
    }

    [Theory]
    [InlineData("RtlAllocateHeap", AllocationOperation.Allocate, 2, -1)]
    [InlineData("RtlReAllocateHeap", AllocationOperation.Reallocate, 3, 2)]
    [InlineData("RtlFreeHeap", AllocationOperation.Free, -1, 2)]
    [InlineData("LocalAlloc", AllocationOperation.Allocate, 1, -1)]
    [InlineData("malloc", AllocationOperation.Allocate, 0, -1)]
    [InlineData("realloc", AllocationOperation.Reallocate, 1, 0)]
    [InlineData("free", AllocationOperation.Free, -1, 0)]
    public void A_Heap_Function_Is_Recognised_By_Its_Export(string export, AllocationOperation operation, int sizeSlot, int pointerSlot)
    {
        var function = AllocationFunction.ClassifyExport(0x1000, export);

        Assert.Equal((operation, sizeSlot, pointerSlot), (function!.Operation, function.SizeArgumentSlot, function.PointerArgumentSlot));
    }

    [Fact]
    public void Calloc_Allocates_Its_Count_Times_Its_Size()
    {
        var call = new TraceArgumentCall(At(1), 1, true, [4, 24, 0, 0], 0);

        Assert.Equal(96ul, AllocationFunction.ClassifyExport(0x1000, "calloc")!.GetByteCount(call));
    }

    [Fact]
    public void Clerk_Pages_Carry_The_Clerk_And_Heap_Exports_Are_Heap()
    {
        var pages = AllocationFunction.Classify(0x1000, "MemoryClerkInternal::AllocatePages")!;

        var workspace = AllocationFunction.Classify(0x2000, "CQryMemManager::AllocatePages")!;

        var heap = AllocationFunction.ClassifyExport(0x3000, "RtlAllocateHeap")!;

        Assert.Equal((true, true, false), (pages.IsPage, pages.CarriesClerk, pages.IsHeap));
        Assert.Equal((true, false), (workspace.IsPage, workspace.CarriesClerk));
        Assert.True(heap.IsHeap);
        Assert.True(AllocationFunction.IsMemoryObjectClass("MemoryObjectFactory"));
        Assert.False(AllocationFunction.IsMemoryObjectClass("CQScanHash"));
    }

    [Fact]
    public void Virtual_Memory_Counts_Commits_And_Releases_Only()
    {
        var allocate = AllocationFunction.ClassifyExport(0x1000, "VirtualAlloc")!;

        var free = AllocationFunction.ClassifyExport(0x2000, "VirtualFree")!;

        var commit = new TraceArgumentCall(At(1), 1, true, [0, 65536, 0x3000, 4], 0x9000);

        var reserve = new TraceArgumentCall(At(2), 1, true, [0, 65536, 0x2000, 4], 0xA000);

        var release = new TraceArgumentCall(At(3), 1, true, [0x9000, 0, 0x8000, 0], 1);

        Assert.Equal((true, false, true), (allocate.IsCounted(commit), allocate.IsCounted(reserve), free.IsCounted(release)));
        Assert.Equal(65536ul, allocate.GetByteCount(commit));
        Assert.Equal((true, false), (allocate.IsVirtual, allocate.IsHeap));
    }

    [Fact]
    public void A_Clerk_Address_Is_Read_Big_Endian()
    {
        Assert.Equal(0x000001A2B3C40040ul, MemoryClerkReader.AddressOf([0x00, 0x00, 0x01, 0xA2, 0xB3, 0xC4, 0x00, 0x40]));
    }

    [Fact]
    public void A_Fixed_Size_Allocator_Allocates_Its_Unit()
    {
        var call = new TraceArgumentCall(At(1), 1, true, [0xA0, 0, 0, 0], 0x5000);

        var function = AllocationFunction.Classify(0x1000, "CHashWorkfilePartitionInstance::PvAllocateHashBucketPage")!;

        Assert.Equal(8192ul, function.GetByteCount(call));
    }

    [Fact]
    public void A_Site_Is_The_File_Name_And_Line_Of_The_Caller()
    {
        var call = Site(@"sql\ntdbms\storeng\drs\oledb\openrst.cpp", isTruncated: false);

        Assert.Equal("openrst.cpp:1135", TrackingNew().GetSite(call));
    }

    [Fact]
    public void A_Truncated_File_Is_Not_A_Site()
    {
        var call = Site(@"sql\ntdbms\storeng\drs\oledb\open", isTruncated: true);

        Assert.Null(TrackingNew().GetSite(call));
    }

    [Fact]
    public void An_Allocator_Without_A_File_Has_No_Site()
    {
        var call = Site(@"sql\ntdbms\storeng\drs\oledb\openrst.cpp", isTruncated: false);

        Assert.Null(AllocationFunction.Classify(0x1000, "operator new")!.GetSite(call));
    }

    [Fact]
    public void An_Impossible_Size_Counts_As_Nothing()
    {
        var call = new TraceArgumentCall(At(1), 1, true, [0xA0, ulong.MaxValue, 0, 0], 0);

        Assert.Equal(0ul, AllocationFunction.Classify(0x1000, "CMemObj::Alloc")!.GetByteCount(call));
    }

    [Theory]
    [InlineData(null, "PbufGetGrantedBuf", true)]
    [InlineData(null, "PbufGetGrantedBufs", true)]
    [InlineData("", "PvGetGrantedPage", true)]
    [InlineData("BPool", "Steal", false)]
    [InlineData("CQScanHash", "PvGetGrantedPage", false)]
    public void Memory_Grant_Frames_Are_Known_By_Their_Function(string? className, string method, bool isGrant)
    {
        var frame = new CallTreeFrame
        {
            Module = new("sqlmin"),
            Function = new FrameFunction { ClassName = className, MethodName = method, SymbolCategory = SymbolCategory.Unknown }
        };

        Assert.Equal(isGrant, AllocationFunction.IsGrantFrame(frame));
    }

    [Fact]
    public void Classifying_A_Function_That_Is_Not_An_Allocator_Does_Not_Allocate()
    {
        string[] names = ["CQScanTableScanNew::GetRow", "CMemObj::GetSize", "BPool::Get", "CompareVariants"];

        var count = 0;

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            count = 0;

            foreach (var name in names)
            {
                count += AllocationFunction.Classify(0x1000, name) is null ? 0 : 1;
            }
        });

        Assert.Equal(0, count);
        Assert.Equal(0, allocated);
    }

    private static AllocationFunction TrackingNew() => AllocationFunction.Classify(0x1000, "operator new")! with { FileSlot = 2, LineSlot = 3 };

    private static TraceArgumentCall Site(string file, bool isTruncated)
        => new(At(1), 1, true, [616, 0x21C0BE9A040, 0x7FF8_0000_1000, 1135], 0x21C0BEAB8E0)
        {
            Locators = [new Locator(2, LocatorValueType.Text, (ulong)file.Length, isTruncated ? 1ul : 0, file)]
        };
}
