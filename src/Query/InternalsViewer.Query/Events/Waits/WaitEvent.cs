using InternalsViewer.Query.Events.Properties;

namespace InternalsViewer.Query.Events.Waits;

/// <summary>
/// A wait recorded against a task
/// </summary>
/// <remarks>
/// A page IO wait carries the page it was waiting on, which it takes from the latch suspend that measures it — see
/// <see cref="Consolidation.WaitAligner"/>. Other wait types have no page and leave it null.
/// </remarks>
public sealed partial record WaitEvent : PageEngineEvent
{
    private string? _waitTypeName;

    /// <summary>
    /// The wait type as the server names it
    /// </summary>
    /// <remarks>
    /// This is the source of truth. The numbers behind wait types differ between SQL Server versions and the enum cannot list a
    /// wait newer than the build it came from, so <see cref="WaitType"/> is only a convenience for the waits the enum knows.
    /// An event that sets only <see cref="WaitType"/> reports that enum's name.
    /// </remarks>
    public string WaitTypeName
    {
        get => _waitTypeName ?? WaitType.ToString();
        set => _waitTypeName = value;
    }

    /// <summary>
    /// <see cref="WaitTypeName"/> as an enum, or <see cref="Waits.WaitType.UNKNOWN"/> for a name the enum does not have
    /// </summary>
    public WaitType WaitType { get; set; }

    /// <summary>
    /// The resource the task is waiting on, which for a page IO wait is the address of the BUF latch
    /// </summary>
    [EventProperty("Resource", Type = EventPropertyType.Address)]
    public ulong? WaitResource { get; set; }

    /// <summary>
    /// What the property pane shows: the enum's friendly description where it has one, otherwise the server's name
    /// </summary>
    [EventProperty("Wait Type")]
    public string WaitTypeText => WaitType == WaitType.UNKNOWN ? WaitTypeName : EventPropertyFormatter.Enum(WaitType);

    public override string Description => $"Wait: {WaitTypeName}";

    [EventProperty("End")]
    public bool IsEnd { get; set; }
}