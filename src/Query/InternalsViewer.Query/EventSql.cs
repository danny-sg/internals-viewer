using System.Text;

namespace InternalsViewer.Query;

internal static class EventSql
{
    internal static string GetFileLocationSql()
    {
        return @"
                SELECT LEFT(
                    CAST(SERVERPROPERTY('ErrorLogFileName') AS NVARCHAR(4000)),
                    LEN(CAST(SERVERPROPERTY('ErrorLogFileName') AS NVARCHAR(4000)))
                    - PATINDEX('%[\/]%', REVERSE(CAST(SERVERPROPERTY('ErrorLogFileName') AS NVARCHAR(4000))))
            );";
    }

    internal static string GetDropSessionSql(string sessionName)
    {
        return $"DROP EVENT SESSION [{sessionName}] ON SERVER;";
    }

    internal static string GetStartSessionSql(string sessionName)
    {
        return $"ALTER EVENT SESSION [{sessionName}] ON SERVER STATE = START;";
    }

    internal static string GetStopSessionSql(string sessionName)
    {
        return $"ALTER EVENT SESSION [{sessionName}] ON SERVER STATE = STOP;";
    }

    /// <summary>
    /// Which of the events a trace can ask for the server has. See <see cref="EventAvailability"/>
    /// </summary>
    internal static string GetAvailableEventsSql()
    {
        var names = EventConstants.Events
                                  .Concat(EventConstants.TimeTravelEvents)
                                  .Concat(EventConstants.ColumnstoreEvents)
                                  .Concat(EventConstants.BatchModeEvents)
                                  .Concat(EventConstants.LockEvents)
                                  .Concat(EventConstants.WaitEvents)
                                  .Concat(EventConstants.LogEvents)
                                  .Concat(EventConstants.MemoryEvents)
                                  .Concat(EventConstants.LatchEvents)
                                  .Distinct();

        return $@"
                SELECT p.name + N'.' + o.name
                FROM   sys.dm_xe_objects AS o
                JOIN   sys.dm_xe_packages AS p
                  ON   p.guid = o.package_guid
                WHERE  o.object_type = N'event'
                AND    p.name + N'.' + o.name IN ({QuotedList(names)});";
    }

    /// <summary>
    /// Which of the wait types a trace can name in a predicate the server has
    /// </summary>
    internal static string GetAvailableWaitTypesSql()
    {
        return $@"
                SELECT mv.map_value
                FROM   sys.dm_xe_map_values AS mv
                WHERE  mv.name = N'wait_types'
                AND    mv.map_value IN ({QuotedList(EventConstants.TimeTravelWaitTypes)});";
    }

    private static string QuotedList(IEnumerable<string> names) => string.Join(", ", names.Select(n => $"N'{n}'"));

    /// <summary>
    /// The events a session records. Events the server does not have are left out, when the server's list is known
    /// </summary>
    internal static List<string> GetSessionEvents(bool isReplayMode,
                                                  EventOptions eventOptions,
                                                  EventAvailability? availability)
    {
        var sessionEvents = eventOptions.RecordTimeTravel
            ? new List<string>(EventConstants.TimeTravelEvents)
            : TraceEvents(isReplayMode, eventOptions);

        if (availability is not null)
        {
            sessionEvents.RemoveAll(e => !availability.Events.Contains(e));

            if (eventOptions.RecordTimeTravel && GetWaitTypes(availability).Count == 0)
            {
                // A wait_info predicate with no wait types is not valid, and every wait would be noise
                sessionEvents.Remove(EventConstants.WaitInfoEvent);
            }
        }

        return sessionEvents;
    }

    /// <summary>
    /// The events and wait types left out of the session because the server does not have them, for telling the user
    /// </summary>
    internal static List<string> GetOmitted(bool isReplayMode, EventOptions eventOptions, EventAvailability? availability)
    {
        var requested = GetSessionEvents(isReplayMode, eventOptions, null);

        var omitted = requested.Except(GetSessionEvents(isReplayMode, eventOptions, availability)).ToList();

        if (availability is not null && eventOptions.RecordTimeTravel)
        {
            omitted.AddRange(EventConstants.TimeTravelWaitTypes.Except(GetWaitTypes(availability),
                                                                       StringComparer.OrdinalIgnoreCase));
        }

        return omitted;
    }

