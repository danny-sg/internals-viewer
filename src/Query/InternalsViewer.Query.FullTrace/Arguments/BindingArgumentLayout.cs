using InternalsViewer.Query.FullTrace.Arguments.Enums;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.FullTrace.Locators.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Arguments;

/// <summary>
/// Finds the count and accessor flags parameters for an OLE DB binding array argument
/// </summary>
internal static class BindingArgumentLayout
{
    public const string AccessorFlagsType = FunctionSignature.EnumPrefix + "DBACCESSORFLAGS";

    private const string CountType = "unsigned __int64";

    private const string FlagsType = "unsigned long";

    private const string ExtendedFlagsType = "AccessorFlagEx";

    private const string ExtendedFlagsEnumType = FunctionSignature.EnumPrefix + ExtendedFlagsType;

    public static bool IsBindings(ArgumentSlot slot) => LocatorType.GetLocatorType(slot.Type) is { ValueType: LocatorValueType.Bindings };

    public static int GetCountIndex(IReadOnlyList<ArgumentSlot> slots, int bindings)
        => bindings > 0 && slots[bindings - 1] is { Type: CountType, Location: ArgumentLocation.Register or ArgumentLocation.Stack }
            ? bindings - 1
            : -1;

    public static int GetFlagsIndex(IReadOnlyList<ArgumentSlot> slots, int bindings)
    {
        var flags = GetCountIndex(slots, bindings) - 1;

        if (flags >= 0 && slots[flags].Type is ExtendedFlagsType or ExtendedFlagsEnumType)
        {
            flags--;
        }

        return flags >= 0 && slots[flags].Type == FlagsType ? flags : -1;
    }
}
