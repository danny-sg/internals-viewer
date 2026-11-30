namespace InternalsViewer.Query.Events.Waits;

internal static class WaitTypeExtensions
{
    private static readonly Dictionary<string, WaitType> ByName = Enum.GetValues<WaitType>()
                                                                      .GroupBy(w => w.ToString())
                                                                      .ToDictionary(g => g.Key, g => g.First());

    public static WaitType FromName(string name) => ByName.GetValueOrDefault(name, WaitType.UNKNOWN);

    public static WaitType Resolve(ReadOnlySpan<char> name, out string waitTypeName)
    {
        if (name.IsEmpty)
        {
            waitTypeName = nameof(WaitType.UNKNOWN);

            return WaitType.UNKNOWN;
        }

        if (ByName.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out waitTypeName!, out var waitType))
        {
            return waitType;
        }

        waitTypeName = name.ToString();

        return WaitType.UNKNOWN;
    }

    public static bool IsPageIoLatchWait(this WaitType waitType)
    {
        return waitType switch
        {
            WaitType.PAGEIOLATCH_NL => true,
            WaitType.PAGEIOLATCH_KP => true,
            WaitType.PAGEIOLATCH_SH => true,
            WaitType.PAGEIOLATCH_UP => true,
            WaitType.PAGEIOLATCH_EX => true,
            WaitType.PAGEIOLATCH_DT => true,

            _ => false
        };
    }
}