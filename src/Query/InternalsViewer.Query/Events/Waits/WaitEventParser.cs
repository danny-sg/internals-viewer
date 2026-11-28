using InternalsViewer.Internals.Engine.Database;

namespace InternalsViewer.Query.Events.Waits;

internal class WaitEventParser
{
    public static WaitEvent? Map(DatabaseSource? databaseSource, EventResult e)
    {
        // The map key behind wait_type is not the same on every SQL Server version, so only the name in the XML is used
        var waitTypeName = e.GetText("wait_type");

        if (waitTypeName.Length == 0)
        {
            waitTypeName = nameof(WaitType.UNKNOWN);
        }

        if (WaitEventFilter.CanIgnore(waitTypeName))
        {
            return null;
        }

        var isEnd = e.GetInt("opcode") == 1;

        var waitResource = e.GetUlong("wait_resource");

        // wait_info reports its duration in milliseconds
        var duration = (e.GetLong("duration") ?? 0) * 1000;

        var waitEvent = new WaitEvent
        {
            Name = "Wait",
            Timestamp = e.Timestamp,
            DatabaseId = e.GetDatabaseId(),
            WaitTypeName = waitTypeName,
            WaitType = WaitTypeExtensions.FromName(waitTypeName),
            IsEnd = isEnd,
            WaitResource = waitResource,
            DurationUs = duration,
        };

        return waitEvent;
    }
}