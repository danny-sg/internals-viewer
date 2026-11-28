namespace InternalsViewer.Query.Tests.UnitTests;

/// <summary>
/// The trace session only asks for events and wait types the connected server has, and is removed even when the
/// query's connection is gone
/// </summary>
[Trait("Category", "Unit")]
public class EventSessionCompatibilityTests
{
    private const string MissingOn2019 = "sqlserver.column_store_fast_string_equals";

    private static readonly string[] AllEventNames =
    [
        .. EventConstants.Events,
        .. EventConstants.TimeTravelEvents,
        .. EventConstants.ColumnstoreEvents,
        .. EventConstants.BatchModeEvents,
        .. EventConstants.LockEvents,
        .. EventConstants.WaitEvents,
        .. EventConstants.LogEvents,
        .. EventConstants.MemoryEvents,
        .. EventConstants.LatchEvents
    ];

    // What SQL Server 2019 CU29 returned: no column_store_fast_string_equals, no CXSYNC_PORT or CXSYNC_CONSUMER
    private static EventAvailability Sql2019() =>
        new(AllEventNames.Where(e => e != MissingOn2019).ToHashSet(), new HashSet<string> { "CXPACKET", "CXCONSUMER" });

    // What SQL Server 2022 and 2025 returned: everything
    private static EventAvailability Sql2022() =>
        new(AllEventNames.ToHashSet(), EventConstants.TimeTravelWaitTypes.ToHashSet());

    private static string Create(EventOptions options, EventAvailability? availability, bool isReplayMode = false) =>
        EventSql.GetCreateSessionSql("Sess", @"C:\Trace\Sess.xel", 1, isReplayMode, options, availability);

    [Fact]
    public void Default_Options_On_2019_Leave_Out_The_Missing_Columnstore_Event()
    {
        var sql = Create(new EventOptions(), Sql2019());

        Assert.DoesNotContain("column_store_fast_string_equals", sql);
        Assert.Contains("sqlserver.column_store_segment_eliminate", sql);
        Assert.Contains("sqlserver.page_split", sql);
    }

    [Fact]
    public void Default_Options_On_2022_Include_Every_Event()
    {
        var sql = Create(new EventOptions(), Sql2022());

        Assert.Contains("column_store_fast_string_equals", sql);
        Assert.Equal(Create(new EventOptions(), null), sql);
    }

    [Fact]
    public void Full_Trace_On_2019_Leaves_Out_The_Two_Missing_Wait_Types()
    {
        var sql = Create(new EventOptions { RecordTimeTravel = true }, Sql2019());

        Assert.Contains("opcode = 1 AND (wait_type = 'CXPACKET' OR wait_type = 'CXCONSUMER')", sql);
        Assert.DoesNotContain("CXSYNC_PORT", sql);
        Assert.DoesNotContain("CXSYNC_CONSUMER", sql);
    }

    [Fact]
    public void Full_Trace_On_2022_Keeps_All_Four_Wait_Types()
    {
        var sql = Create(new EventOptions { RecordTimeTravel = true }, Sql2022());

        Assert.Contains("opcode = 1 AND (wait_type = 'CXPACKET' OR wait_type = 'CXCONSUMER' "
                        + "OR wait_type = 'CXSYNC_PORT' OR wait_type = 'CXSYNC_CONSUMER')",
                        sql);
    }

    [Fact]
    public void Without_Availability_The_Session_Is_Unchanged()
    {
        var sql = Create(new EventOptions(), null);

        Assert.Contains(MissingOn2019, sql);
        Assert.Empty(EventSql.GetOmitted(false, new EventOptions(), null));
    }

    [Fact]
    public void Omitted_Lists_The_Event_Left_Out_On_2019()
    {
        Assert.Equal([MissingOn2019], EventSql.GetOmitted(false, new EventOptions(), Sql2019()));
    }

    [Fact]
    public void Omitted_Lists_The_Wait_Types_Left_Out_On_2019_For_Full_Trace()
    {
        var omitted = EventSql.GetOmitted(false, new EventOptions { RecordTimeTravel = true }, Sql2019());

        Assert.Equal(["CXSYNC_PORT", "CXSYNC_CONSUMER"], omitted);
    }

    [Fact]
    public void Omitted_Is_Empty_On_2022()
    {
        Assert.Empty(EventSql.GetOmitted(false, new EventOptions(), Sql2022()));
        Assert.Empty(EventSql.GetOmitted(false, new EventOptions { RecordTimeTravel = true }, Sql2022()));
    }

    [Fact]
    public void Full_Trace_Drops_The_Wait_Event_When_No_Wait_Type_Is_Available()
    {
        var availability = new EventAvailability(AllEventNames.ToHashSet(), new HashSet<string>());

        var sql = Create(new EventOptions { RecordTimeTravel = true }, availability);

        Assert.DoesNotContain("sqlos.wait_info", sql);
    }

    [Fact]
    public void Availability_Is_Unknown_When_The_Server_Returns_No_Events()
    {
        Assert.Null(EventAvailability.Create([], ["CXPACKET"]));
        Assert.NotNull(EventAvailability.Create(["sqlserver.page_split"], []));
    }

    [Fact]
    public void Availability_Lookup_Names_Every_Event_And_Wait_Type_The_Trace_Can_Ask_For()
    {
        var eventsSql = EventSql.GetAvailableEventsSql();
        var waitsSql = EventSql.GetAvailableWaitTypesSql();

        Assert.Contains("sys.dm_xe_objects", eventsSql);
        Assert.Contains("sys.dm_xe_packages", eventsSql);
        Assert.Contains($"N'{MissingOn2019}'", eventsSql);
        Assert.Contains("N'sqlos.wait_info'", eventsSql);
        Assert.Contains("sys.dm_xe_map_values", waitsSql);
        Assert.Contains("N'wait_types'", waitsSql);
        Assert.Contains("N'CXSYNC_PORT'", waitsSql);
    }
}
