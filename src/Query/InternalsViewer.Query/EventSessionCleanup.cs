using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace InternalsViewer.Query;

internal static partial class EventSessionCleanup
{
    internal static async Task StopAndDrop(string sessionName,
                                           Func<string, Task> runOnQueryConnection,
                                           Func<string, Task> runOnNewConnection,
                                           ILogger logger,
                                           Func<Exception, bool>? isSessionMissing = null)
    {
        isSessionMissing ??= IsSessionMissing;

        try
        {
            await runOnQueryConnection(EventSql.GetStopSessionSql(sessionName));
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "Event session {Session} could not be stopped", sessionName);
        }

        Exception lastFailure;

        try
        {
            await runOnQueryConnection(EventSql.GetDropSessionSql(sessionName));

            return;
        }
        catch (Exception exception)
        {
            lastFailure = exception;

            logger.LogDebug(exception, "Event session {Session} could not be dropped on the query connection", sessionName);
        }

        if (isSessionMissing(lastFailure))
        {
            return;
        }

        try
        {
            await runOnNewConnection(EventSql.GetDropSessionSql(sessionName));
        }
        catch (Exception exception) when (isSessionMissing(exception))
        {
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Event session {Session} could not be dropped and may still be running", sessionName);
        }
    }

    internal static bool IsSessionMissing(Exception exception)
    {
        return exception is SqlException sqlException && sqlException.Errors.Cast<SqlError>().Any(e => e.Number == 15151);
    }

    internal static List<string> FindOrphans(IEnumerable<LeftoverSession> sessions,
                                             IReadOnlyDictionary<int, DateTime> loginTimes)
    {
        var orphans = new List<string>();

        foreach (var session in sessions)
        {
            var match = SessionIdRegex().Match(session.Predicate ?? string.Empty);

            if (!match.Success)
            {
                continue;
            }

            var spid = int.Parse(match.Groups[1].Value);

            if (!loginTimes.TryGetValue(spid, out var loginTime)
                || (session.StartTime is { } started && loginTime > started))
            {
                orphans.Add(session.Name);
            }
        }

        return orphans;
    }

    internal const string GetLeftoverSessionsSql = @"
                SELECT s.name, p.predicate, x.create_time
                FROM   sys.server_event_sessions AS s
                CROSS APPLY (SELECT TOP (1) e.predicate
                             FROM   sys.server_event_session_events AS e
                             WHERE  e.event_session_id = s.event_session_id
                             AND    e.predicate IS NOT NULL) AS p
                LEFT JOIN sys.dm_xe_sessions AS x
                  ON      x.name = s.name
                WHERE   s.name LIKE N'QueryReplay[_]%'
                AND     (   HAS_PERMS_BY_NAME(NULL, NULL, N'VIEW SERVER STATE') = 1
                         OR HAS_PERMS_BY_NAME(NULL, NULL, N'VIEW SERVER PERFORMANCE STATE') = 1);";

    internal const string GetLoginTimesSql = "SELECT session_id, login_time FROM sys.dm_exec_sessions;";

    [GeneratedRegex(@"\[session_id\]=\((\d+)\)")]
    private static partial Regex SessionIdRegex();
}

internal sealed record LeftoverSession(string Name, string? Predicate, DateTime? StartTime);
