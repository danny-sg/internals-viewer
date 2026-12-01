using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.BufferPool.Enums;
using InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Bindings;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.BufferPool;

[Trait("Category", "Unit")]
public class BufferPoolFunctionLookupTests
{
    [Fact]
    public void Gets_And_Page_Read_Completions_Are_Found_By_Name()
    {
        string[] names = ["BPool::Get", "BPool::GetFromDisk", "FCB::PostRead", "BPool::ReadPageCompletion"];

        Assert.Equal([BufferPoolFunctionType.Get, null, BufferPoolFunctionType.PostRead, null],
                     names.Select(n => BufferPoolFunctionLookup.GetFunctionType(n)));
    }

    [Fact]
    public void Looking_Up_A_Symbol_Name_Does_Not_Allocate()
    {
        string[] names = ["BPool::Get", "FCB::PostRead", "CQScanTableScanNew::GetRow"];

        var count = 0;

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            count = 0;

            foreach (var name in names)
            {
                count += BufferPoolFunctionLookup.GetFunctionType(name) is null ? 0 : 1;
            }
        });

        Assert.Equal(2, count);
        Assert.Equal(0, allocated);
    }
}
