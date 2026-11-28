using System.Data;
using InternalsViewer.Internals.Converters;

namespace InternalsViewer.Internals.Tests.UnitTests.Converters;

/// <summary>
/// Row compressed datetime values. The bytes are from a ROW compressed table on SQL Server 2025 (DBCC PAGE option 3 gives the
/// expected value)
/// </summary>
[Trait("Category", "Unit")]
[Trait("Area", "Converters")]
public class CompressedDateTimeTests
{
    [Theory]
    [InlineData("", "1900-01-01 00:00:00.000")]
    [InlineData("81", "1900-01-01 00:00:00.003")]
    [InlineData("812C", "1900-01-01 00:00:01.000")]
    [InlineData("80C5C100", "1900-01-01 12:00:00.000")]
    [InlineData("818B81FF", "1900-01-01 23:59:59.997")]
    [InlineData("8100000000", "1900-01-02 00:00:00.000")]
    [InlineData("8100000001", "1900-01-02 00:00:00.003")]
    [InlineData("7F00000000", "1899-12-31 00:00:00.000")]
    [InlineData("7F018B81FF", "1899-12-31 23:59:59.997")]
    [InlineData("7E00C5C100", "1899-12-30 12:00:00.000")]
    [InlineData("7F2E4600000000", "1753-01-01 00:00:00.000")]
    [InlineData("7F71D00053CB2D", "1800-05-05 05:05:05.003")]
    [InlineData("808EAC00000000", "2000-01-01 00:00:00.000")]
    [InlineData("808EAC00000001", "2000-01-01 00:00:00.003")]
    [InlineData("808EAC000003E8", "2000-01-01 00:00:03.333")]
    [InlineData("808EAC00107AC0", "2000-01-01 01:00:00.000")]
    [InlineData("809B1A0023BD6F", "2008-09-17 02:10:07.517")]
    [InlineData("809DDB0159343A", "2010-08-23 20:56:50.967")]
    [InlineData("AD247F018B81FF", "9999-12-31 23:59:59.997")]
    public void DateTime_Decodes_Whole_Value_As_Sign_Flipped_Big_Endian(string hex, string expected)
    {
        var result = CompressedDataConverter.CompressedBinaryToString(Convert.FromHexString(hex), SqlDbType.DateTime, 0, 0);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void SmallDateTime_With_No_Bytes_Is_The_Zero_Value()
    {
        var result = CompressedDataConverter.CompressedBinaryToString([], SqlDbType.SmallDateTime, 0, 0);

        Assert.Equal("1900-01-01 00:00:00", result);
    }

    [Fact]
    public void DateTime_Expand_Returns_Time_Then_Date_Little_Endian()
    {
        var (expanded, dataType) = CompressedDataConverter.Expand(Convert.FromHexString("809DDB0159343A"), SqlDbType.DateTime);

        Assert.Equal(SqlDbType.DateTime, dataType);
        Assert.Equal(Convert.FromHexString("3A345901DB9D0000"), expanded);
    }

    [Fact]
    public void DateTime_Expand_Sign_Extends_Dates_Before_1900()
    {
        var (expanded, _) = CompressedDataConverter.Expand(Convert.FromHexString("7F018B81FF"), SqlDbType.DateTime);

        Assert.Equal(Convert.FromHexString("FF818B01FFFFFFFF"), expanded);
    }
}
