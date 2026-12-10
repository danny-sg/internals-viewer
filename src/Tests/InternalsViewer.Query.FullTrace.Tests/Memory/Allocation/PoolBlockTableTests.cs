using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Allocation;

[Trait("Category", "Unit")]
public class PoolBlockTableTests
{
    private const string LockBlocks = "LockManager::GetLockBlocks";

    private const string LockOwnerBlocks = "LockManager::GetLockOwnerBlocks";

    private const string LockInternal = "lck_lockInternal<0>";

    [Fact]
    public void A_Pool_Function_Gives_The_Type_Of_The_Block_It_Hands_Out()
    {
        var table = Read("LockManager::GetLockBlocks|Lock|Return");

        Assert.Equal("Lock", table.GetBlockType("LockManager::GetLockBlocks"));
        Assert.Null(table.GetBlockType("LockManager::GetLockOwnerBlocks"));
    }

    [Theory]
    [InlineData("LockManager::GetLockBlocks")]
    [InlineData("LockManager::GetLockBlocks|Lock")]
    [InlineData("LockManager::GetLockBlocks|Lock|0x80")]
    [InlineData("LockManager::GetLockBlocks|Lock|1")]
    [InlineData("LockManager::GetLockBlocks|Lock|Return, Transaction Lock")]
    [InlineData("LockManager::GetLockBlocks|Lock|Return|0x80")]
    [InlineData("|Lock|Return")]
    [InlineData("LockManager::GetLockBlocks||Return")]
    public void A_Line_That_Is_Not_A_Function_A_Type_And_An_Address_Is_Refused(string line)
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
        var table = Read($"{LockBlocks}|Lock|Return");

        Assert.Equal(new PoolFunction(LockBlocks, "Lock"), table.GetFunction(LockBlocks));
        Assert.Null(table.GetFunction(LockOwnerBlocks));
    }

    [Fact]
    public void A_Function_Adding_Its_Block_To_A_Transaction_Lock_List_Hands_It_Out_There()
    {
        var table = Read($"{LockInternal}|LockOwner|Transaction Lock");

        Assert.Equal(new PoolFunction(LockInternal, "LockOwner", PoolAddressSource.TransactionLock), table.GetFunction(LockInternal));
    }

    [Fact]
    public void A_Function_Releasing_A_Lock_Owner_Is_Read_As_A_Lock_Release()
    {
        const string RemoveGrantedOwner = "LockOwner::RemoveGrantedLockOwner";

        var table = Read($"{RemoveGrantedOwner}|LockOwner|Lock Release");

        Assert.Equal(new PoolFunction(RemoveGrantedOwner, "LockOwner", PoolAddressSource.LockRelease),
                     table.GetFunction(RemoveGrantedOwner));
    }

    [Fact]
    public void A_Pool_Function_Missing_From_The_Symbols_Is_Reported()
    {
        var table = Read($"{LockBlocks}|Lock|Return\r\n{LockOwnerBlocks}|LockOwner|Return");

        Assert.Equal([LockOwnerBlocks], table.GetMissingFunctions([new PoolFunction(LockBlocks, "Lock")]));
    }

    private static PoolBlockTable Read(string line)
        => PoolBlockTable.Read(new StringReader($"Version|All\r\n# A comment\r\nFunction|Type|Address\r\n{line}\r\n"));
}
