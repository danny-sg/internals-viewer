using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace InternalsViewer.Query;

/// <summary>
/// Removes the Extended Events session a trace creates, including when the query's own connection is gone, and
/// finds sessions an earlier run left behind
/// </summary>
internal static partial class EventSessionCleanup
{
    /// <summary>
    /// Stops and drops the session on the query's connection. If that fails because the connection is no longer open
    /// (the app lost it, or it was killed), drops it on another connection. A cleanup failure is logged, never thrown.
    /// </summary>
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

        // Any failure other than "no such session" (connection lost, command timeout, deadlock victim) may have left
        // the session on the server, so try again on a new connection
        if (isSessionMissing(lastFailure))
        {
            return;
        }

        try
        {
            // DROP stops a running session first
            await runOnNewConnection(EventSql.GetDropSessionSql(sessionName));
        }
        catch (Exception exception) when (isSessionMissing(exception))
        {
            // Gone already
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Event session {Session} could not be dropped and may still be running", sessionName);
        }
    }

    /// <summary>
    /// Msg 15151: the session does not exist (or the login cannot see it)
    /// </summary>
    internal static bool IsSessionMissing(Exception exception)
    {
        return exception is SqlException sqlException && sqlException.Errors.Cast<SqlError>().Any(e => e.Number == 15151);
    }

    /// <summary>
    /// The sessions from an earlier run to be dropped
    /// </summary>
    /// <remarks>
    /// A session records only the connection (session_id) it was created for. It is an orphan when that session_id
    /// no longer exists, or belongs to a connection that logged in after the session started, so a second copy of the
    /// app tracing on the same server, whose connection is older than its session, is never touched.
    /// </remarks>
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

    /// <summary>
    /// The QueryReplay_ sessions on the server with the predicate of their first event, and the time they were
    /// started (null when stopped). Returns nothing without the permission to see other connections.
    /// </summary>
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

    // The predicate text looks like: ([sqlserver].[session_id]=(52) AND ...)
    [GeneratedRegex(@"\[session_id\]=\((\d+)\)")]
    private static partial Regex SessionIdRegex();
}

internal sealed record LeftoverSession(string Name, string? Predicate, DateTime? StartTime);
