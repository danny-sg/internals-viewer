using System.Data;
using System.Data.SqlTypes;
using InternalsViewer.Internals.Converters;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Records;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Internals.Metadata.Structures;
using InternalsViewer.Internals.Services.Loaders.Records.Cd;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Internals.Tests.UnitTests.Converters;

/// <summary>
/// Row and page compressed decimal / numeric values. The bytes are from compressed tables on SQL Server 2025 (DBCC PAGE
/// option 3 gives the expected value)
/// </summary>
/// <remarks>
/// First byte: sign in the top bit (set is positive), power of ten in the low 7 bits biased by 64. The rest is the digits in
/// groups of 10 bits (three digits each) with the decimal point after the first digit, trailing zero bytes cut off.
/// </remarks>
[Trait("Category", "Unit")]
[Trait("Area", "Converters")]
public class CompressedDecimalTests
{
    [Theory]
    [InlineData("", 10, 2, "0.00")]
    [InlineData("C019", 10, 2, "1.00")]
    [InlineData("4019", 10, 2, "-1.00")]
    [InlineData("BE19", 10, 2, "0.01")]
    [InlineData("3E19", 10, 2, "-0.01")]
    [InlineData("BF19", 10, 2, "0.10")]
    [InlineData("BF7D", 10, 2, "0.50")]
    [InlineData("3F7D", 10, 2, "-0.50")]
    [InlineData("C1D1F840", 10, 2, "83.99")]
    [InlineData("41D1F840", 10, 2, "-83.99")]
    [InlineData("C190F840", 10, 2, "57.99")]
    [InlineData("C1937840", 10, 2, "58.99")]
    [InlineData("C1F780", 10, 2, "99.00")]
    [InlineData("C219", 10, 2, "100.00")]
    [InlineData("C319", 10, 2, "1000.00")]
    [InlineData("C519", 10, 2, "100000.00")]
    [InlineData("C71EDC8C54", 10, 2, "12345678.90")]
    [InlineData("C61EDC8AF4", 10, 2, "1234567.01")]
    [InlineData("C7F9FE7F9F84", 10, 2, "99999999.99")]
    [InlineData("47F9FE7F9F84", 10, 2, "-99999999.99")]
    public void Decimal_10_2_Decodes_Groups_Of_Three_Digits(string hex, byte precision, byte scale, string expected)
    {
        var result = CompressedDataConverter.CompressedBinaryToString(Convert.FromHexString(hex),
                                                                      SqlDbType.Decimal,
                                                                      precision,
                                                                      scale);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("", 5, 0, "0")]
    [InlineData("C019", 5, 0, "1")]
    [InlineData("4019", 5, 0, "-1")]
    [InlineData("C119", 5, 0, "10")]
    [InlineData("C219", 5, 0, "100")]
    [InlineData("C319", 5, 0, "1000")]
    [InlineData("C41EDC20", 5, 0, "12345")]
    [InlineData("C47D", 5, 0, "50000")]
    [InlineData("C4F9FDE0", 5, 0, "99999")]
    [InlineData("44F9FDE0", 5, 0, "-99999")]
    public void Numeric_5_0_Has_No_Decimal_Places(string hex, byte precision, byte scale, string expected)
    {
        var result = CompressedDataConverter.CompressedBinaryToString(Convert.FromHexString(hex),
                                                                      SqlDbType.Decimal,
                                                                      precision,
                                                                      scale);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("", 18, 4, "0.0000")]
    [InlineData("BC19", 18, 4, "0.0001")]
    [InlineData("3C19", 18, 4, "-0.0001")]
    [InlineData("C1D1F840", 18, 4, "83.9900")]
    [InlineData("C11A40", 18, 4, "10.5000")]
    [InlineData("C81EDC8C547B64", 18, 4, "123456789.1234")]
    [InlineData("C91EDC8C540C55", 18, 4, "1234567890.1234")]
    [InlineData("CDF9FE7F9FE7F9FE70", 18, 4, "99999999999999.9999")]
    [InlineData("4DF9FE7F9FE7F9FE70", 18, 4, "-99999999999999.9999")]
    public void Decimal_18_4_Pads_To_The_Column_Scale(string hex, byte precision, byte scale, string expected)
    {
        var result = CompressedDataConverter.CompressedBinaryToString(Convert.FromHexString(hex),
                                                                      SqlDbType.Decimal,
                                                                      precision,
                                                                      scale);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("", 38, 10, "0.0000000000")]
    [InlineData("B619", 38, 10, "0.0000000001")]
    [InlineData("3619", 38, 10, "-0.0000000001")]
    [InlineData("C07D", 38, 10, "5.0000000000")]
    [InlineData("C619", 38, 10, "1000000.0000000000")]
    [InlineData("C81EDC8C547B64", 38, 10, "123456789.1234000000")]
    [InlineData("D21EDC8C540C566A6E4159A9B8E0", 38, 10, "1234567890123456789.1234567891")]
    [InlineData("D91EDC8C540C566A6E14EA8C4EA8DF7B", 38, 10, "12345678901234567890123456.1234567891")]
    [InlineData("DBF9FE7F9FE7F9FE7F9FE7F9FE7F9FE7F780", 38, 10, "9999999999999999999999999999.9999999999")]
    [InlineData("5BF9FE7F9FE7F9FE7F9FE7F9FE7F9FE7F780", 38, 10, "-9999999999999999999999999999.9999999999")]
    public void Decimal_38_10_Decodes_Largest_And_Smallest_Values(string hex, byte precision, byte scale, string expected)
    {
        var result = CompressedDataConverter.CompressedBinaryToString(Convert.FromHexString(hex),
                                                                      SqlDbType.Decimal,
                                                                      precision,
                                                                      scale);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Decimal_Group_Above_999_Gives_No_Value()
    {
        // 1111111111 is 1023, which no group of three digits can hold
        var result = CompressedDataConverter.CompressedBinaryToString(new byte[] { 0xC1, 0xFF, 0xC0 }, SqlDbType.Decimal, 10, 2);

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void Decimal_Expand_Returns_Sign_Then_Unscaled_Little_Endian()
    {
        var (expanded, dataType) = CompressedDataConverter.Expand(Convert.FromHexString("41D1F840"), SqlDbType.Decimal, 2);

        // 8399 is 0x20CF, and the sign byte is 0 for negative
        var expected = new byte[17];

        expected[1] = 0xCF;
        expected[2] = 0x20;

        Assert.Equal(SqlDbType.Decimal, dataType);
        Assert.Equal(expected, expanded);
    }

    [Fact]
    public void Decimal_Expand_Reads_As_The_Value()
    {
        var (expanded, dataType) = CompressedDataConverter.Expand(Convert.FromHexString("C1D1F840"), SqlDbType.Decimal, 2);

        var value = DataConverter.GetValue<SqlDecimal>(expanded, dataType, 10, 2);

        Assert.Equal("83.99", value.ToString());
    }

    // create table t (id int primary key with (data_compression = row), a decimal(10,2)) on SQL Server 2025, cut down to the
    // page header and the records: (1, 83.99) (2, -83.99) (3, 0) (4, NULL) (5, 57.99)
    private const string RowCompressedDecimalPage =
        "0101000000800008000000000000030000000000000005000ab91610691f8d00a820000009000000c101000080600100b9000000" +
        "000000000000000000000000010000000000000000000000000000000000000000000000000000000000000001025281c1d1f840" +
        "800102528241d1f840800102128341d1f840800102028441d1f8408001025285c190f84080000000";

    [Theory]
    [InlineData(0, "83.99")]
    [InlineData(1, "-83.99")]
    [InlineData(4, "57.99")]
    public void Compressed_Decimal_Field_GetValue_Uses_The_Column_Scale(int slot, string expected)
    {
        var data = new byte[PageData.Size];

        RowCompressedDecimalPage.ToByteArray().CopyTo(data, 0);

        var page = new DataPage { Data = data, OffsetTable = [96, 105, 114, 123, 132] };

        page.PageHeader.SlotCount = 5;

        var structure = new TableStructure(1)
        {
            Columns =
            [
                new ColumnStructure { ColumnId = 1, ColumnName = "id", DataType = SqlDbType.Int, Precision = 10, LeafOffset = 1 },
                new ColumnStructure { ColumnId = 2, ColumnName = "a", DataType = SqlDbType.Decimal, Precision = 10, Scale = 2, LeafOffset = 2 }
            ]
        };

        var loader = new CdDataRecordLoader(NullLogger<CdDataRecordLoader>.Instance);

        var record = loader.Load(page, page.OffsetTable[slot], structure);

        var field = record.Fields.Cast<RecordField>().Single(f => f.ColumnStructure.ColumnId == 2);

        Assert.Equal(expected, field.GetValue<SqlDecimal>().ToString());
    }
}
