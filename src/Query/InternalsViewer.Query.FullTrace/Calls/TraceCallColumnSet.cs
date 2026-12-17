using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Locators;

namespace InternalsViewer.Query.FullTrace.Calls;

internal readonly struct TraceCallColumnSet(ulong[] values, int callCount, int stackSlotCount = 0)
{
    public const int ValueCount = 11;

    internal const int FromSequenceIndex = 0;

    internal const int FromStepsIndex = 1;

    internal const int FlagsIndex = 2;

    internal const int IntegerOffset = 3;

    internal const int ReturnValueIndex = 7;

    internal const int NodeIndex = 8;

    internal const int ToSequenceIndex = 9;

    internal const int ToStepsIndex = 10;

    internal const ulong ReturnedFlag = 1ul << 32;

    private const ulong UnknownSequence = ulong.MaxValue;

    public ulong[] Values => values;

    internal int CallCount => callCount;

    internal int StackSlotCount => stackSlotCount;

    internal TracePosition GetFromPosition(int callIndex) => new(Get(FromSequenceIndex, callIndex), Get(FromStepsIndex, callIndex));

    internal TracePosition GetToPosition(int callIndex) => new(Get(ToSequenceIndex, callIndex), Get(ToStepsIndex, callIndex));

    internal uint GetThread(int callIndex) => (uint)Get(FlagsIndex, callIndex);

    internal bool IsReturned(int callIndex) => (Get(FlagsIndex, callIndex) & ReturnedFlag) != 0;

    internal ulong GetRegister(int callIndex, int slot) => Get(IntegerOffset + slot, callIndex);

    internal ulong? GetStackValue(int callIndex, int position)
        => position - ArgumentLayout.RegisterCount is >= 0 and var slot && slot < stackSlotCount ? Get(ValueCount + slot, callIndex) : null;

    internal ulong GetReturnValue(int callIndex) => Get(ReturnValueIndex, callIndex);

    internal int GetReplayNodeIndex(int callIndex) => (int)Get(NodeIndex, callIndex);

    internal TraceArgumentCall GetCall(int callIndex, IReadOnlyList<Locator>? locators = null)
    {
        var slots = new ulong[ArgumentLayout.RegisterCount + stackSlotCount];

        for (var slot = 0; slot < ArgumentLayout.RegisterCount; slot++)
        {
            slots[slot] = GetRegister(callIndex, slot);
        }

        for (var slot = 0; slot < stackSlotCount; slot++)
        {
            slots[ArgumentLayout.RegisterCount + slot] = Get(ValueCount + slot, callIndex);
        }

        return new TraceArgumentCall(GetFromPosition(callIndex),
                                     GetThread(callIndex),
                                     IsReturned(callIndex),
                                     slots,
                                     GetReturnValue(callIndex),
                                     GetReplayNodeIndex(callIndex))
        {
            Locators = locators ?? [],
            ToPosition = GetToPosition(callIndex)
        };
    }

    internal void SetToPosition(int callIndex, TracePosition toPosition, ulong returnValue, bool returned)
    {
        Set(ToSequenceIndex, callIndex, toPosition.Sequence);

        Set(ToStepsIndex, callIndex, toPosition.Steps);

        if (returned)
        {
            Set(ReturnValueIndex, callIndex, returnValue);

            Set(FlagsIndex, callIndex, Get(FlagsIndex, callIndex) | ReturnedFlag);
        }
    }

    internal static void Encode(Span<ulong> values, int callCount)
    {
        var fromSequences = values.Slice(FromSequenceIndex * callCount, callCount);

        var toSequences = values.Slice(ToSequenceIndex * callCount, callCount);

        for (var callIndex = callCount - 1; callIndex >= 0; callIndex--)
        {
            if (toSequences[callIndex] != UnknownSequence)
            {
                toSequences[callIndex] -= fromSequences[callIndex];
            }

            if (callIndex > 0)
            {
                fromSequences[callIndex] -= fromSequences[callIndex - 1];
            }
        }
    }

    public static void Decode(Span<ulong> values, int callCount)
    {
        var fromSequences = values.Slice(FromSequenceIndex * callCount, callCount);

        var toSequences = values.Slice(ToSequenceIndex * callCount, callCount);

        for (var callIndex = 0; callIndex < callCount; callIndex++)
        {
            if (callIndex > 0)
            {
                fromSequences[callIndex] += fromSequences[callIndex - 1];
            }

            if (toSequences[callIndex] != UnknownSequence)
            {
                toSequences[callIndex] += fromSequences[callIndex];
            }
        }
    }

    private ulong Get(int column, int callIndex) => values[column * callCount + callIndex];

    private void Set(int column, int callIndex, ulong value) => values[column * callCount + callIndex] = value;
}
