using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.FullTrace.Replay.Functions;

namespace InternalsViewer.Query.FullTrace.Tests.Replay.Functions;

[Trait("Category", "Unit")]
public class InstanceMethodLookupTests
{
    [Fact]
    public void A_Member_Function_Takes_Its_Iterator_As_This()
    {
        Assert.Equal(0, Register("CQScanRangeNew::Open(unsigned __int64 *)", "?Open@CQScanRangeNew@@UEAAXPEA_K@Z"));
    }

    [Fact]
    public void A_Static_Function_Takes_Its_Iterator_When_The_First_Argument_Is_One()
    {
        Assert.Equal(0, Register("CQScanNew::GetRowOrReQualifyHelper(CQScanNew *,unsigned __int64 *,unsigned __int64 *,bool)",
                                 "?GetRowOrReQualifyHelper@CQScanNew@@SAJPEAV1@PEA_K1_N@Z"));
    }

    [Fact]
    public void A_Static_Function_Without_An_Iterator_Argument_Is_Not_Tracked()
    {
        Assert.Null(Register("CQScanFoo::Open(int)", "?Open@CQScanFoo@@SAXH@Z"));
    }

    [Fact]
    public void A_Function_Without_A_Decorated_Name_Is_Tracked_By_Its_Name_Alone()
    {
        Assert.Equal(0, Register("CQScanFoo::Open(int)", string.Empty));
    }

    [Fact]
    public void A_Static_Function_Takes_The_First_Plan_Object_Among_Its_Arguments()
    {
        Assert.Equal(1, Register("CBpXte::CreateBatchIterators(CBpContext *,CXte *,CXte *,int)",
                                 "?CreateBatchIterators@CBpXte@@CAXPEAVCBpContext@@PEAVCXte@@1H@Z"));
    }

    [Fact]
    public void An_Open_Reached_Through_Its_Helper_Is_An_Iterator_Method()
    {
        Assert.True(InstanceMethodLookup.IsInstanceMethod("CQScanSortNew::OpenHelper"));
        Assert.False(InstanceMethodLookup.IsInstanceMethod("CQScanSortNew::BuildSortTable"));
    }

    [Fact]
    public void Checking_A_Symbol_Name_Does_Not_Allocate()
    {
        string[] names = ["CQScanTableScanNew::GetRow", "CXteTableScan::QScanGet", "BPool::Get", "operator new"];

        var count = 0;

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            count = 0;

            foreach (var name in names)
            {
                count += InstanceMethodLookup.IsInstanceMethod(name) ? 1 : 0;
            }
        });

        Assert.Equal(2, count);
        Assert.Equal(0, allocated);
    }

    private static int? Register(string signature, string decoratedName)
        => InstanceMethodLookup.GetInstanceRegister(FunctionSignatureHelper.Parse(signature, decoratedName));
}
