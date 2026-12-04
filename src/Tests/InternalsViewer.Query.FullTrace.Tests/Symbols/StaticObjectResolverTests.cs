using InternalsViewer.Query.FullTrace.Symbols;

namespace InternalsViewer.Query.FullTrace.Tests.Symbols;

[Trait("Category", "Unit")]
public class StaticObjectResolverTests
{
    [Theory]
    [InlineData("CValQPNull::x_valQPNull", "CValQPNull")]
    [InlineData("TCValSSInRowExprFilter<56,0,1>::x_value", "TCValSSInRowExprFilter<Int,0,1>")]
    [InlineData("Outer<Inner::Part>::x_value", "Outer<Inner::Part>")]
    public void A_Static_Member_Names_Its_Class(string name, string expected)
        => Assert.Equal(expected, StaticObjectResolver.GetClassName(name));

    [Theory]
    [InlineData("g_value")]
    [InlineData("CValQPNull::`vftable'")]
    [InlineData("::x_value")]
    public void A_Global_Or_A_Compiler_Generated_Name_Has_No_Class(string name)
        => Assert.Null(StaticObjectResolver.GetClassName(name));
}
