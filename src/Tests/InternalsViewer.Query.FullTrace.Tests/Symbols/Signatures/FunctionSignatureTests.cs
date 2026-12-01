using InternalsViewer.Query.Events.Parsing;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols.Signatures;

[Trait("Category", "Unit")]
public class FunctionSignatureTests
{
    [Fact]
    public void A_Member_Function_Is_Read_From_Its_Decorated_Name()
    {
        var signature = FunctionSignatureHelper.Parse("CQScanRangeNew::SetRange(unsigned __int64 *)",
                                                      "?SetRange@CQScanRangeNew@@IEAAXPEA_K@Z");

        Assert.NotNull(signature);
        Assert.Equal(FunctionType.Member, signature.Type);
        Assert.Equal("void", signature.ReturnType);
        Assert.Equal(["unsigned __int64 *"], signature.Parameters);
    }

    [Fact]
    public void A_Static_Member_Function_Has_No_This()
    {
        var signature = FunctionSignatureHelper.Parse(
            "CQScanNew::GetRowOrReQualifyHelper(CQScanNew *,unsigned __int64 *,unsigned __int64 *,bool)",
            "?GetRowOrReQualifyHelper@CQScanNew@@SAJPEAV1@PEA_K1_N@Z");

        Assert.NotNull(signature);
        Assert.Equal(FunctionType.Static, signature.Type);
        Assert.Equal("long", signature.ReturnType);
        Assert.Equal(["CQScanNew *", "unsigned __int64 *", "unsigned __int64 *", "bool"], signature.Parameters);
    }

    [Fact]
    public void Enum_Parameters_Are_Marked_From_The_Decorated_Name()
    {
        var signature = FunctionSignatureHelper.Parse(
            "BPool::Get(RecoveryUnit &,PageId const &,int &,LatchBase::LATCH_TYPE,LatchSuspendInfo *,bool)",
            "?Get@BPool@@QEAAPEAUBUF@@AEAVRecoveryUnit@@AEBVPageId@@AEAHW4LATCH_TYPE@LatchBase@@PEAVLatchSuspendInfo@@_N@Z");

        Assert.NotNull(signature);
        Assert.Equal(["RecoveryUnit &", "PageId const &", "int &", "enum LatchBase::LATCH_TYPE", "LatchSuspendInfo *", "bool"],
                     signature.Parameters);
    }

    [Fact]
    public void An_Enum_Scoped_By_A_Name_Back_Reference_Is_Marked()
    {
        var signature = FunctionSignatureHelper.Parse("LatchBase::Release(LatchBase::LATCH_TYPE)",
                                                      "?Release@LatchBase@@QEAA_NW4LATCH_TYPE@1@@Z");

        Assert.NotNull(signature);
        Assert.Equal(["enum LatchBase::LATCH_TYPE"], signature.Parameters);
        Assert.Equal("bool", signature.ReturnType);
    }

    [Fact]
    public void An_Enum_Returned_By_Value_Is_Named_With_Its_Scope()
    {
        var signature = FunctionSignatureHelper.Parse(
            "LatchBase::AcquireInternal(LatchBase::LATCH_TYPE,unsigned long,LatchSuspendInfo *,LatchBase::SubLatchInfo *,"
            + "LatchBase::Releasor,unsigned __int64 *,SOS_LsAccessCache *,LatchBase::LatchYieldBehavior)",
            "?AcquireInternal@LatchBase@@AEAA?AW4AcquireResult@1@W4LATCH_TYPE@1@KPEAVLatchSuspendInfo@@PEAUSubLatchInfo@1@"
            + "W4Releasor@1@PEA_KPEAVSOS_LsAccessCache@@W4LatchYieldBehavior@1@@Z");

        Assert.NotNull(signature);
        Assert.Equal("enum LatchBase::AcquireResult", signature.ReturnType);
        Assert.Equal(["enum LatchBase::LATCH_TYPE", "enum LatchBase::Releasor", "enum LatchBase::LatchYieldBehavior"],
                     signature.Parameters.Where(p => p.StartsWith(FunctionSignature.EnumPrefix, StringComparison.Ordinal)));
    }

