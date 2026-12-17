using System.Buffers.Binary;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.Interfaces;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Fields;

[Trait("Category", "Unit")]
public class MemoryReaderFieldExtensionsTests
{
    private const ulong Holder = 0x1000;

    [Fact]
    public void A_Field_Reads_At_Its_Offset_From_The_Holder()
    {
        var data = new byte[0x20];

        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(0x08), 0x1122334455667788);

        Assert.True(new Memory(data).TryRead(Holder, new MemoryField("Next", 0x08, sizeof(ulong)), out ulong value));

        Assert.Equal(0x1122334455667788UL, value);
    }

    [Fact]
    public void A_Field_Narrower_Than_An_Unsigned_Type_Is_Zero_Extended()
    {
        var data = new byte[0x20];

        data.AsSpan(0x04, 0x08).Fill(0xFF);

        Assert.True(new Memory(data).TryRead(Holder, new MemoryField("HoBt Id", 0x04, 6), out ulong value));

        Assert.Equal(0x0000FFFFFFFFFFFFUL, value);
    }

    [Fact]
    public void A_Field_Narrower_Than_A_Signed_Type_Is_Sign_Extended()
    {
        var data = new byte[0x20];

        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(0x10), -2);

        data[0x12] = 0x7F;

        Assert.True(new Memory(data).TryRead(Holder, new MemoryField("Side", 0x10, sizeof(short)), out int value));

        Assert.Equal(-2, value);
    }

    [Fact]
    public void A_Field_Wider_Than_The_Type_Reads_Its_Low_Bytes()
    {
        var data = new byte[0x20];

        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(0x08), 0x1122334455667788);

        Assert.True(new Memory(data).TryRead(Holder, new MemoryField("Next", 0x08, sizeof(ulong)), out uint value));

        Assert.Equal(0x55667788U, value);
    }

    [Fact]
    public void A_Field_That_Cannot_Be_Read_In_Full_Is_Not_Read()
    {
        var data = new byte[0x20];

        Assert.False(new Memory(data).TryRead(Holder, new MemoryField("Next", 0x1C, sizeof(ulong)), out ulong value));

        Assert.Equal(0UL, value);
    }

    private sealed class Memory(byte[] data) : IMemoryReader
    {
        public int Read(ulong address, Span<byte> destination)
        {
            if (address < Holder || address >= Holder + (ulong)data.Length)
            {
                return 0;
            }

            var offset = (int)(address - Holder);

            var count = Math.Min(destination.Length, data.Length - offset);

            data.AsSpan(offset, count).CopyTo(destination);

            return count;
        }
    }
}
