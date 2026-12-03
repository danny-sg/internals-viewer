using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Fields;

[Trait("Category", "Unit")]
public class MemoryValueTextTests
{
    [Theory]
    [InlineData(sizeof(byte), 0xABUL, "0xAB")]
    [InlineData(sizeof(ushort), 0x1UL, "0x0001")]
    [InlineData(sizeof(uint), 0x0UL, "0x00000000")]
    [InlineData(sizeof(ulong), 0x0UL, "0x0000000000000000")]
    [InlineData(sizeof(ulong), 0x60000UL, "0x0000000000060000")]
    public void A_Hex_Field_Shows_Every_Digit_Of_Its_Length(int length, ulong value, string expected)
    {
        var field = new MemoryField("Parameter 3", 0x18, length, IsHex: true);

        Assert.Equal(expected, MemoryValueText.GetText(EngineLayout.Latest, field, value));
    }
}
