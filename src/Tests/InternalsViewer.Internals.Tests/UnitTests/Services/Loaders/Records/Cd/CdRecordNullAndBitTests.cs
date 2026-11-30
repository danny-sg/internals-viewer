using System.Data;
using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Internals.Engine.Records;
using InternalsViewer.Internals.Helpers;
using InternalsViewer.Internals.Metadata.Structures;
using InternalsViewer.Internals.Services.Loaders.Compression;
using InternalsViewer.Internals.Services.Loaders.Records.Cd;
using InternalsViewer.Internals.Tests.Helpers;

namespace InternalsViewer.Internals.Tests.UnitTests.Services.Loaders.Records.Cd;

/// <summary>
/// Compressed records with NULL values and bit columns.
/// </summary>
/// <remarks>
/// The pages are real ones from SQL Server 2025 (tempdb tables, ROW and PAGE compressed), cut down to the page header, the
/// compression information and the first few records. The expected values are what DBCC PAGE (option 3) printed for the same slots.
/// A NULL is written as ~ and reads as an empty string, the same as a NULL in an uncompressed record.
/// </remarks>
[Trait("Category", "Unit")]
[Trait("Area", "Loaders")]
public class CdRecordNullAndBitTests(ITestOutputHelper testOutputHelper)
{
    // create table t (id int primary key, b1 bit, b2 bit, b3 bit, s varchar(20)) with (data_compression = row)
    // 5 rows: (1, NULL, 0, 1, 'a') (2, 1, NULL, 0, NULL) (3, 0, 1, NULL, 'ccc') (4, 1, 1, 1, 'dd') (5, 0, 0, 0, '')
    private const string RowCompressedBitPage =
        "010100000080001300000000000005000000000000000500e52d0810691f8d001800000004000000c1010000e86b0000dc00" +
        "00000000000000000000000000000100000000000000000000000000000000000000000000000000000000000000010502b1" +
        "12816100000105b21010826100000105120b14836363630105b2bb1384646463010512111185646463";

    private static readonly ushort[] RowCompressedBitOffsets = [96, 105, 114, 123, 132];

    private static readonly string[] RowCompressedBitRows =
    [
        "1|~|0|1|a",
        "2|1|~|0|~",
        "3|0|1|~|ccc",
        "4|1|1|1|dd",
        "5|0|0|0|",
    ];

    // Same table with data_compression = page and 3000 rows, slots 0 to 11 of one page
    private const string PageCompressedBitPage =
        "010180002000000ba800000005000500aa00000005000c005d8b0a1009003b1aa900000005000000c1010000d08300003402" +
        "000044871000000000000000000001000000000000000000000000000000000000000000000000000000000000000200000d" +
        "0001050000146162630105b3bb1185bd0018010503011085be191c010513111185bf19320105b3b01185c0ee19010503bb11" +
        "85c1c588010513b11185c201040105b3011185c30104010503101185c4391d010513bb1085c519320105b3b11185c6f39501" +
        "0503b11185c703c0010513001185c823c5";

    private static readonly ushort[] PageCompressedBitOffsets = [109, 118, 127, 136, 145, 154, 163, 172, 181, 190, 199, 208];

    private static readonly string[] PageCompressedBitRows =
    [
        "1469|1|1|1|abc",
        "1470|~|0|~|~",
        "1471|0|0|0|abc",
        "1472|1|~|1|abc",
        "1473|~|1|1|abc",
        "1474|0|0|1|abc",
        "1475|1|0|~|abc",
        "1476|~|~|0|abc",
        "1477|0|1|1|~",
        "1478|1|0|1|abc",
        "1479|~|0|1|abc",
        "1480|0|~|~|abc",
    ];

    // create table t (id int primary key, age int, url varchar(80), name varchar(30)) with (data_compression = page)
    // 3000 rows, slots 0 to 11 of one page. The page has an anchor record and a dictionary.
    private const string PageCompressedUsersPage =
        "010180002000000c18000000070004001a00000007000c00ce8d0a100800221b1900000007000000c1010000488400005e00" +
        "00004e87100000000000000000000100000000000000000000000000000000000000000000000000000000000000060e0032" +
        "00e4002104007a6e616d6533330101001c00687474703a2f2f6578616d706c652e636f6d2f757365722f3130313026005000" +
        "52005400560058005a005c005e00600062006400660068006a006d0070007300760079007c007f008200850088008b008e00" +
        "9100940097009a009d00a000a300a600a900ac00af00b2000431043204340436043704380439053105320534053605370538" +
        "0539043131043132043133043134043136043137043138043139043231043232043233043234043236043237043238043239" +
        "04343104343204343304343404343604343704343804343901040315827918363333010423c5827a98183633340901042305" +
        "827b9418363335010403c0827c0a0431010423c5827d96183633370b010423c5827e97183633380c010403c5827f18363339" +
        "0d010423008280940532010423c5828195183634311e010403c58282183634321f010423c58283971836343320010423c082" +
        "84982103";

