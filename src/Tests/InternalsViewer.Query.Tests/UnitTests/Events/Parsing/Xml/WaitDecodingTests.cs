using InternalsViewer.Query.Events;
using InternalsViewer.Query.Events.Latches;
using InternalsViewer.Query.Events.Parsing;
using InternalsViewer.Query.Events.Parsing.Xml;
using InternalsViewer.Query.Events.Waits;
using InternalsViewer.Query.Plans.Model;

namespace InternalsViewer.Query.Tests.UnitTests.Events.Parsing.Xml;

/// <summary>
/// Wait and latch events decoded from real event XML
/// </summary>
/// <remarks>
/// The map keys behind wait_type and latch class change between SQL Server versions, so the name in the XML is the only thing that
/// can be trusted. The captures are in <see cref="XeCaptures"/>.
/// </remarks>
[Trait("Category", "Unit")]
public class WaitDecodingTests
{
    private static EngineEvent? Parse(string xml)
    {
        var buffer = xml.ToCharArray();

        var result = new XmlEventParser().ParseEvent(buffer, buffer.Length);

        return result is null ? null : new EventParser().ToEngineEvent(result, null, new PlanHandleRegistry());
    }

    public static TheoryData<string, WaitType> Captured_Waits => new()
    {
        { XeCaptures.Sql2019LckMS, WaitType.LCK_M_S },
        { XeCaptures.Sql2019CxConsumer, WaitType.CXCONSUMER },
        { XeCaptures.Sql2019CxPacket, WaitType.CXPACKET },
        { XeCaptures.Sql2022LckMS, WaitType.LCK_M_S },
        { XeCaptures.Sql2022CxConsumer, WaitType.CXCONSUMER },
        { XeCaptures.Sql2025LckMS, WaitType.LCK_M_S },
        { XeCaptures.Sql2025CxConsumer, WaitType.CXCONSUMER },
    };

    [Theory]
    [MemberData(nameof(Captured_Waits))]
    public void Wait_Type_Is_Decoded_From_The_Name_Not_The_Map_Key(string xml, WaitType expected)
    {
        var wait = Assert.IsType<WaitEvent>(Parse(xml));

        Assert.Equal(expected, wait.WaitType);
        Assert.Equal(expected.ToString(), wait.WaitTypeName);
    }

    [Fact]
    public void Key_265_With_Text_CXCONSUMER_Is_CXCONSUMER()
    {
        // 265 is CXCONSUMER on SQL Server 2019 but BROKER_SERVICE in the enum, which BROKER_ filtering would then drop
        var wait = Assert.IsType<WaitEvent>(Parse(
            """
            <event name="wait_info" timestamp="2026-11-28T00:28:22.477Z">
              <data name="wait_type"><value>265</value><text><![CDATA[CXCONSUMER]]></text></data>
              <data name="duration"><value>33</value></data>
            </event>
            """));

        Assert.Equal(WaitType.CXCONSUMER, wait.WaitType);
        Assert.Equal("CXCONSUMER", wait.WaitTypeName);
        Assert.Equal(EventCategory.Parallelism, EventCategoryClassifier.GetCategory(wait));
    }

    [Fact]
    public void Text_Without_CDATA_Is_Read()
    {
        var wait = Assert.IsType<WaitEvent>(Parse(
            """
            <event name="wait_info" timestamp="2026-11-28T00:28:22.477Z">
              <data name="wait_type"><value>265</value><text>CXCONSUMER</text></data>
            </event>
            """));

        Assert.Equal(WaitType.CXCONSUMER, wait.WaitType);
    }

    [Fact]
    public void Wait_Filtered_By_Its_Wrong_Name_Is_Kept_When_Its_Real_Name_Is_Not_Filtered()
    {
        // 2019 key 264 is CXPACKET, but the enum calls 264 BROKER_TRANSMITTER, which WaitEventFilter ignores
        Assert.NotNull(Parse(XeCaptures.Sql2019CxPacket));
    }

    [Fact]
    public void Wait_Type_The_Enum_Does_Not_Know_Is_Unknown_Not_A_Wrong_Name()
    {
        // HASH_TABLE_BUILD_AGG is key 298 on SQL Server 2025, and the enum has no such name
        var wait = Assert.IsType<WaitEvent>(Parse(XeCaptures.Sql2025HashTableBuildAgg));

        Assert.Equal(WaitType.UNKNOWN, wait.WaitType);
        Assert.Equal("HASH_TABLE_BUILD_AGG", wait.WaitTypeName);
        Assert.Equal("Wait: HASH_TABLE_BUILD_AGG", wait.Description);
        Assert.Equal(EventCategory.Parallelism, EventCategoryClassifier.Categorise(wait.WaitTypeName));
    }