    [Fact]
    public void A_Class_Returned_By_Value_Is_Named_And_Written_Through_A_Buffer()
    {
        var signature = FunctionSignatureHelper.Parse("BlobNode::ChildPID(int)", "?ChildPID@BlobNode@@QEBA?AVPageId@@H@Z");

        Assert.NotNull(signature);
        Assert.Equal("PageId", signature.ReturnType);
        Assert.True(signature.HasReturnBuffer);
    }

    [Fact]
    public void A_Pointer_To_A_Class_Is_Named()
    {
        var signature = FunctionSignatureHelper.Parse("Record::GetBackPtr(void)", "?GetBackPtr@Record@@QEBAPEFBURowId@@XZ");

        Assert.NotNull(signature);
        Assert.Equal("RowId const *", signature.ReturnType);
        Assert.False(signature.HasReturnBuffer);
    }

    [Fact]
    public void A_Virtual_Member_Returning_Bool_Is_Decoded()
    {
        var signature = FunctionSignatureHelper.Parse("CFoo::IsReady(void)", "?IsReady@CFoo@@UEBA_NXZ");

        Assert.NotNull(signature);
        Assert.Equal(FunctionType.Member, signature.Type);
        Assert.Equal("bool", signature.ReturnType);
        Assert.Empty(signature.Parameters);
    }

    [Fact]
    public void A_Free_Function_Has_No_This()
    {
        var signature = FunctionSignatureHelper.Parse("GetHoBtLockInternal(int)", "?GetHoBtLockInternal@@YAHH@Z");

        Assert.NotNull(signature);
        Assert.Equal(FunctionType.Free, signature.Type);
        Assert.Equal("int", signature.ReturnType);
    }

    [Fact]
    public void A_Static_Member_Of_A_Template_Is_Found_Past_The_Template_Arguments()
    {
        var signature = FunctionSignatureHelper.Parse("Filter<int>::Apply(int)", "?Apply@?$Filter@H@@SAXH@Z");

        Assert.NotNull(signature);
        Assert.Equal(FunctionType.Static, signature.Type);
    }

    [Fact]
    public void Without_A_Decorated_Name_A_Scoped_Function_Is_Assumed_To_Be_A_Member()
    {
        var signature = FunctionSignatureHelper.Parse("CFoo::Bar(int)", null);

        Assert.NotNull(signature);
        Assert.Equal(FunctionType.Member, signature.Type);
        Assert.Null(signature.ReturnType);
    }

    [Fact]
    public void The_Type_Of_A_Function_Is_Read_From_Its_Decorated_Name()
    {
        Assert.Equal(FunctionType.Member, FunctionSignature.GetFunctionType("?IsReady@CFoo@@UEBA_NXZ"));
        Assert.Equal(FunctionType.Static, FunctionSignature.GetFunctionType("?GetRowOrReQualifyHelper@CQScanNew@@SAJPEAV1@PEA_K1_N@Z"));
        Assert.Equal(FunctionType.Free, FunctionSignature.GetFunctionType("?GetHoBtLockInternal@@YAHH@Z"));
        Assert.Null(FunctionSignature.GetFunctionType("GetHoBtLockInternal"));
    }

    [Fact]
    public void Template_Arguments_Do_Not_Split_Parameters()
    {
        var signature = FunctionSignatureHelper.Parse("Foo(Map<int,long>,char *)", "?Foo@@YAXV?$Map@HJ@@PEAD@Z");

        Assert.NotNull(signature);
        Assert.Equal(["Map<int,long>", "char *"], signature.Parameters);
    }

