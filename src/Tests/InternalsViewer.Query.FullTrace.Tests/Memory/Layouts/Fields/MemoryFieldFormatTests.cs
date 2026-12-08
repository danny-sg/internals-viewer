using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Fields;

[Trait("Category", "Unit")]
public class MemoryFieldFormatTests
{
    private const string TypeDetails = "Maximum Length {0:ushort}, Precision {2:byte}, Scale {3:byte}[, Collation {4:uint}]";

    private const string BindingFlags = "{0:uint:flags[InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings.Enums.ColumnBindingFlags]}";

    [Theory]
    [InlineData(0x0UL, "Released")]
    [InlineData(0x1000UL, "Shared Count 1")]
    [InlineData(0x3000UL, "Shared Count 3")]
    [InlineData(0x10_0000_0000UL, "Keep Count 1")]
    [InlineData(0x10_0000_1000UL, "Shared Count 1, Keep Count 1")]
    [InlineData(0x10_0000_0002UL, "Exclusive, Keep Count 1")]
    [InlineData(0x2UL, "Exclusive")]
    [InlineData(0xAUL, "Exclusive, Waiters")]
    public void A_Latch_State_Is_Read_As_Its_Mode(ulong state, string expected)
        => Assert.Equal(expected, GetText("{0:ulong:latch}", state));

    [Theory]
    [InlineData(0xFFFFFFFFUL, "-1")]
    [InlineData(3UL, "3")]
    public void A_Signed_Reader_Shows_Negative_Numbers(ulong value, string expected)
        => Assert.Equal(expected, GetText("{0:int}", value));

    [Theory]
    [InlineData(0x3FF0000000000000UL, "1")]
    [InlineData(0xBFF0000000000000UL, "-1")]
    [InlineData(0x40BA0AAAAAAAAAABUL, "6666.666666666667")]
    public void A_Double_Is_Read_As_A_Plain_Number(ulong value, string expected)
        => Assert.Equal(expected, GetText("{0:double}", value));

    [Theory]
    [InlineData(2UL, "Eq")]
    [InlineData(66UL, "Is")]
    [InlineData(7UL, "7")]
    public void A_Named_Value_Is_Read_As_Its_Name(ulong value, string expected)
        => Assert.Equal(expected, GetText("{0:int:names[2=Eq;66=Is]}", value));

    [Theory]
    [InlineData(56UL, "Int")]
    [InlineData(167UL, "VarChar")]
    [InlineData(0xFFUL, "0xFF")]
    public void A_Type_Is_Read_As_Its_Sql_Type(ulong type, string expected)
        => Assert.Equal(expected, GetText("{0:byte:sqltype}", type));

    [Theory]
    [InlineData(0x0UL, "None")]
    [InlineData(0x900UL, "Length, By Reference")]
    [InlineData(0x4000UL, "Large Object")]
    public void Flags_Are_Read_As_Their_Names(ulong flags, string expected)
        => Assert.Equal(expected, GetText(BindingFlags, flags));

    [Theory]
    [InlineData(0xAUL, "10")]
    [InlineData(0xFFFFFFFEUL, "Variable 2")]
    public void A_Negative_Value_Takes_Its_Text(ulong offset, string expected)
        => Assert.Equal(expected, GetText("{0:int:negative[Variable ]}", offset));

    [Theory]
    [InlineData(0x0UL, "00000000")]
    [InlineData(0x6UL, "01100000")]
    [InlineData(0x101UL, "10000000 10000000")]
    public void A_Bitmap_Is_Read_Lowest_Bit_First_A_Byte_At_A_Time(ulong bits, string expected)
        => Assert.Equal(expected, GetText("{0:uint:bitmap}", bits));

    [Theory]
    [InlineData(0x3800000138UL, "int NOT NULL")]
    [InlineData(0xA7000003A7UL, "varchar NOT NULL")]
    public void A_Type_Info_Header_Names_The_Type_And_Its_Nullability(ulong header, string expected)
        => Assert.Equal(expected, GetText("{0:ulong:typeinfo}", header));

    [Theory]
    [InlineData(0xA0004UL, "Maximum Length 4, Precision 10, Scale 0")]
    [InlineData(0x3400D00800000064UL, "Maximum Length 100, Precision 0, Scale 0, Collation 872468488")]
    public void Each_Number_Is_Read_At_Its_Byte_Offset_And_An_Optional_Part_Needs_A_Value(ulong details, string expected)
        => Assert.Equal(expected, GetText(TypeDetails, details));

    [Fact]
    public void An_Enum_Value_Is_Read_As_Its_Name()
        => Assert.Equal("By Reference", GetText(BindingFlags.Replace("flags", "enum", StringComparison.Ordinal), 0x800));

