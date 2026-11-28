namespace InternalsViewer.Query.Events.Waits;

internal static class WaitTypeExtensions
{
    private static readonly Dictionary<string, WaitType> ByName = Enum.GetValues<WaitType>()
                                                                      .GroupBy(w => w.ToString())
                                                                      .ToDictionary(g => g.Key, g => g.First());

    /// <summary>
    /// The enum member with this name, or <see cref="WaitType.UNKNOWN"/>
    /// </summary>
    /// <remarks>
    /// Matches names only, so a number that happens to be in the enum is not a match.
    /// </remarks>
    public static WaitType FromName(string name) => ByName.GetValueOrDefault(name, WaitType.UNKNOWN);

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