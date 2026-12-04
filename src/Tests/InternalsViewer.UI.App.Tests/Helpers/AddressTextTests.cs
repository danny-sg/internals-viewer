using InternalsViewer.UI.App.Helpers;

namespace InternalsViewer.UI.App.Tests.Helpers;

[Trait("Category", "Unit")]
[Trait("Area", "Helpers")]
public class AddressTextTests
{
    [Theory]
    [InlineData("0x19D0C309320")]
    [InlineData("19D0C309320")]
    [InlineData("  0x19d0c309320  ")]
    [InlineData("0000019d`0c309320")]
    [InlineData("00 00 01 9D 0C 30 93 20")]
    [InlineData("0x 0000 019D 0C30 9320")]
    [InlineData("0x19D0C30\t9320")]
    public void An_Address_Is_Read_As_Hex_With_Or_Without_Its_Prefix_And_Spaces(string text)
        => Assert.Equal(0x19D0C309320UL, AddressText.Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0x")]
    [InlineData("0xZZ")]
    [InlineData("0x 1G 2")]
    [InlineData("1 0000 0000 0000 0000")]
    public void Text_That_Is_Not_A_Hex_Address_Is_Refused(string? text) => Assert.Null(AddressText.Parse(text));

    [Theory]
    [InlineData("0x000002200B4E8420 CRangeEnumeratorSingle", 18)]
    [InlineData("0x00000022BE378470", 18)]
    [InlineData("5000", 0)]
    [InlineData("CRangeEnumeratorSingle", 0)]
    [InlineData("0xZZ Description", 0)]
    public void An_Address_Is_Measured_Up_To_Its_Description(string text, int expected)
        => Assert.Equal(expected, AddressText.GetAddressLength(text));

    [Theory]
    [InlineData("72057594047430656 dbo.ClusteredTable.ix_ClusteredTable_TextField", 17)]
    [InlineData("72057594047430656", 17)]
    public void An_Id_Is_Measured_Up_To_Its_Description(string text, int expected)
        => Assert.Equal(expected, AddressText.GetIdLength(text));
}
