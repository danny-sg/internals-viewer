namespace InternalsViewer.Query.FullTrace.Memory.Structures.Batches;

public sealed record DeepDataEntry(ulong Address, int Length, byte[] Data)
{
    internal const int HeaderSize = 2 * sizeof(ushort);

    public int Size => HeaderSize + Length;
}
