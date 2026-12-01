using InternalsViewer.Query.FullTrace.Memory.Structures.Expressions;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Structures.Expressions;

[Trait("Category", "Unit")]
public class ExpressionOperandMapTests
{
    [Fact]
    public void A_Variant_Load_Counts_Only_The_Operands_No_Store_Or_Other_Load_Uses()
    {
        (int, int, string?)[] instructions =
        [
            (-1, 0, "GetDataFromXvar"),
            (0, 1, "Case"),
            (1, 2, "CTEsCompare<167,167>::BlCompareXcArgArg"),
            (-1, 1, "CValEsConstXVar::EsGetData"),
            (-1, 3, "CValEsConstXVar::EsGetData8"),
            (0, 0, null),
            (-1, 2, "CValEsConstXVar::EsGetData8"),
            (1, 0, "SetMultData"),
            (0, 0, null)
        ];

        Assert.Equal([1, -1, -1, 2, 4, -1, 3, 0, -1], ExpressionOperandMap.Map(instructions, 5));
    }

    [Fact]
    public void A_Variant_Load_Counts_The_Operands_The_Program_Marks_As_Direct_When_It_Has_Them()
    {
        (int, int, string?)[] instructions =
        [
            (-1, 0, "GetDataFromXvar"),
            (-1, 1, "CValEsConstXVar::EsGetData"),
            (1, 0, "SetMultData")
        ];

        Assert.Equal([1, 2, 0, 2, 3, 0],
                     [.. ExpressionOperandMap.Map(instructions, 4), .. ExpressionOperandMap.Map(instructions, 4, [2, 3])]);
    }

    [Fact]
    public void Generic_Loads_And_Stores_Use_The_Operand_Index_As_It_Is()
    {
        (int, int, string?)[] instructions =
        [
            (-1, 0, "GetDataFromXvar8"),
            (-1, 1, "CValEsConstXVar::EsGetData8"),
            (1, 0, "CTEsArith<4,56,56,1,0>::RsltArithArgArg"),
            (-1, 2, "CValEsConstXVar::EsGetData8"),
            (0, 0, "AccumStep"),
            (-1, 6, "GetData"),
            (-1, 5, "CValSSTable::EsGetData"),
            (1, 0, "SetMultData")
        ];

        Assert.Equal([1, 2, -1, 3, -1, 6, 5, 0], ExpressionOperandMap.Map(instructions, 7));
    }
}
