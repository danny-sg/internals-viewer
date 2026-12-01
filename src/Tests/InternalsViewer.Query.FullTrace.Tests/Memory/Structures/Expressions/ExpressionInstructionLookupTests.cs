using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Structures.Expressions;

[Trait("Category", "Unit")]
public class ExpressionInstructionLookupTests
{
    [Theory]
    [InlineData("SqlTsEs", "GetData(CEsExec *,CXVariant *)", true)]
    [InlineData("sqltses", "CValEsConstXVar::EsGetData8(CEsExec *,CXVariant *)", true)]
    [InlineData("SqlTsEs", "CEsExec::GeneralEval4(unsigned __int64 *,CEsExec *,CXVariant *)", false)]
    [InlineData("SqlTsEs", "CEsMDIntrinsic(CEsMDIntrinsicParams *,CDataArray *)", false)]
    [InlineData("sqlmin", "GetData(CEsExec *,CXVariant *)", false)]
    public void An_Instruction_Is_A_SqlTsEs_Function_Taking_An_Executor_And_A_Variant(string module, string signature, bool expected)
        => Assert.Equal(expected, ExpressionInstructionLookup.IsInstruction(module, signature));

    [Theory]
    [InlineData(-1, "GetData", true)]
    [InlineData(-1, "CValEsConstXVar::EsGetData8", true)]
    [InlineData(1, "ManipData", true)]
    [InlineData(3, "SetMultData", true)]
    [InlineData(1, "CTEsCompare<56,56>::BlCompareXcArgArg", false)]
    [InlineData(0, "ESJump", false)]
    [InlineData(1, null, false)]
    public void Loads_And_Stores_Name_An_Operand_By_Index(int count, string? handler, bool expected)
        => Assert.Equal(expected, ExpressionInstructionLookup.IsOperandAccess(count, handler));

    [Theory]
    [InlineData(-1, "GetDataFromXvar8", true)]
    [InlineData(-1, "CValEsConstXVar::EsGetData", true)]
    [InlineData(-1, "GetDataWithBuffer", false)]
    [InlineData(-1, "CValSSTable::EsGetData", false)]
    [InlineData(1, "CValEsConstXVar::EsGetData8", false)]
    public void A_Variant_Load_Reads_A_Variant_Handler_Takes_Directly(int count, string? handler, bool expected)
        => Assert.Equal(expected, ExpressionInstructionLookup.IsVariantLoad(count, handler));
}
