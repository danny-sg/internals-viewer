using InternalsViewer.Internals.Engine.Database;

namespace InternalsViewer.Query.Events.Waits;

internal class WaitEventParser
{
    public static WaitEvent? Map(DatabaseSource? databaseSource, EventResult e)
    {
        e.TryGetTextSpan("wait_type", out var waitTypeText);

        var waitType = WaitTypeExtensions.Resolve(waitTypeText, out var waitTypeName);

        if (WaitEventFilter.CanIgnore(waitTypeName))
        {
            return null;
        }

        var isEnd = e.GetInt("opcode") == 1;

        var waitResource = e.GetUlong("wait_resource");

        var duration = (e.GetLong("duration") ?? 0) * 1000;

        var waitEvent = new WaitEvent
        {
            Name = "Wait",
            Timestamp = e.Timestamp,
            DatabaseId = e.GetDatabaseId(),
            WaitTypeName = waitTypeName,
            WaitType = waitType,
            IsEnd = isEnd,
            WaitResource = waitResource,
            DurationUs = duration,
        };

        return waitEvent;
    }
}