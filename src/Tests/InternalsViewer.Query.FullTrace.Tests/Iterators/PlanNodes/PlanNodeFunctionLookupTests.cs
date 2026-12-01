using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Enums;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;

namespace InternalsViewer.Query.FullTrace.Tests.Iterators.PlanNodes;

[Trait("Category", "Unit")]
public class PlanNodeFunctionLookupTests
{
    [Fact]
    public void Batch_Iterators_Are_Found_By_Their_Factory_And_The_Call_That_Hands_Over_A_Batch()
        => Assert.Equal([PlanNodeFunctionType.Iterator, PlanNodeFunctionType.BatchIterator, null, PlanNodeFunctionType.BatchFactory],
                        Types("CQScanHash::GetRow", "CBpQScanFilter::BpGetBatchData", "CBpQScanFilter::BpOpen", "CBpXteFilter::PbpqsGet"));

    [Fact]
    public void Every_Iterator_Method_Of_The_Batch_Helper_Is_A_Batch_Helper_Call()
        => Assert.Equal([PlanNodeFunctionType.BatchHelper, PlanNodeFunctionType.BatchHelper, PlanNodeFunctionType.Iterator],
                        Types("CQScanBatchHelper::GetRow", "CQScanBatchHelper::Open", "CQScanHash::GetRow"));

    [Fact]
    public void An_Open_Reached_Through_Its_Helper_Is_An_Iterator_Call()
        => Assert.Equal([PlanNodeFunctionType.Iterator, null], Types("CQScanSortNew::OpenHelper", "CQScanSortNew::BuildSortTable"));

    [Fact]
    public void Constructors_And_The_Query_Teardown_Are_Found_By_Name()
        => Assert.Equal([PlanNodeFunctionType.Constructor, PlanNodeFunctionType.Teardown, null],
                        Types("CQScanHash::CQScanHash", "CQueryScan::DestroyQuery", "CQueryScan::GetRow"));

    [Fact]
    public void Plan_Objects_Are_Known_By_Their_VTables()
    {
        var vtables = new Dictionary<ulong, string[]>
        {
            [0x7000] = ["CXteHash"],
            [0x7100] = ["CBpXteFilter"],
            [0x7200] = ["CQScanHash"]
        };

        var planObjects = PlanNodeFunctionLookup.GetPlanObjects(vtables).OrderBy(p => p.Key).Select(p => (p.Key, p.Value));

        (ulong, PlanObjectClass)[] expected = [(0x7000, PlanObjectClass.Row), (0x7100, PlanObjectClass.Batch)];

        Assert.Equal(expected, planObjects);
    }

    [Fact]
    public void A_Shared_Vtable_Is_A_Plan_Object_When_Any_Of_Its_Classes_Is()
    {
        var vtables = new Dictionary<ulong, string[]> { [0x7000] = ["CQScanHash", "CXteHash"] };

        Assert.Equal(PlanObjectClass.Row, PlanNodeFunctionLookup.GetPlanObjects(vtables)[0x7000]);
    }

    [Fact]
    public void Looking_Up_A_Function_Type_Does_Not_Allocate()
    {
        string[] names = ["CQScanHash::GetRow", "CBpQScanFilter::BpGetBatchData", "CQScanSortNew::CQScanSortNew", "BPool::Get"];

        var count = 0;

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            count = 0;

            foreach (var name in names)
            {
                count += PlanNodeFunctionLookup.GetFunctionType(name) is null ? 0 : 1;
            }
        });

        Assert.Equal(3, count);
        Assert.Equal(0, allocated);
    }

    private static PlanNodeFunctionType?[] Types(params string[] names) => [.. names.Select(n => PlanNodeFunctionLookup.GetFunctionType(n))];
}
