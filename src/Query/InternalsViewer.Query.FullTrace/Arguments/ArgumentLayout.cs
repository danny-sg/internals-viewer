using InternalsViewer.Query.FullTrace.Arguments.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Arguments;

/// <summary>
/// Models function arguments and their layout to slots (name/type/location/index/source)
/// </summary>
/// <remarks>
/// Functions use the Windows x64 calling conventions. The convention defines where an argument is located. This can be:
///
/// Sources:
/// 
///     Position 0-3
///     
///     -> Registers
///         - Integers/pointers: RCX, RDX, R8 and R9
///         - Floating point: XMM0, XMM1, XMM2, and XMM3
///     
///     Position 4-15
///     
///     -> Stack offset
/// 
///     Stack arguments are read at [RSP + 0x28 + (position - 4) * 8] - past the return address (8 bytes) and the 32 byte register home
///     space.
/// 
///     Position >= 16
///     
///     -> Not Captured
///
///     Variadic argument (... signifying variable number of arguments)
///
///     -> Not Captured. Registers from the variadic position onward are treated as potentially in use
///
/// Layout depends on whether the function is static or a class member as the first register for a member is always RCX as 'this'.
///
/// A hidden return buffer pointer, when present, also takes a position and shifts the remaining parameters.
///
/// Return types:
/// 
///     - Void - None
///     - Integer/pointers: RAX
///     - Floating point: XMM0
///     - Return buffers: RAX as a pointer
///
/// DG
/// </remarks>
public sealed record ArgumentLayout(IReadOnlyList<ArgumentSlot> Slots, string? ReturnType)
{
    public const int RegisterCount = 4;

    internal const int CapturedSlotCount = 16;

    public const int ReturnArgumentSlot = CapturedSlotCount;

    internal const int HomeSpaceSize = RegisterCount * sizeof(ulong);

    internal const int StackArgumentOffset = sizeof(ulong) + HomeSpaceSize;

    internal const string ThisRegisterName = "RCX";

    internal const string ReturnRegisterName = "RAX";

    public const string ReturnBuffer = "Return Buffer";

    private const string VoidType = "void";

    private const string VariadicType = "...";

    public static IReadOnlyList<string> Registers { get; } = [ThisRegisterName, "RDX", "R8", "R9"];

    public static ArgumentSlot ThisSlot { get; } = new("this", "this", ArgumentLocation.Register, 0, ThisRegisterName);

    private static string[] FloatingRegisters { get; } = [.. Enumerable.Range(0, RegisterCount).Select(p => $"XMM{p}")];

    private static string[] StackLocations { get; } = [.. Enumerable.Range(0, CapturedSlotCount).Select(FormatStackLocation)];

    public static ArgumentLayout GetLayout(FunctionSignature signature)
    {
        var isMember = signature.Type == FunctionType.Member;

        var slots = new ArgumentSlot[(isMember ? 1 : 0) + (signature.HasReturnBuffer ? 1 : 0) + signature.Parameters.Count];

        var position = 0;

        if (isMember)
        {
            slots[position] = ThisSlot;

            position++;
        }

        if (signature.HasReturnBuffer)
        {
            slots[position] = GetSlot(ReturnBuffer, $"{signature.ReturnType ?? VoidType} *", position);

            position++;
        }

        for (var i = 0; i < signature.Parameters.Count; i++, position++)
        {
            slots[position] = GetSlot(string.Empty, signature.Parameters[i], position);
        }

        return new ArgumentLayout(slots, signature.ReturnType);
    }

    internal static string GetStackLocation(int position)
        => position is >= RegisterCount and < CapturedSlotCount ? StackLocations[position] : FormatStackLocation(position);

    internal bool IsDeclared(string location)
    {
        if (location == ReturnRegisterName)
        {
            return ReturnType is null || (ReturnType != VoidType && !ArgumentValue.IsFloating(ReturnType));
        }

        foreach (var slot in Slots)
        {
            if (slot.Type == VariadicType && GetRegisterIndex(location) >= slot.Index)
            {
                return true;
            }

            if (slot.Location is ArgumentLocation.Register or ArgumentLocation.Stack && slot.Source == location)
            {
                return true;
            }
        }

        return false;
    }

    private static int GetStackOffset(int position) => StackArgumentOffset + (position - RegisterCount) * sizeof(ulong);

    private static string FormatStackLocation(int position) => $"[RSP+0x{GetStackOffset(position):X}]";

    private static int GetRegisterIndex(string location)
    {
        for (var index = 0; index < RegisterCount; index++)
        {
            if (Registers[index] == location)
            {
                return index;
            }
        }

        return -1;
    }

    private static ArgumentSlot GetSlot(string name, string type, int position)
    {
        if (position >= CapturedSlotCount || type == VariadicType)
        {
            var location = position >= RegisterCount ? GetStackLocation(position) : "Stack";

            return new ArgumentSlot(name, type, ArgumentLocation.NotCaptured, position, location);
        }

        if (position >= RegisterCount)
        {
            return new ArgumentSlot(name, type, ArgumentLocation.Stack, position, GetStackLocation(position));
        }

        return ArgumentValue.IsFloating(type)
            ? new ArgumentSlot(name, type, ArgumentLocation.FloatingRegister, position, FloatingRegisters[position])
            : new ArgumentSlot(name, type, ArgumentLocation.Register, position, Registers[position]);
    }
}
