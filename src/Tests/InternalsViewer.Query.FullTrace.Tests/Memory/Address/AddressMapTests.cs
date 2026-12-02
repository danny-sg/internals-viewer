using InternalsViewer.Query.FullTrace.Memory.Address;
using System.Text;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Tests.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;
using static InternalsViewer.Query.FullTrace.Tests.TracePositionHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Address;

[Trait("Category", "Unit")]
public class AddressMapTests
{
    private const ulong Address = 0x1F4EEAE1820;

    private const int OperatorNew = 0;

    private const int ScanConstructor = 1;

    private const int ScanMethod = 2;

    private const int Factory = 3;

    private static readonly CallTreeNode[] Nodes = GetNodes();

    [Fact]
    public void An_Address_Holds_What_Its_Latest_Entry_Says()
    {
        var map = Build(Entry(AddressMapOperation.Visited, call: 10, ScanMethod),
                        Entry(AddressMapOperation.Allocated, call: 20, OperatorNew));

        Assert.Equal(("CQScanRangeNew", "OperatorNew"),
                     (map.GetEntry(Address, At(15))?.ClassName, map.GetEntry(Address, At(25))?.Allocator));
    }

    [Fact]
    public void An_Allocation_Takes_The_Class_Of_The_Object_Built_In_It()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew),
                        Entry(AddressMapOperation.Visited, call: 20, ScanMethod));

        Assert.Equal(("CQScanRangeNew", "OperatorNew"),
                     (map.GetEntry(Address, At(15))?.ClassName, map.GetEntry(Address, At(25))?.Allocator));
    }

    [Fact]
    public void An_Allocation_With_No_Object_Built_In_It_Has_No_Class()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew),
                        Entry(AddressMapOperation.Allocated, call: 20, OperatorNew));

        Assert.Equal(((string?)null, "OperatorNew"), (map.GetEntry(Address, At(15))?.ClassName, map.GetEntry(Address, At(15))?.Allocator));
    }

    [Fact]
    public void An_Address_Holds_Nothing_Before_It_Is_Allocated()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew));

        Assert.Null(map.GetEntry(Address, At(5)));
    }

    [Fact]
    public void A_Stack_Address_Holds_Nothing_After_Its_Frame_Returns()
    {
        var map = Build(Entry(AddressMapOperation.Visited, call: 10, ScanMethod, owner: 5, until: 30));

        Assert.Equal(("CQScanRangeNew", null), (map.GetEntry(Address, At(30))?.ClassName, map.GetEntry(Address, At(31))?.ClassName));
    }

    [Fact]
    public void Memory_Visited_First_Held_Its_Object_Before_The_Visit()
    {
        var map = Build(Entry(AddressMapOperation.Visited, call: 50, ScanMethod));

        Assert.Equal("CQScanRangeNew", map.GetEntry(Address, At(10))?.ClassName);
    }

    [Fact]
    public void A_Stack_Address_Visited_First_Holds_Nothing_Before_The_Visit()
    {
        var map = Build(Entry(AddressMapOperation.Visited, call: 50, ScanMethod, owner: 40, until: 60));

        Assert.Null(map.GetEntry(Address, At(10)));
    }

    [Fact]
    public void An_Unknown_Moment_Finds_Nothing()
    {
        var map = Build(Entry(AddressMapOperation.Visited, call: 50, ScanMethod));

        Assert.Null(map.GetEntry(Address, TracePosition.Unknown));
    }

    [Fact]
    public void The_Map_Is_Rebuilt_From_What_Is_Written()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew),
                        Entry(AddressMapOperation.Constructed, call: 20, ScanConstructor));

        using var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            map.Write(writer);
        }

        stream.Position = 0;

        using var reader = new BinaryReader(stream);

        var read = AddressMap.Read(reader, GetNode);

        Assert.Equal((2, "OperatorNew"), (read.Count, read.GetEntry(Address, At(15))?.Allocator));
    }

    [Fact]
    public void A_Declared_Type_Names_Memory_Nothing_Else_Has()
    {
        var map = Build(Entry(AddressMapOperation.Declared, call: 10, Factory, className: "AccBindings"));

        Assert.Equal("AccBindings", map.GetEntry(Address, At(15))?.ClassName);
    }

    [Fact]
    public void A_Declared_Type_Takes_The_Class_Of_The_Member_Call_That_Follows()
    {
        var map = Build(Entry(AddressMapOperation.Declared, call: 10, Factory, className: "BaseXact"),
                        Entry(AddressMapOperation.Visited, call: 20, ScanMethod));

        Assert.Equal(("CQScanRangeNew", "CQScanRangeNew"),
                     (map.GetEntry(Address, At(15))?.ClassName, map.GetEntry(Address, At(25))?.ClassName));
    }

    [Fact]
    public void A_Declared_Type_Keeps_Its_Class_When_The_Next_Object_Is_Another()
    {
        var map = Build(Entry(AddressMapOperation.Declared, call: 10, Factory, owner: 5, until: 15, className: "BaseXact"),
                        Entry(AddressMapOperation.Visited, call: 20, ScanMethod));

        Assert.Equal("BaseXact", map.GetEntry(Address, At(12))?.ClassName);
    }

    [Fact]
    public void An_Allocation_Takes_Its_Class_Through_A_Declared_Type()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, bytes: 0x40),
                        Entry(AddressMapOperation.Declared, call: 20, Factory, className: "AccBindings"));

        var declared = map.GetEntry(Address, At(25));

        Assert.Equal(("AccBindings", "OperatorNew", 0x40ul),
                     (map.GetEntry(Address, At(15))?.ClassName, declared?.Allocator, declared?.Bytes));
    }

    [Fact]
    public void Memory_Declared_First_Held_Its_Object_Before_The_Call()
    {
        var map = Build(Entry(AddressMapOperation.Declared, call: 50, Factory, className: "AccBindings"));

        Assert.Equal("AccBindings", map.GetEntry(Address, At(10))?.ClassName);
    }

    [Fact]
    public void An_Allocation_Is_Measured_By_Its_Call()
    {
        var map = AddressMap.Build([Entry(AddressMapOperation.Allocated, call: 10, OperatorNew),
                                   Entry(AddressMapOperation.Constructed, call: 20, ScanConstructor)],
                                  GetNode,
                                  (_, node) => node?.Symbol == "OperatorNew" ? new AddressMapAllocation(0x80, null, null) : default);

        Assert.Equal((0x80ul, 0x80ul), (map.GetEntry(Address, At(15))?.Bytes, map.GetEntry(Address, At(25))?.Bytes));
    }

    [Fact]
    public void An_Allocation_Carries_The_Site_That_Asked_For_It()
    {
        var map = AddressMap.Build([Entry(AddressMapOperation.Allocated, call: 10, OperatorNew),
                                   Entry(AddressMapOperation.Declared, call: 20, Factory, className: "AccBindings")],
                                  GetNode,
                                  (_, _) => new AddressMapAllocation(0x268, "openrst.cpp:1135", null));

        Assert.Equal(("openrst.cpp:1135", "openrst.cpp:1135"), (map.GetEntry(Address, At(15))?.Site, map.GetEntry(Address, At(25))?.Site));
    }

    [Fact]
    public void A_Site_Recorded_By_An_Outer_Allocator_After_The_Block_Starts_Is_The_Block_Site()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 12, OperatorNew, site: "prfchmgr.cpp:526"));

        Assert.Equal((null, "prfchmgr.cpp:526"),
                     (map.GetEntry(Address, At(10))?.Site, map.GetSite(Address, At(10), TracePosition.Unknown)));
    }

    [Fact]
    public void An_Allocation_Carries_The_Memory_Object_It_Came_From()
    {
        var map = AddressMap.Build([Entry(AddressMapOperation.Allocated, call: 10, OperatorNew),
                                   Entry(AddressMapOperation.Constructed, call: 11, ScanConstructor)],
                                  GetNode,
                                  (_, _) => new AddressMapAllocation(0x378, null, "MEMOBJ_EXECUTE"));

        Assert.Equal(("MEMOBJ_EXECUTE", "MEMOBJ_EXECUTE"),
                     (map.GetEntry(Address, At(10))?.MemoryObject, map.GetEntry(Address, At(15))?.MemoryObject));
    }

    [Fact]
    public void A_Class_Read_From_The_Vtable_Stays_With_Its_Allocation()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, className: "CQScanTableScanNew"));

        var entry = map.GetEntry(Address, At(15));

        Assert.Equal(("CQScanTableScanNew", "OperatorNew"), (entry?.ClassName, entry?.Allocator));
    }

    [Fact]
    public void An_Address_Inside_An_Object_Finds_The_Innermost_Object_That_Holds_It()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, bytes: 0x100),
                        Entry(AddressMapOperation.Constructed, call: 11, ScanConstructor),
                        Entry(AddressMapOperation.Allocated, call: 12, OperatorNew, bytes: 0x10, address: Address + 0x20));

        var inner = map.GetContaining(Address + 0x28, At(15));

        var outer = map.GetContaining(Address + 0x80, At(15));

        Assert.Equal((Address + 0x20, 8ul), (inner?.Entry.Address, inner?.Offset));
        Assert.Equal(("CQScanRangeNew", 0x80ul), (outer?.Entry.ClassName, outer?.Offset));
        Assert.Null(map.GetContaining(Address + 0x100, At(15)));
        Assert.Null(map.GetContaining(Address + 0x80, At(5)));
    }

    [Fact]
    public void Declared_Types_And_Lengths_Are_Rebuilt_From_What_Is_Written()
    {
        var map = Build(Entry(AddressMapOperation.Allocated,
                              call: 10,
                              OperatorNew,
                              bytes: 0x40,
                              site: "openrst.cpp:1135",
                              memoryObject: "MEMOBJ_EXECUTE"),
                        Entry(AddressMapOperation.Declared, call: 20, Factory, className: "AccBindings"));

        using var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            map.Write(writer);
        }

        stream.Position = 0;

        using var reader = new BinaryReader(stream);

        var entry = AddressMap.Read(reader, GetNode).GetEntry(Address, At(25));

        Assert.Equal(("OperatorNew", "AccBindings", 0x40ul, "openrst.cpp:1135", "MEMOBJ_EXECUTE"),
                     (entry?.Allocator, entry?.ClassName, entry?.Bytes, entry?.Site, entry?.MemoryObject));
    }

    [Fact]
    public void The_Class_Named_By_The_Vtable_Is_Rebuilt_From_What_Is_Written()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew),
                        Entry(AddressMapOperation.Constructed, call: 20, ScanConstructor) with { VtableClassName = "CQScanRangeDerived" });

        using var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            map.Write(writer);
        }

        stream.Position = 0;

        using var reader = new BinaryReader(stream);

        var read = AddressMap.Read(reader, GetNode);

        Assert.Equal(("CQScanRangeDerived", "CQScanRangeNew", "CQScanRangeDerived"),
                     (read.GetVtableClassName(Address, At(0), At(100)),
                      read.GetEntry(Address, At(25))?.ClassName,
                      read.GetEntry(Address, At(15))?.VtableClassName));
    }

    [Fact]
    public void A_Map_Written_Before_Declared_Types_Is_Not_Current()
    {
        using var stream = new MemoryStream();

        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(2);
        }

        stream.Position = 0;

        using var reader = new BinaryReader(stream);

        Assert.False(AddressMap.IsSupported(reader));
    }

    [Fact]
    public void An_Object_Constructed_Inside_A_Block_Is_Embedded_In_It()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, bytes: 0x100),
                        Entry(AddressMapOperation.Constructed, call: 20, ScanConstructor, address: Address + 0x48));

        var embedded = Assert.Single(map.GetEmbedded(Address, 0x100, At(10), At(30)));

        Assert.Equal((Address + 0x48, "CQScanRangeNew"), (embedded.Address, embedded.ClassName));
    }

    [Fact]
    public void A_Label_From_Before_The_Block_Was_Allocated_Is_Not_Embedded()
    {
        var map = Build(Entry(AddressMapOperation.Constructed, call: 5, ScanConstructor, address: Address + 0x48),
                        Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, bytes: 0x100));

        Assert.Empty(map.GetEmbedded(Address, 0x100, At(10), At(30)));
    }

    [Fact]
    public void An_Object_Only_Called_Inside_A_Block_Is_Not_Embedded()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, bytes: 0x100),
                        Entry(AddressMapOperation.Visited, call: 20, ScanMethod, address: Address + 0x48));

        Assert.Empty(map.GetEmbedded(Address, 0x100, At(10), At(30)));
    }

    [Fact]
    public void A_Type_Only_Declared_Inside_A_Block_Is_Not_Embedded()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, bytes: 0x100),
                        Entry(AddressMapOperation.Declared, call: 20, Factory, className: "AccBindings", address: Address + 0x48));

        Assert.Empty(map.GetEmbedded(Address, 0x100, At(10), At(30)));
    }

    [Fact]
    public void A_Separate_Allocation_Inside_A_Block_Is_Not_Embedded()
    {
        var map = Build(Entry(AddressMapOperation.Allocated, call: 10, OperatorNew, bytes: 0x100),
                        Entry(AddressMapOperation.Allocated, call: 20, OperatorNew, bytes: 0x20, address: Address + 0x48),
                        Entry(AddressMapOperation.Constructed, call: 21, ScanConstructor, address: Address + 0x48));

        Assert.Empty(map.GetEmbedded(Address, 0x100, At(10), At(30)));
    }

    private static AddressMap Build(params AddressEntry[] entries) => AddressMap.Build(entries, GetNode);

    private static AddressEntry Entry(AddressMapOperation operation,
                                      ulong call,
                                      int replayNodeIndex,
                                      ulong owner = 0,
                                      ulong until = 0,
                                      string? className = null,
                                      ulong bytes = 0,
                                      ulong address = Address,
                                      string? site = null,
                                      string? memoryObject = null)
        => new(address,
               call,
               0,
               owner,
               At(call),
               until == 0 ? TracePosition.Unknown : At(until),
               replayNodeIndex,
               7,
               operation,
               className,
               bytes,
               site,
               memoryObject);

    private static CallTreeNode? GetNode(int replayNodeIndex) => replayNodeIndex >= 0 && replayNodeIndex < Nodes.Length ? Nodes[replayNodeIndex] : null;

    private static CallTreeNode[] GetNodes()
    {
        var tree = new CallTree();

        return [tree.AddCall(tree.Root, Frame(0x10, null, "OperatorNew"), 1),
                tree.AddCall(tree.Root, Frame(0x20, "CQScanRangeNew", "CQScanRangeNew"), 1),
                tree.AddCall(tree.Root, Frame(0x30, "CQScanRangeNew", "SetRange"), 1),
                tree.AddCall(tree.Root, Frame(0x40, "AccessorCache", "CreateAccessor"), 1)];
    }

    private static CallTreeFrame Frame(uint rva, string? className, string methodName) => new()
    {
        Module = new("sqlmin"),
        Rva = rva,
        Address = rva,
        Function = new FrameFunction { ClassName = className, MethodName = methodName }
    };
}
