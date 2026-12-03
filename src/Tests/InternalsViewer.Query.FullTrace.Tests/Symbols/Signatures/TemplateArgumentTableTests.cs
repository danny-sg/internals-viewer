using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols.Signatures;

[Trait("Category", "Unit")]
public class TemplateArgumentTableTests
{
    private const string NamedTable = "Version|All\nCTEsArith|names[0=Add;1=Subtract;2=Multiply;4=Modulo;9=Exclusive Or],Type,Type,-,-";

    [Theory]
    [InlineData("CTEsCompare<56,56>::BlCompareXcArgArg", "CTEsCompare<Int,Int>::BlCompareXcArgArg")]
    [InlineData("CTEsArith<0,167,167,1,0>::RsltArith", "CTEsArith<Add,VarChar,VarChar,1,0>::RsltArith")]
    [InlineData("CTEsConvert<56,127>::RsltConvert", "CTEsConvert<Int,BigInt>::RsltConvert")]
    [InlineData("Holder<CTEsConvertToStr<56>>::Run", "Holder<CTEsConvertToStr<Int>>::Run")]
    [InlineData("CTEsConvertVarTimeToStr<42>::RsltConvertArg", "CTEsConvertVarTimeToStr<DateTime2>::RsltConvertArg")]
    public void A_Type_Argument_Is_Shown_As_The_Type_Name(string name, string expected)
        => Assert.Equal(expected, TemplateArgumentTable.Default.Apply(name));

    [Theory]
    [InlineData("CTEsIntrinsic<423,62>::RsltIntrinsicArg", "CTEsIntrinsic<Square Root,Float>::RsltIntrinsicArg")]
    [InlineData("CTEsUnaryArith<5,56>::RsltArithArg", "CTEsUnaryArith<Negate,Int>::RsltArithArg")]
    [InlineData("GreatestLeast<1>", "GreatestLeast<Least>")]
    public void An_Expression_Function_Is_Shown_By_Its_Name(string name, string expected)
        => Assert.Equal(expected, TemplateArgumentTable.Default.Apply(name));

    [Theory]
    [InlineData("CTEsArith<1,56,56,1,0>::RsltArithArgArg", "CTEsArith<Subtract,Int,Int,1,0>::RsltArithArgArg")]
    [InlineData("CTEsArith<9,127,127,1,0>::RsltArithArgArg", "CTEsArith<Exclusive Or,BigInt,BigInt,1,0>::RsltArithArgArg")]
    [InlineData("CTEsArith<5,56,56,1,0>::RsltArithArgArg", "CTEsArith<5,Int,Int,1,0>::RsltArithArgArg")]
    public void A_Named_Argument_Is_Shown_As_Its_Name(string name, string expected)
        => Assert.Equal(expected, TemplateArgumentTable.Load(new StringReader(NamedTable)).Apply(name));

    [Theory]
    [InlineData("Subtract", 1)]
    [InlineData("Exclusive Or", 9)]
    [InlineData("4", 4)]
    public void A_Named_Argument_Reads_Back_As_Its_Value(string argument, long expected)
    {
        var role = TemplateArgumentTable.Load(new StringReader(NamedTable)).GetRoles("CTEsArith")![0];

        Assert.True(role.TryGetValue(argument, out var value));

        Assert.Equal(expected, value);
    }

    [Fact]
    public void Applying_A_Named_Argument_Twice_Changes_Nothing()
    {
        var table = TemplateArgumentTable.Load(new StringReader(NamedTable));

        var name = table.Apply("CTEsArith<2,56,56,1,0>::RsltArithArgArg");

        Assert.Equal(name, table.Apply(name));
    }

    [Theory]
    [InlineData("CTEsArith|names[0=Add<1>]")]
    [InlineData("CTEsArith|names[x=Add]")]
    [InlineData("CTEsArith|names[0=Add;0=Subtract]")]
    [InlineData("CTEsArith|names[0=7]")]
    [InlineData("CTEsArith|names[0=Add")]
    public void A_Name_That_Is_Not_Words_Is_Refused(string line)
        => Assert.Throws<InvalidDataException>(() => TemplateArgumentTable.Load(new StringReader($"Version|All\n{line}")));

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
