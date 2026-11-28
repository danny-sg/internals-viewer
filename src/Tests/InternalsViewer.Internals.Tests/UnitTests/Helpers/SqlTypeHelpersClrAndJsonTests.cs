using System.Data;
using InternalsViewer.Internals.Converters;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Internals.Metadata.Internals;

namespace InternalsViewer.Internals.Tests.UnitTests.Helpers;

[Trait("Category", "Unit")]
[Trait("Area", "Helpers")]
public class SqlTypeHelpersClrAndJsonTests
{
    [Theory]
    [InlineData(240, SqlDbType.Udt)]
    [InlineData(244, SqlDbType.Json)]
    public void ToSqlType_Maps_Clr_And_Json(byte typeCode, SqlDbType expected)
    {
        Assert.Equal(expected, SqlTypeHelpers.ToSqlType(typeCode));
        Assert.True(SqlTypeHelpers.TryGetSqlType(typeCode, out var sqlType));
        Assert.Equal(expected, sqlType);
    }

    /// <summary>
    /// ti values read from sys.sysrscols on SQL Server 2025: json (244, max length), a CLR type id (240) and a hierarchyid (varbinary(892))
    /// </summary>
    [Theory]
    [InlineData(244, SqlDbType.Json, -1, 8000)]
    [InlineData(240, SqlDbType.Udt, -1, 8000)]
    [InlineData(228517, SqlDbType.VarBinary, 892, 892)]
    public void ToTypeInfo_Maps_Clr_And_Json(int value, SqlDbType expectedType, short expectedMaxLength, short expectedMaxInRowLength)
    {
        var typeInfo = value.ToTypeInfo();

        Assert.Equal(expectedType, typeInfo.DataType);
        Assert.Equal(expectedMaxLength, typeInfo.MaxLength);
        Assert.Equal(expectedMaxInRowLength, typeInfo.MaxInRowLength);
    }

    [Theory]
    [InlineData(250)]
    [InlineData(1)]
    public void ToTypeInfo_Reads_Unknown_Type_As_Varbinary(int value)
    {
        Assert.Equal(SqlDbType.VarBinary, value.ToTypeInfo().DataType);
    }

    [Theory]
    [InlineData(SqlDbType.Json)]
    [InlineData(SqlDbType.Udt)]
    public void BinaryToString_Shows_Types_Without_A_Decoder_As_Hex(SqlDbType type)
    {
        Assert.Equal("0x10000703", DataConverter.BinaryToString([0x10, 0x00, 0x07, 0x03], type));
    }
}
