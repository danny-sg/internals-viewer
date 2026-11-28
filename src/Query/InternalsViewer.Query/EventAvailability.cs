namespace InternalsViewer.Query;

/// <summary>
/// The Extended Events the connected server has, out of the ones a trace asks for
/// </summary>
/// <remarks>
/// Servers differ: SQL Server 2019 has no column_store_fast_string_equals event and no CXSYNC_PORT or CXSYNC_CONSUMER
/// wait type, and CREATE EVENT SESSION fails if a name it is given is unknown.
/// </remarks>
/// <param name="Events">Event names as "package.event", e.g. "sqlserver.page_split"</param>
/// <param name="WaitTypes">Wait type names from the wait_types map</param>
internal sealed record EventAvailability(IReadOnlySet<string> Events, IReadOnlySet<string> WaitTypes)
{
    /// <summary>
    /// Builds the availability from what the server returned, or null (which means "do not filter") when the server
    /// returned no events at all, as it does for a login that cannot read the Extended Events metadata
    /// </summary>
    internal static EventAvailability? Create(IEnumerable<string> events, IEnumerable<string> waitTypes)
    {
        var eventSet = new HashSet<string>(events, StringComparer.OrdinalIgnoreCase);

        if (eventSet.Count == 0)
        {
            return null;
        }

        return new EventAvailability(eventSet, new HashSet<string>(waitTypes, StringComparer.OrdinalIgnoreCase));
    }
}