    private static readonly ushort[] PageCompressedUsersOffsets = [324, 334, 346, 357, 366, 378, 390, 401, 410, 422, 433, 445];

    private static readonly string[] PageCompressedUsersRows =
    [
        "633|~|http://example.com/user/633|name33",
        "634|24|http://example.com/user/634|name34",
        "635|20|http://example.com/user/635|~",
        "636|~|~|name36",
        "637|22|http://example.com/user/637|name37",
        "638|23|http://example.com/user/638|name38",
        "639|~|http://example.com/user/639|name39",
        "640|20|~|~",
        "641|21|http://example.com/user/641|name41",
        "642|~|http://example.com/user/642|name42",
        "643|23|http://example.com/user/643|name43",
        "644|24|~|name44",
    ];

    private ITestOutputHelper TestOutputHelper { get; } = testOutputHelper;

    [Fact]
    public void Bit_Columns_In_Row_Compressed_Records_Read_As_Null_False_Or_True()
    {
        var page = CreatePage(RowCompressedBitPage, RowCompressedBitOffsets);

        AssertRows(page, BitTable(), RowCompressedBitRows, bitColumns: [1, 2, 3]);
    }

    [Fact]
    public void Bit_Columns_In_Page_Compressed_Records_Read_As_Null_False_Or_True()
    {
        var page = CreatePage(PageCompressedBitPage, PageCompressedBitOffsets);

        page.CompressionInfo = new CompressionInfoLoader(CreateLoader()).Load(page, 96);

        AssertRows(page, BitTable(), PageCompressedBitRows, bitColumns: [1, 2, 3]);
    }

    [Fact]
    public void Null_Values_In_Page_Compressed_Records_Read_As_Empty_Not_Zero_Or_Anchor_Value()
    {
        var page = CreatePage(PageCompressedUsersPage, PageCompressedUsersOffsets);

        page.CompressionInfo = new CompressionInfoLoader(CreateLoader()).Load(page, 96);

        AssertRows(page, UsersTable(), PageCompressedUsersRows, bitColumns: []);
    }

    private void AssertRows(DataPage page, TableStructure structure, string[] expectedRows, int[] bitColumns)
    {
        var loader = CreateLoader();

        for (var slot = 0; slot < expectedRows.Length; slot++)
        {
            var record = loader.Load(page, page.OffsetTable[slot], structure);

            var expected = expectedRows[slot].Split('|');

            for (var column = 0; column < expected.Length; column++)
            {
                var field = record.Fields.Cast<RecordField>().Single(f => f.ColumnStructure.ColumnId == column + 1);

                var message = $"slot {slot} column {field.Name}";

                if (expected[column] == "~")
                {
                    Assert.True(field.IsNull, message);
                    Assert.Equal(string.Empty, field.Value);
                }
                else
                {
                    Assert.False(field.IsNull, message);

                    var expectedValue = bitColumns.Contains(column)
                        ? (expected[column] == "1" ? "True" : "False")
                        : expected[column];

                    Assert.Equal(expectedValue, field.Value);
                }
            }
        }
    }

    private CdDataRecordLoader CreateLoader() => new(TestLogger.GetLogger<CdDataRecordLoader>(TestOutputHelper));

    private static DataPage CreatePage(string headHex, ushort[] offsets)
    {
        var data = new byte[PageData.Size];

        headHex.ToByteArray().CopyTo(data, 0);

        var page = new DataPage { Data = data, OffsetTable = offsets };

        page.PageHeader.SlotCount = (ushort)offsets.Length;

        return page;
    }

    private static TableStructure BitTable() => new(1)
    {
        Columns =
        [
            Column(1, "id", SqlDbType.Int),
            Column(2, "b1", SqlDbType.Bit),
            Column(3, "b2", SqlDbType.Bit),
            Column(4, "b3", SqlDbType.Bit),
            Column(5, "s", SqlDbType.VarChar)
        ]
    };

    private static TableStructure UsersTable() => new(1)
    {
        Columns =
        [
            Column(1, "id", SqlDbType.Int),
            Column(2, "age", SqlDbType.Int),
            Column(3, "url", SqlDbType.VarChar),
            Column(4, "name", SqlDbType.VarChar)
        ]
    };

    private static ColumnStructure Column(ushort id, string name, SqlDbType type) => new()
    {
        ColumnId = id,
        ColumnName = name,
        DataType = type,
        LeafOffset = (short)id
    };
}
