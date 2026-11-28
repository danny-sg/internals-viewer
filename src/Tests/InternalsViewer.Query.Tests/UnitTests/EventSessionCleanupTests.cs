using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Query.Tests.UnitTests;

/// <summary>
/// The trace session is removed even when the query's connection is gone, and sessions left by an earlier run are found
/// </summary>
[Trait("Category", "Unit")]
public class EventSessionCleanupTests
{
    private sealed class Recorder
    {
        public List<string> OnQuery { get; } = [];

        public List<string> OnNew { get; } = [];
    }

    private static Task Clean(Recorder recorder,
                              Func<string, Task> onQuery,
                              Func<string, Task>? onNew = null,
                              Func<Exception, bool>? isSessionMissing = null)
    {
        return EventSessionCleanup.StopAndDrop("Sess",
                                               async sql =>
                                               {
                                                   recorder.OnQuery.Add(sql);
                                                   await onQuery(sql);
                                               },
                                               async sql =>
                                               {
                                                   recorder.OnNew.Add(sql);
                                                   await (onNew?.Invoke(sql) ?? Task.CompletedTask);
                                               },
                                               NullLogger.Instance,
                                               isSessionMissing);
    }

    // A SqlException cannot be built in a test, so the "no such session" decision is passed in
    private static bool IsMsg15151(Exception exception) => exception.Message.Contains("Msg 15151");

    [Fact]
    public async Task Cleanup_Stops_Then_Drops_On_The_Query_Connection()
    {
        var recorder = new Recorder();

        await Clean(recorder, _ => Task.CompletedTask);

        Assert.Equal([EventSql.GetStopSessionSql("Sess"), EventSql.GetDropSessionSql("Sess")], recorder.OnQuery);
        Assert.Empty(recorder.OnNew);
    }

    [Fact]
    public async Task Cleanup_Drops_On_A_New_Connection_When_The_Query_Connection_Is_Gone()
    {
        var recorder = new Recorder();

        await Clean(recorder, _ => throw new InvalidOperationException("connection closed"));

        Assert.Equal([EventSql.GetDropSessionSql("Sess")], recorder.OnNew);
    }

    [Fact]
    public async Task Cleanup_Drops_On_A_New_Connection_When_The_Drop_Times_Out_On_An_Open_Connection()
    {
        var recorder = new Recorder();

        await Clean(recorder,
                    sql => sql.StartsWith("DROP") ? throw new TimeoutException("Execution Timeout Expired") : Task.CompletedTask);

        Assert.Equal([EventSql.GetDropSessionSql("Sess")], recorder.OnNew);
    }

    [Fact]
    public void Only_A_Server_Error_15151_Means_The_Session_Is_Missing()
    {
        Assert.False(EventSessionCleanup.IsSessionMissing(new TimeoutException("Msg 15151")));
        Assert.False(EventSessionCleanup.IsSessionMissing(new InvalidOperationException()));
    }

    [Fact]
    public async Task Cleanup_Does_Not_Open_A_New_Connection_When_The_Server_Said_The_Session_Is_Missing()
    {
        var recorder = new Recorder();

        await Clean(recorder, _ => throw new InvalidOperationException("Msg 15151"), isSessionMissing: IsMsg15151);

        Assert.Empty(recorder.OnNew);
    }

    [Fact]
    public async Task Cleanup_Does_Not_Warn_When_The_New_Connection_Finds_The_Session_Already_Gone()
    {
        var recorder = new Recorder();

        await Clean(recorder,
                    _ => throw new InvalidOperationException("connection closed"),
                    _ => throw new InvalidOperationException("Msg 15151"),
                    IsMsg15151);

        Assert.Single(recorder.OnNew);
    }

    [Fact]
    public async Task Cleanup_Still_Drops_When_Stop_Fails()
    {
        var recorder = new Recorder();

        await Clean(recorder,
                    sql => sql.StartsWith("ALTER") ? throw new InvalidOperationException("stop failed") : Task.CompletedTask);

        Assert.Equal(2, recorder.OnQuery.Count);
        Assert.Empty(recorder.OnNew);
    }

    [Fact]
    public async Task Cleanup_Failure_On_The_New_Connection_Is_Not_Thrown()
    {
        var recorder = new Recorder();

        await Clean(recorder,
                    _ => throw new InvalidOperationException("connection closed"),
                    _ => throw new TimeoutException("cannot connect"));

        Assert.Single(recorder.OnNew);
    }

    // Leftover sessions

    private static readonly DateTime Started = new(2026, 11, 27, 10, 0, 0);

    // The predicate text is what SQL Server 2022 returned for a session with this filter
    private static LeftoverSession Running(string name, int spid) =>
        new(name, $"([sqlserver].[session_id]=({spid}) AND NOT [sqlserver].[sql_text] like '%{name}%')", Started);

    [Fact]
    public void Sweep_Drops_A_Session_Whose_Connection_No_Longer_Exists()
    {
        var logins = new Dictionary<int, DateTime> { [51] = Started.AddHours(-1) };

        Assert.Equal(["QueryReplay_old"], EventSessionCleanup.FindOrphans([Running("QueryReplay_old", 77)], logins));
    }

    [Fact]
    public void Sweep_Keeps_A_Session_Another_Copy_Of_The_App_Is_Tracing_With()
    {
        // The connection logged in before the session started: it is the session's own connection
        var logins = new Dictionary<int, DateTime> { [77] = Started.AddMinutes(-5) };

        Assert.Empty(EventSessionCleanup.FindOrphans([Running("QueryReplay_live", 77)], logins));
    }

    [Fact]
    public void Sweep_Drops_A_Session_Whose_Session_Id_Now_Belongs_To_A_Newer_Connection()
    {
        var logins = new Dictionary<int, DateTime> { [77] = Started.AddMinutes(5) };

        Assert.Equal(["QueryReplay_old"], EventSessionCleanup.FindOrphans([Running("QueryReplay_old", 77)], logins));
    }

    [Fact]
    public void Sweep_Keeps_A_Session_That_Is_Created_But_Not_Started_While_Its_Connection_Exists()
    {
        var notStarted = Running("QueryReplay_waiting", 77) with { StartTime = null };

        var logins = new Dictionary<int, DateTime> { [77] = Started.AddMinutes(5) };

        Assert.Empty(EventSessionCleanup.FindOrphans([notStarted], logins));
        Assert.Equal(["QueryReplay_waiting"], EventSessionCleanup.FindOrphans([notStarted], new Dictionary<int, DateTime>()));
    }

    [Fact]
    public void Sweep_Keeps_A_Session_Whose_Predicate_Cannot_Be_Read()
    {
        var session = new LeftoverSession("QueryReplay_odd", "([sqlserver].[database_id]=(5))", Started);

        Assert.Empty(EventSessionCleanup.FindOrphans([session], new Dictionary<int, DateTime>()));
        Assert.Empty(EventSessionCleanup.FindOrphans([session with { Predicate = null }], new Dictionary<int, DateTime>()));
    }
}