    [Fact]
    public void Wait_Without_Text_Is_Unknown_Rather_Than_Guessed_From_The_Key()
    {
        var wait = Assert.IsType<WaitEvent>(Parse(
            """
            <event name="wait_info" timestamp="2026-11-28T00:28:22.477Z">
              <data name="wait_type"><value>5</value></data>
            </event>
            """));

        Assert.Equal(WaitType.UNKNOWN, wait.WaitType);
        Assert.Equal("UNKNOWN", wait.WaitTypeName);
    }

    [Theory]
    [InlineData(XeCaptures.Sql2019LckMS, 3_822_000)]
    [InlineData(XeCaptures.Sql2022LckMS, 3_820_000)]
    [InlineData(XeCaptures.Sql2025LckMS, 3_696_000)]
    public void Wait_Duration_Is_Converted_From_Milliseconds_To_Microseconds(string xml, long expectedUs)
    {
        var wait = Assert.IsType<WaitEvent>(Parse(xml));

        Assert.Equal(expectedUs, wait.DurationUs);
    }

    [Theory]
    [InlineData(XeCaptures.Sql2019LatchSuspendEnd, 186)]
    [InlineData(XeCaptures.Sql2022LatchSuspendEnd, 190)]
    [InlineData(XeCaptures.Sql2025LatchSuspendEnd, 4)]
    public void Latch_Duration_Is_Already_In_Microseconds(string xml, long expectedUs)
    {
        var latch = Assert.IsType<LatchEvent>(Parse(xml));

        Assert.Equal(expectedUs, latch.DurationUs);
    }

    [Fact]
    public void Latch_Class_Is_Decoded_From_The_Name()
    {
        var latch = Assert.IsType<LatchEvent>(Parse(XeCaptures.Sql2025LatchSuspendEnd));

        Assert.Equal(LatchClass.TRAN_NESTING_RO, latch.LatchClass);
        Assert.Equal("TRAN_NESTING_RO", latch.LatchClassName);
    }

    [Fact]
    public void Latch_Class_Key_That_Moved_Between_Versions_Is_Decoded_From_The_Name()
    {
        // Key 141 is METADATA_CLONE_ACCESS_TICKET on SQL Server 2022 (sys.dm_xe_map_values), but the enum has it at 140. Real
        // 2022 capture with the class field swapped for that map pair.
        var xml = XeCaptures.Sql2022LatchSuspendEnd.Replace(
            "<data name=\"class\"><value>1</value><text><![CDATA[DATASET_PARENT]]></text></data>",
            "<data name=\"class\"><value>141</value><text><![CDATA[METADATA_CLONE_ACCESS_TICKET]]></text></data>");

        Assert.Contains("METADATA_CLONE_ACCESS_TICKET", xml);

        var latch = Assert.IsType<LatchEvent>(Parse(xml));

        Assert.Equal(LatchClass.METADATA_CLONE_ACCESS_TICKET, latch.LatchClass);
        Assert.Equal("METADATA_CLONE_ACCESS_TICKET", latch.LatchClassName);
    }

    [Fact]
    public void Property_Pane_Shows_The_Friendly_Description_For_A_Wait_The_Enum_Describes()
    {
        var wait = Assert.IsType<WaitEvent>(Parse(XeCaptures.Sql2022LckMS));

        Assert.StartsWith("Waiting for a Shared lock", wait.WaitTypeText);
        Assert.Equal("LCK_M_S", wait.WaitTypeName);
    }

    [Fact]
    public void Property_Pane_Shows_The_Server_Name_For_A_Wait_The_Enum_Does_Not_Know()
    {
        var wait = Assert.IsType<WaitEvent>(Parse(XeCaptures.Sql2025HashTableBuildAgg));

        Assert.Equal("HASH_TABLE_BUILD_AGG", wait.WaitTypeText);
    }

    [Fact]
    public void Property_Pane_Shows_The_Friendly_Description_For_A_Latch_Class_The_Enum_Describes()
    {
        var xml = XeCaptures.Sql2022LatchSuspendEnd.Replace(
            "<value>1</value><text><![CDATA[DATASET_PARENT]]>",
            "<value>28</value><text><![CDATA[BUF]]>");

        var latch = Assert.IsType<LatchEvent>(Parse(xml));

        Assert.Equal(LatchClass.BUF, latch.LatchClass);
        Assert.Equal("Buffer", latch.LatchClassText);
    }

    [Fact]
    public void Property_Pane_Shows_The_Server_Name_For_A_Latch_Class_The_Enum_Does_Not_Know()
    {
        var xml = XeCaptures.Sql2022LatchSuspendEnd.Replace("DATASET_PARENT", "SOME_NEW_CLASS");

        var latch = Assert.IsType<LatchEvent>(Parse(xml));

        Assert.Equal(LatchClass.UNKNOWN, latch.LatchClass);
        Assert.Equal("SOME_NEW_CLASS", latch.LatchClassName);
        Assert.Equal("SOME_NEW_CLASS", latch.LatchClassText);
    }
}
