using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Arguments.Enums;
using InternalsViewer.Query.FullTrace.Locators;

namespace InternalsViewer.Query.FullTrace.Calls;

public sealed record TraceArgumentCall(TracePosition FromPosition,
                                       uint ThreadId,
                                       bool Returned,
                                       ulong[] IntegerSlots,
                                       ulong ReturnValue,
                                       int ReplayNodeIndex = -1)
{
    public IReadOnlyList<Locator> Locators { get; init; } = [];

    public TracePosition ToPosition { get; init; } = TracePosition.Unknown;

    internal ulong ReturnedValue => Returned ? ReturnValue : 0;

    public static bool IsCaptured(ArgumentSlot slot) => slot.Location is ArgumentLocation.Register or ArgumentLocation.Stack;

    public static bool IsReturnCaptured(string returnType) => !ArgumentValue.IsFloating(returnType);

    public ulong? GetValue(ArgumentSlot slot) => slot.Location switch
    {
        ArgumentLocation.Register 
            => IntegerSlots[slot.Index],
        ArgumentLocation.Stack 
            => GetStackValue(slot.Index),
        _ => null
    };

    internal ulong? GetStackValue(int position)
        => position >= ArgumentLayout.RegisterCount && position < IntegerSlots.Length ? IntegerSlots[position] : null;

    public ulong GetSlot(int index) => index >= 0 && index < IntegerSlots.Length ? IntegerSlots[index] : 0;

    public Locator? GetLocator(int argumentSlot)
    {
        foreach (var locator in Locators)
        {
            if (locator.ArgumentSlot == argumentSlot)
            {
                return locator;
            }
        }

        return null;
    }
}
