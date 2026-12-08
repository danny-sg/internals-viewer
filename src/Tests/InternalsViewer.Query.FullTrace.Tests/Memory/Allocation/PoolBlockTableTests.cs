using InternalsViewer.Query.FullTrace.Memory.Allocation;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Allocation;

[Trait("Category", "Unit")]
public class PoolBlockTableTests
{
    private const string LockBlocks = "LockManager::GetLockBlocks";

    private const string LockOwnerBlocks = "LockManager::GetLockOwnerBlocks";

    [Fact]
    public void A_Pool_Function_Gives_The_Type_Of_The_Block_It_Hands_Out()
    {
        var table = Read("LockManager::GetLockBlocks|Lock");

        Assert.Equal("Lock", table.GetBlockType("LockManager::GetLockBlocks"));
        Assert.Null(table.GetBlockType("LockManager::GetLockOwnerBlocks"));
    }

    [Theory]
    [InlineData("LockManager::GetLockBlocks")]
    [InlineData("LockManager::GetLockBlocks|Lock|0x80")]
    [InlineData("|Lock")]
    [InlineData("LockManager::GetLockBlocks|")]
    public void A_Line_That_Is_Not_A_Function_And_A_Type_Is_Refused(string line)
        => Assert.Throws<InvalidDataException>(() => Read(line));

    [Fact]
    public void The_Lock_Manager_Hands_Out_Lock_Owners_And_Locks_From_Pools()
        => Assert.Equal(("LockOwner", "Lock"),
                        (PoolBlockTable.Default.GetBlockType("LockManager::GetLockOwnerBlocks"),
                         PoolBlockTable.Default.GetBlockType("LockManager::GetLockBlocks")));

    [Fact]
    public void The_HoBt_Factory_Hands_Out_Visible_HoBts_From_A_Free_List()
        => Assert.Equal("VisibleHoBt", PoolBlockTable.Default.GetBlockType("HoBtFactory::GetFreeHoBt"));

    [Fact]
    public void A_Symbol_The_Table_Names_Is_A_Pool_Function_Handing_Out_Its_Type()
    {
        var table = Read($"{LockBlocks}|Lock");

        Assert.Equal(new PoolFunction(LockBlocks, "Lock"), table.GetFunction(LockBlocks));
        Assert.Null(table.GetFunction(LockOwnerBlocks));
    }

    [Fact]
    public void A_Pool_Function_Missing_From_The_Symbols_Is_Reported()
    {
        var table = Read($"{LockBlocks}|Lock\r\n{LockOwnerBlocks}|LockOwner");

        Assert.Equal([LockOwnerBlocks], table.GetMissingFunctions([new PoolFunction(LockBlocks, "Lock")]));
    }

    private static PoolBlockTable Read(string line)
        => PoolBlockTable.Read(new StringReader($"Version|All\r\n# A comment\r\nFunction|Type\r\n{line}\r\n"));
}
