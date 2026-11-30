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

    public string WaitTypeName
    {
        get => _waitTypeName ?? WaitType.ToString();
        set => _waitTypeName = value;
    }

    public WaitType WaitType { get; set; }

    /// <summary>
    /// The resource the task is waiting on, which for a page IO wait is the address of the BUF latch
    /// </summary>
    [EventProperty("Resource", Type = EventPropertyType.Address)]
    public ulong? WaitResource { get; set; }

    [EventProperty("Wait Type")]
    public string WaitTypeText => WaitType == WaitType.UNKNOWN ? WaitTypeName : EventPropertyFormatter.Enum(WaitType);

    public override string Description => $"Wait: {WaitTypeName}";

    [EventProperty("End")]
    public bool IsEnd { get; set; }
}