    private static List<string> GetWaitTypes(EventAvailability? availability)
    {
        return availability is null
            ? [.. EventConstants.TimeTravelWaitTypes]
            : [.. EventConstants.TimeTravelWaitTypes.Where(availability.WaitTypes.Contains)];
    }

    internal static string GetCreateSessionSql(string sessionName,
                                               string filePath,
                                               short spid,
                                               bool isReplayMode,
                                               EventOptions eventOptions,
                                               EventAvailability? availability = null)
    {
        var sessionEvents = GetSessionEvents(isReplayMode, eventOptions, availability);

        var sessionActions = new List<string>(EventConstants.Actions);

        if (eventOptions.RecordTimeTravel)
        {
            sessionActions.AddRange(EventConstants.TimeTravelActions);
        }

        var stringBuilder = new StringBuilder();

        stringBuilder.AppendLine($"CREATE EVENT SESSION [{sessionName}] ON SERVER");

        for (var i = 0; i < sessionEvents.Count; i++)
        {
            var eventName = sessionEvents[i];

            stringBuilder.Append($"ADD EVENT {eventName}");

            if (sessionActions.Count > 0)
            {
                stringBuilder.AppendLine();
                stringBuilder.Append("(\n");

                stringBuilder.Append("\n    ACTION (");

                stringBuilder.Append(string.Join(", ", sessionActions));

                stringBuilder.Append(")\n");
                stringBuilder.Append("    WHERE (");

                stringBuilder.Append($"sqlserver.session_id = {spid}");
                stringBuilder.Append($" AND sqlserver.sql_text NOT LIKE '%{sessionName}%'");

                if (eventOptions.RecordTimeTravel && eventName == EventConstants.WaitInfoEvent)
                {
                    var waits = string.Join(" OR ", GetWaitTypes(availability).Select(w => $"wait_type = '{w}'"));

                    stringBuilder.Append($" AND opcode = 1 AND ({waits})");
                }

                stringBuilder.Append(')');

                stringBuilder.Append("\n)");
            }

            if (i < sessionEvents.Count - 1)
            {
                stringBuilder.AppendLine(",");
            }
            else
            {
                stringBuilder.AppendLine();
            }
        }

        // MAX_FILE_SIZE is in MB; when unset (0) SQL Server's default (1 GB) applies.
        var maxFileSize = eventOptions.MaxTraceSizeMb > 0
            ? $"\n       ,MAX_FILE_SIZE      = ({eventOptions.MaxTraceSizeMb})"
            : string.Empty;

        stringBuilder.AppendLine($@"
ADD TARGET package0.event_file
(
    SET FILENAME           = '{filePath}'{maxFileSize}
       ,MAX_ROLLOVER_FILES = (1)
);");

        return stringBuilder.ToString();
    }

    private static List<string> TraceEvents(bool isReplayMode, EventOptions eventOptions)
    {
        var sessionEvents = new List<string>(EventConstants.Events);

        if (isReplayMode)
        {
            sessionEvents.AddRange(EventConstants.LogEvents);
        }

        // Always include lock, wait, and latch events for event grouping
        sessionEvents.AddRange(EventConstants.LockEvents);

        sessionEvents.AddRange(EventConstants.WaitEvents);

        sessionEvents.AddRange(EventConstants.LatchEvents);

        if (eventOptions.IncludeMemory)
        {
            sessionEvents.AddRange(EventConstants.MemoryEvents);
        }

        if (eventOptions.IncludeBatchMode)
        {
            sessionEvents.AddRange(EventConstants.BatchModeEvents);
        }

        if (eventOptions.IncludeColumnstore)
        {
            sessionEvents.AddRange(EventConstants.ColumnstoreEvents);
        }

        return sessionEvents;
    }
}
