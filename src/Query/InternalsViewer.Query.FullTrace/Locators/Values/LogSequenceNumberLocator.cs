using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.Interfaces;
using InternalsViewer.Query.FullTrace.Locators.Enums;

namespace InternalsViewer.Query.FullTrace.Locators.Values;

internal readonly record struct LogSequenceNumberLocator(Locator Locator)
{
    public LogSequenceNumber Lsn => new((int)(uint)Locator.Value, (int)(Locator.Value >> 32), (short)(ushort)Locator.Detail);

    public static Locator? Read(IMemoryReader memory, int argumentSlot, ulong address)
        => memory.TryRead(address, out ulong first) && memory.TryRead(address + sizeof(ulong), out ulong second)
            ? Create(argumentSlot, first, second)
            : null;

    public static Locator Create(int argumentSlot, ulong first, ulong second)
        => new(argumentSlot, LocatorValueType.LogSequenceNumber, first, (ushort)second);

    public override string ToString() => Lsn.ToString();
}