    [Fact]
    public void An_Enum_Passed_By_Reference_Is_Marked_As_An_Enum()
    {
        var signature = FunctionSignatureHelper.Parse(
            "GetHoBtLockInternal(XDES *,unsigned __int64,HoBtAccess &,LCK_MODE &)",
            "?GetHoBtLockInternal@@YA?AW4LCK_RESULT@@PEAVXDES@@_KAEAVHoBtAccess@@AEAW4LCK_MODE@@@Z");

        Assert.NotNull(signature);
        Assert.Equal(["XDES *", "unsigned __int64", "HoBtAccess &", "enum LCK_MODE &"], signature.Parameters);
        Assert.Equal("enum LCK_RESULT", signature.ReturnType);
    }

    [Fact]
    public void A_Signature_Without_A_Parameter_List_Is_Not_Parsed()
    {
        Assert.Null(FunctionSignatureHelper.Parse("CFoo::Bar", null));
    }

    [Fact]
    public void A_Class_Returned_By_Reference_Keeps_The_Reference()
    {
        var signature = FunctionSignatureHelper.Parse("BUF::GetPage(void)", "?GetPage@BUF@@QEAAAEAVPage@@XZ");

        Assert.NotNull(signature);
        Assert.Equal("Page &", signature.ReturnType);
        Assert.False(signature.HasReturnBuffer);
    }

    [Fact]
    public void A_Class_Returned_By_Pointer_Keeps_The_Pointer()
    {
        var signature = FunctionSignatureHelper.Parse("CPageInfo::GetOwner(void)", "?GetOwner@CPageInfo@@QEBAPEAVIMemObj@@XZ");

        Assert.NotNull(signature);
        Assert.Equal("IMemObj *", signature.ReturnType);
    }

    [Fact]
    public void An_Enum_Return_Scope_Can_Refer_Back_To_The_Function_Names()
    {
        var signature = FunctionSignatureHelper.Parse("Outer::GetMode(void)", "?GetMode@Outer@@QEAA?AW4Mode@Inner@1@XZ");

        Assert.NotNull(signature);
        Assert.Equal("enum Outer::Inner::Mode", signature.ReturnType);
    }

    [Fact]
    public void An_Enum_Return_Scope_Can_Refer_Back_To_An_Earlier_Scope()
    {
        var signature = FunctionSignatureHelper.Parse("Outer::GetMode(void)", "?GetMode@Outer@@QEAA?AW4Mode@Inner@3@XZ");

        Assert.NotNull(signature);
        Assert.Equal("enum Inner::Inner::Mode", signature.ReturnType);
    }

    [Fact]
    public void An_Enum_Return_Scope_Past_The_Known_Names_Is_A_Plain_Enum()
    {
        var signature = FunctionSignatureHelper.Parse("Outer::GetMode(void)", "?GetMode@Outer@@QEAA?AW4Mode@7@XZ");

        Assert.NotNull(signature);
        Assert.Equal("enum", signature.ReturnType);
    }

    [Fact]
    public void Parsing_Into_A_Pool_That_Holds_The_Names_Does_Not_Allocate()
    {
        const string owner = "CPageInfo::GetOwner(void)";

        const string ownerDecorated = "?GetOwner@CPageInfo@@QEBAPEAVIMemObj@@XZ";

        const string acquire = "LatchBase::Acquire(LatchBase::LATCH_TYPE)";

        const string acquireDecorated = "?Acquire@LatchBase@@QEAA?AW4AcquireResult@1@W4LATCH_TYPE@1@@Z";

        var strings = new StringInternPool();

        var parameters = new List<string>();

        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            parameters.Clear();

            FunctionSignature.TryParse(owner, ownerDecorated, strings, parameters, out _, out _, out _);

            FunctionSignature.TryParse(acquire, acquireDecorated, strings, parameters, out _, out _, out _);
        });

        Assert.Equal(["enum LatchBase::LATCH_TYPE"], parameters);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void Hashing_Parameters_And_Reading_The_Function_Type_Does_Not_Allocate()
    {
        var allocated = AllocationHelper.GetAllocatedBytes(() =>
        {
            FunctionSignature.HashParameters("FCB::CheckPageId(PageId,PageId)");

            FunctionSignature.GetFunctionType("?CheckPageId@FCB@@QEAA_NVPageId@@0@Z");
        });

        Assert.Equal(0, allocated);
    }
}
