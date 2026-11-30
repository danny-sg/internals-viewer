namespace InternalsViewer.Query;

internal sealed record EventAvailability(IReadOnlySet<string> Events, IReadOnlySet<string> WaitTypes)
{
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
