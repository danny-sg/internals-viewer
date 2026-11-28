using InternalsViewer.Query.Events.Properties;
using InternalsViewer.Query.Helpers;

namespace InternalsViewer.Query.Events.Latches;

[EventItemName("Latch")]
public sealed partial record LatchEvent : PageEngineEvent
{
    [EventProperty("Mode")]
    public LatchMode LatchMode { get; init; }

    private readonly string? _latchClassName;

    /// <summary>
    /// The latch class as the server names it
    /// </summary>
    /// <remarks>
    /// This is the source of truth. The numbers behind latch classes differ between SQL Server versions, so
    /// <see cref="LatchClass"/> is only a convenience for the classes the enum knows. An event that sets only
    /// <see cref="LatchClass"/> reports that enum's name.
    /// </remarks>
    public string LatchClassName
    {
        get => _latchClassName ?? LatchClass.ToString();
        init => _latchClassName = value;
    }

    /// <summary>
    /// <see cref="LatchClassName"/> as an enum, or <see cref="Latches.LatchClass.UNKNOWN"/> for a name the enum does not have
    /// </summary>
    public LatchClass LatchClass { get; init; }

    /// <summary>
    /// What the property pane shows: the enum's friendly description where it has one, otherwise the server's name
    /// </summary>
    [EventProperty("Latch Class")]
    public string LatchClassText => LatchClass == LatchClass.UNKNOWN ? LatchClassName : EventPropertyFormatter.Enum(LatchClass);

    //public override string Name => "Latch";

    public override string Description => $"Latch: {LatchClassName} {LatchMode} - {PageAddress}";

    public override string Detail
    {
        get
        {
            var name = EventItemName.Get(GetType());

            var latchClassName = LatchClass == LatchClass.UNKNOWN ? LatchClassName : EventItemName.Get(LatchClass);

            var latchModeName = EventItemName.Get(LatchMode);

            if (!string.IsNullOrEmpty(latchModeName))
            {
                latchModeName = $" ({latchModeName})";
            }

            if(string.IsNullOrEmpty(ObjectName))
            {
                return $"{latchClassName} {name}: {PageAddress}";
            }

            return $"{latchClassName} {name}{latchModeName}: {PageAddress} - {ObjectName}";
        }
    }

    [EventProperty("Latch Address", Type = EventPropertyType.Address)]
    public ulong? LatchAddress { get; set; }
}