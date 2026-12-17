using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Allocation.Attribution;

[Trait("Category", "Unit")]
public class AllocationNameMapTests
{
    private const string PrefetchSite = "prfchmgr.cpp:526";

    [Fact]
    public void A_Creating_Function_That_Always_Allocates_At_One_Site_Names_Its_Allocations()
        => Assert.Equal("PrefetchBuffer",
                        GetName([("CPrefetchMgr::CreateBuffer", PrefetchSite), ("CPrefetchMgr::CreateBuffer", PrefetchSite)]));

    [Fact]
    public void A_Function_That_Allocates_At_More_Than_One_Site_Names_Nothing()
        => Assert.Null(GetName([("CPrefetchMgr::CreateBuffer", PrefetchSite), ("CPrefetchMgr::CreateBuffer", "prfchmgr.cpp:530")]));

    [Fact]
    public void An_Allocation_Without_A_Site_Names_Nothing()
        => Assert.Null(GetName([("CPrefetchMgr::CreateBuffer", PrefetchSite), ("CPrefetchMgr::CreateBuffer", null)]));

    [Fact]
    public void A_Function_That_Does_Not_Create_Or_Initialise_Names_Nothing()
        => Assert.Null(GetName([("CPrefetchMgr::SetupPrefetch", PrefetchSite)]));

    [Theory]
    [InlineData("CPrefetchMgr::CreateBuffer", "PrefetchBuffer")]
    [InlineData("SqlAutoXactFactory::CreateNewAutoReadOnlyXact", "AutoReadOnlyXact")]
    [InlineData("XactWorkspace::CreateNewXactWorkspace", "XactWorkspace")]
    [InlineData("CMEDIdentity::Create", "MEDIdentity")]
    [InlineData("IndexDataSetSession::InitializeCommon", "IndexDataSetSessionCommon")]
    [InlineData("PageCache::InitPageCache", "PageCache")]
    [InlineData("CreateAccessorCommon", "AccessorCommon")]
    [InlineData("CEsCompFullCompile::InitEvalPtrImpl<CXCodeInst>", "CXCodeInst")]
    public void A_Name_Joins_The_Class_To_What_The_Function_Creates(string function, string expected)
        => Assert.Equal(expected, AllocationNameMap.GetName(FrameFunction.Parse("sqlmin", function)));

    [Fact]
    public void Initialize_Is_Not_Read_As_Init()
        => Assert.Null(AllocationNameMap.GetName(FrameFunction.Parse("sqlmin", "Initialize")));

    [Fact]
    public void A_Block_Handed_Out_From_A_Pool_Is_Named_By_The_Type_Of_The_Pool()
    {
        const string function = "LockManager::GetLockOwnerBlocks";

        var pools = new PoolBlockTable(new() { [function] = new PoolFunction(function, "LockOwner") });

        var names = new AllocationNameMap(_ => FrameFunction.Parse("sqlmin", function),
                                          [],
                                          new AllocationTypeTable([]),
                                          pools);

        Assert.Equal("LockOwner", names.GetName(0));
    }

    private static string? GetName((string Function, string? Site)[] allocations)
    {
        var names = AllocationNameMap.GetNames(allocations.Select(a => ((FrameFunction?)FrameFunction.Parse("sqlmin", a.Function),
                                                                       a.Site)));

        return names.Values.SingleOrDefault();
    }
}
