using System.Data;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Records;
using InternalsViewer.Internals.Engine.Records.Data;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Internals.Metadata.Internals;
using InternalsViewer.Internals.Metadata.Structures;
using InternalsViewer.Internals.Services.Loaders.Records.FixedVar;
using InternalsViewer.Internals.Tests.Helpers;

namespace InternalsViewer.Internals.Tests.UnitTests.Services.Loaders.Records.FixedVar;

/// <summary>
/// Tables with json, hierarchyid, geography and geometry columns.
/// </summary>
/// <remarks>
/// The pages are real ones from SQL Server 2025 (tempdb tables), cut down to the page header and the three records. The column layout
/// (ti, offset and null bit) is what sys.sysrscols held for the columns, read over the DAC. SQL Server stores hierarchyid, geography
/// and geometry as varbinary (ti type 165) and json with its own ti type 244. None of them has a decoder here, so each shows as hex.
///
///     create table t (id int primary key, j json, name varchar(20))
///     rows: (1, {"a":1,"b":[1,2,3]}, 'one') (2, NULL, 'two') (3, {"x":"y"}, 'three')
///
///     create table t (id int primary key, h hierarchyid, g geography, gm geometry, name varchar(20))
///     rows: (1, '/1/2/', Point(47.65, -122.35, 4326), Point(1, 2, 0), 'one') (2, NULL, NULL, NULL, 'two')
///           (3, hierarchyid root, Point(1, 2, 4326), Point(3, 4, 0), 'three')
/// </remarks>
[Trait("Category", "Unit")]
[Trait("Area", "Records")]
public class FixedVarDataRecordLoaderClrAndJsonTests(ITestOutputHelper testOutputHelper)
{
    private const string JsonPage =
        "010100000080006400000000000008000000000000000300a6d50d10e21e18011803000003000000c1010000b8fc0000da00" +
        "0000000000000000000000000000010000000000000000000000000000000000000000000000000000000000000030000800" +
        "0100000003000002005d00600010000703610703620203000001000080020000800300008001020000000001000100008008" +
        "00000006020000266564073f95f0210200000005000000080000000018000000280000000000006f6e653000080002000000" +
        "03000202001100140074776f300008000300000003000002003f004400100007037803037901010000000005000000060100" +
        "002bb877fa02000000080000000008000000120000000000007468726565";

    private static readonly ushort[] JsonOffsets = [96, 192, 212];

    private const string ClrPage =
        "01010000008000610000000000000800000000000000030053ce0d10f61e04011000000007000000c1010000b8fc00009100" +
        "0000000000000000000000000000010000000000000000000000000000000000000000000000000000000000000030000800" +
        "01000000050000040017002d00430046005b40e6100000010c3333333333d347406666666666965ec000000000010c000000" +
        "000000f03f00000000000000406f6e65300008000200000005000e0400150015001500180074776f30000800030000000500" +
        "00040015002b0041004600e6100000010c000000000000f03f000000000000004000000000010c0000000000000840000000" +
        "00000010407468726565";

    private static readonly ushort[] ClrOffsets = [96, 166, 190];

    private static readonly string[] JsonNames = ["id", "j", "name"];

    private static readonly string[] ClrNames = ["id", "h", "g", "gm", "name"];

    private ITestOutputHelper TestOutputHelper { get; } = testOutputHelper;

    [Fact]
    public void Json_Table_Records_Load_With_Other_Columns_Decoded()
    {
        // (ColumnId, ti, offset, null bit) as held in sysrscols
        var structure = CreateStructure(JsonNames, (1, 56, 65540, 65537), (2, 244, 65535, 2), (3, 5287, 65534, 3));

        var records = Load(JsonPage, JsonOffsets, structure);

        Assert.Equal(["1", "2", "3"], records.Select(r => Value(r, "id")));
        Assert.Equal(["one", "two", "three"], records.Select(r => Value(r, "name")));

        Assert.Equal("0x1000070361070362020300000100008002000080030000800102000000000100010000800800000006020000266564073F95F021020000000500000008000000001800000028000000000000",
                     Value(records[0], "j"));

        Assert.True(Field(records[1], "j").IsNull);
        Assert.Equal(string.Empty, Value(records[1], "j"));

        Assert.StartsWith("0x10000703", Value(records[2], "j"));
    }