    [Theory]
    [InlineData("{0:int")]
    [InlineData("{0:word}")]
    [InlineData("{0:uint:unknown}")]
    [InlineData("{0:uint:enum[Missing.Type]}")]
    [InlineData("[{0:int}")]
    public void A_Format_That_Cannot_Be_Read_Is_Refused(string format)
        => Assert.Throws<InvalidDataException>(() => MemoryFieldFormat.Parse(format));

    [Fact]
    public void A_Value_Reference_Reads_Its_Type_With_A_Format()
        => Assert.Equal(("{0:ulong:typeinfo}", TypeDetails),
                        (EngineLayout.Latest.GetStructure("CValRefComp").Get("Type").Format?.Text,
                         EngineLayout.Latest.GetStructure("CValRefComp").Get("Type Details").Format?.Text));

    [Fact]
    public void A_Field_Whose_Type_Is_A_Format_Is_A_Number()
        => Assert.Equal((true, null), (EngineLayout.Latest.GetStructure("BUF").Get("Latch State").IsNumber,
                                       EngineLayout.Latest.GetStructure("BUF").Get("Latch State").Structure));

    [Fact]
    public void An_Id_Is_Read_With_The_Name_It_Looks_Up_And_Alone_When_No_Name_Is_Known()
    {
        var names = new NameLookup();

        Assert.Equal(("72057594047234048 (dbo.HeapTable)", "5", "245575913 (dbo.HeapTable)", "7"),
                     (MemoryFieldFormat.Parse("{0:ulong:hobt}").GetText(EngineLayout.Latest, 72057594047234048, names),
                      MemoryFieldFormat.Parse("{0:ulong:hobt}").GetText(EngineLayout.Latest, 5, names),
                      MemoryFieldFormat.Parse("{0:int:object}").GetText(EngineLayout.Latest, 245575913, names),
                      MemoryFieldFormat.Parse("{0:int:object}").GetText(EngineLayout.Latest, 7)));
    }

    [Theory]
    [InlineData("{0:ulong:hobt}", 72057594047234048UL, true, "72057594047234048|dbo.HeapTable")]
    [InlineData("{0:int:object}", 7UL, true, "7|")]
    [InlineData("{0:int}", 7UL, false, null)]
    [InlineData("Object {0:int:object}", 7UL, false, null)]
    public void An_Id_Format_Gives_The_Id_Apart_From_The_Name_It_Looks_Up(string text, ulong value, bool isId, string? expected)
    {
        var format = MemoryFieldFormat.Parse(text);

        Assert.Equal((isId, expected),
                     (format.IsId, format.GetId(value, new NameLookup()) is (var id, var name) ? $"{id}|{name}" : null));
    }

    [Fact]
    public void A_Page_Is_Read_As_File_And_Page_And_Gives_Its_Page_Address()
    {
        var format = MemoryFieldFormat.Parse("{0:ulong:page}");

        const ulong Value = 0x0001_0000_4A24;

        Assert.Equal(("1:18980", true, new PageAddress(1, 18980), false, null),
                     (format.GetText(EngineLayout.Latest, Value),
                      format.IsPage,
                      format.GetPage(Value),
                      MemoryFieldFormat.Parse("{0:ulong:hobt}").IsPage,
                      MemoryFieldFormat.Parse("{0:ulong:hobt}").GetPage(Value)));
    }

    [Fact]
    public void Page_Handle_Pages_Are_Read_As_Pages()
        => Assert.Equal((true, true), (EngineLayout.Latest.GetStructure("PageHandle").Get("Page").Format?.IsPage,
                                       EngineLayout.Latest.GetStructure("PageHandle").Get("IAM Page").Format?.IsPage));

    [Fact]
    public void A_Buffer_Page_Is_Read_As_A_Page()
        => Assert.Equal(new PageAddress(1, 100), EngineLayout.Latest.Buffer.PageField.Format?.GetPage(0x0001_0000_0064));

    [Fact]
    public void HoBt_And_Object_Ids_Are_Read_As_Names()
        => Assert.Equal(("{0:ulong:hobt}", "{0:int:object}"),
                        (EngineLayout.Latest.GetStructure("RowsetNewSS").Get("HoBt Id").Format?.Text,
                         EngineLayout.Latest.GetStructure("CTableMetadata").Get("Object Id").Format?.Text));

    private static string GetText(string format, ulong value) => MemoryFieldFormat.Parse(format).GetText(EngineLayout.Latest, value);

    private sealed class NameLookup : IMemoryNameLookup
    {
        public string? GetHoBtName(ulong hobtId) => hobtId == 72057594047234048 ? "dbo.HeapTable" : null;

        public string? GetObjectName(int objectId) => objectId == 245575913 ? "dbo.HeapTable" : null;
    }
}
