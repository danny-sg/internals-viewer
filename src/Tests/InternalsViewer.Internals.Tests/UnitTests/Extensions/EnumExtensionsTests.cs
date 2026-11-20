using System.ComponentModel;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Internals.Extensions;

namespace InternalsViewer.Internals.Tests.UnitTests.Extensions;

[Trait("Category", "Unit")]
public class EnumExtensionsTests
{
    [Flags]
    private enum Sample
    {
        None = 0,

        [Description("First Flag")]
        First = 1,

        Second = 2,

        [Description("Third Flag")]
        Third = 4
    }

    [Fact]
    public void A_Value_Shows_Its_Description()
        => Assert.Equal("Non-Clustered Hash", IndexType.NonClusteredHash.GetDescription());

    [Fact]
    public void A_Value_Without_A_Description_Shows_Its_Name()
        => Assert.Equal("Second", Sample.Second.GetDescription());

    [Fact]
    public void An_Undefined_Value_Shows_Its_Number()
        => Assert.Equal("200", ((SqlType)200).GetDescription());

    [Fact]
    public void Set_Flags_Show_Their_Descriptions_In_Value_Order()
        => Assert.Equal(["First Flag", "Third Flag"], (Sample.Third | Sample.First).GetFlagDescriptions());

    [Theory]
    [InlineData(SqlType.VarChar, "varchar")]
    [InlineData(SqlType.SqlVariant, "sql_variant")]
    [InlineData(SqlType.DateTimeOffset, "datetimeoffset")]
    public void A_Sql_Type_Is_Named_As_Sql_Server_Names_It(SqlType type, string expected)
        => Assert.Equal(expected, type.GetDescription());
}