    [Fact]
    public void Clr_Table_Records_Load_With_Other_Columns_Decoded()
    {
        var structure = CreateStructure(ClrNames,
                                        (1, 56, 65540, 65537),
                                        (2, 228517, 65535, 2),
                                        (3, 165, 65534, 3),
                                        (4, 165, 65533, 4),
                                        (5, 5287, 65532, 5));

        var records = Load(ClrPage, ClrOffsets, structure);

        Assert.Equal(["1", "2", "3"], records.Select(r => Value(r, "id")));
        Assert.Equal(["one", "two", "three"], records.Select(r => Value(r, "name")));

        Assert.Equal("0x5B40", Value(records[0], "h"));
        Assert.Equal("0xE6100000010C3333333333D347406666666666965EC0", Value(records[0], "g"));
        Assert.Equal("0x00000000010C000000000000F03F0000000000000040", Value(records[0], "gm"));

        Assert.True(Field(records[1], "h").IsNull);
        Assert.True(Field(records[1], "g").IsNull);
        Assert.True(Field(records[1], "gm").IsNull);

        Assert.Equal("0xE6100000010C000000000000F03F0000000000000040", Value(records[2], "g"));
    }

    /// <summary>
    /// A CLR type id (240) as the ti type, as a user-defined CLR type could have
    /// </summary>
    [Fact]
    public void Clr_Type_Id_Column_Shows_As_Hex_And_Other_Columns_Decode()
    {
        var structure = CreateStructure(JsonNames, (1, 56, 65540, 65537), (2, 240, 65535, 2), (3, 5287, 65534, 3));

        var records = Load(JsonPage, JsonOffsets, structure);

        Assert.Equal(["one", "two", "three"], records.Select(r => Value(r, "name")));
        Assert.StartsWith("0x10000703", Value(records[0], "j"));
    }

    /// <summary>
    /// A column of a type the viewer does not know must not hide the other columns, or the page
    /// </summary>
    [Fact]
    public void Unknown_Type_Column_Shows_As_Hex_And_Other_Columns_Decode()
    {
        var structure = CreateStructure(JsonNames, (1, 56, 65540, 65537), (2, 250, 65535, 2), (3, 5287, 65534, 3));

        var records = Load(JsonPage, JsonOffsets, structure);

        Assert.Equal(["1", "2", "3"], records.Select(r => Value(r, "id")));
        Assert.Equal(["one", "two", "three"], records.Select(r => Value(r, "name")));
        Assert.StartsWith("0x10000703", Value(records[0], "j"));
    }

    private List<DataRecord> Load(string pageHex, ushort[] offsets, TableStructure structure)
    {
        var data = new byte[PageData.Size];

        pageHex.ToByteArray().CopyTo(data, 0);

        var page = new DataPage { Data = data, OffsetTable = offsets };

        page.PageHeader.SlotCount = (ushort)offsets.Length;

        var loader = new FixedVarDataRecordLoader(TestLogger.GetLogger<FixedVarDataRecordLoader>(TestOutputHelper));

        return [.. offsets.Select(o => loader.Load(page, o, structure))];
    }

    private static RecordField Field(DataRecord record, string name)
        => record.Fields.Cast<RecordField>().Single(f => f.Name == name);

    private static string Value(DataRecord record, string name) => Field(record, name).Value;

    /// <summary>
    /// Builds the structure the way TableStructureProvider does, from the sysrscols values
    /// </summary>
    private static TableStructure CreateStructure(string[] names,
                                                  params (int ColumnId, int TypeInfo, int Offset, int NullBit)[] columns)
    {
        var structure = new TableStructure(1);

        foreach (var (columnId, ti, offset, nullBit) in columns)
        {
            var typeInfo = ti.ToTypeInfo();

            structure.Columns.Add(new ColumnStructure
            {
                ColumnId = (ushort)columnId,
                ColumnName = names[columnId - 1],
                DataType = typeInfo.DataType,
                LeafOffset = (short)(offset & 0xffff),
                NodeOffset = (short)(offset >> 16),
                Precision = typeInfo.Precision,
                DataLength = typeInfo.MaxLength,
                Scale = typeInfo.Scale,
                NullBitIndex = (ushort)(nullBit & 0xffff)
            });
        }

        return structure;
    }
}
