using System.Numerics;
using System.Runtime.CompilerServices;
using InternalsViewer.Query.Interfaces;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

public static class MemoryReaderFieldExtensions
{
    public static bool TryRead<T>(this IMemoryReader memory, ulong holder, MemoryField field, out T value) where T : IBinaryInteger<T>
    {
        var size = Math.Min(field.Length, Unsafe.SizeOf<T>());

        Span<byte> bytes = stackalloc byte[size];

        if (memory.Read(holder + (ulong)field.Offset, bytes) != size)
        {
            value = T.Zero;

            return false;
        }

        value = T.ReadLittleEndian(bytes, isUnsigned: !T.IsNegative(T.AllBitsSet));

        return true;
    }
}
