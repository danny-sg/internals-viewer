using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols;

[Trait("Category", "Unit")]
public class TemplateArgumentTableTests
{
    [Theory]
    [InlineData("CTEsCompare<56,56>::BlCompareXcArgArg", "CTEsCompare<Int,Int>::BlCompareXcArgArg")]
    [InlineData("CTEsArith<0,167,167,1,0>::RsltArith", "CTEsArith<0,VarChar,VarChar,1,0>::RsltArith")]
    [InlineData("CTEsConvert<56,127>::RsltConvert", "CTEsConvert<Int,BigInt>::RsltConvert")]
    [InlineData("Holder<CTEsConvertToStr<56>>::Run", "Holder<CTEsConvertToStr<Int>>::Run")]
    public void A_Type_Argument_Is_Shown_As_The_Type_Name(string name, string expected)
        => Assert.Equal(expected, TemplateArgumentTable.Default.Apply(name));

    [Theory]
    [InlineData("Spinlock<35,1,268435714>::GetIntoHolder")]
    [InlineData("CTEsCompare<56>::Compare")]
    [InlineData("CQScanTableScanNew::GetRow")]
    public void A_Name_Without_A_Matching_Template_Is_Left_As_It_Is(string name)
        => Assert.Equal(name, TemplateArgumentTable.Default.Apply(name));

    [Fact]
    public void An_Unknown_Argument_Role_Is_Refused()
        => Assert.Throws<InvalidDataException>(() => TemplateArgumentTable.Load(new StringReader("Version|All\nCTEsCompare|Number")));
}
