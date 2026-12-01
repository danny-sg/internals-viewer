using System.Buffers.Binary;
using System.Data;
using System.Globalization;
using System.Numerics;

namespace InternalsViewer.Internals.Converters;

public static class CompressedDataConverter
{
    /// <summary>
    /// The value a column descriptor of one represents, where the column takes no bytes at all
    /// </summary>
    /// <remarks>
    /// Compression stores zero and the empty string as nothing, which is distinct from null and has to read as the value rather than as
    /// a blank.
    /// </remarks>
    public static string CompressedBinaryToString(ReadOnlySpan<byte> data, SqlDbType sqlType, byte precision, byte scale)
    {
        if (data.IsEmpty)
        {
            return ZeroLengthValue(sqlType, precision, scale);
        }

        try
        {
            var unsigned = (data[0] & 0x80) != 0;

            switch (sqlType)
            {
                case SqlDbType.BigInt:
                    return DecodeBigInt(data, unsigned);

                case SqlDbType.TinyInt:
                    return DataConverter.BinaryToString(data, sqlType, precision, scale);

                case SqlDbType.SmallInt:
                    return DecodeSmallInt(data, unsigned);

                case SqlDbType.Int:
                    return DecodeInt(data, unsigned);

                case SqlDbType.Decimal:
                    return DataConverter.BinaryToString(ExpandDecimal(data, scale), sqlType, precision, scale);

                case SqlDbType.Money:
                    return DataConverter.BinaryToString(DecodeInt(data, unsigned, 8), sqlType, precision, scale);

                case SqlDbType.SmallMoney:
                    return DataConverter.BinaryToString(DecodeInt(data, unsigned, 4), sqlType, precision, scale);

                case SqlDbType.NChar:
                case SqlDbType.NVarChar:
                    return DataConverter.BinaryToString(data, SqlDbType.VarChar, precision, scale);

                case SqlDbType.DateTime:
                    return DecodeDateTime(data, unsigned);

                case SqlDbType.SmallDateTime:
                    return DecodeSmallDateTime(data);

                case SqlDbType.Real:
                    return DataConverter.BinaryToString(ExpandFloat(data, 4), sqlType, precision, scale);

                case SqlDbType.Float:
                    return DataConverter.BinaryToString(ExpandFloat(data, 8), sqlType, precision, scale);

                default:
                    return DataConverter.BinaryToString(data, sqlType, precision, scale);
            }
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Expands compressed data to the fixed width representation the type normally uses
    /// </summary>
    /// <remarks>
    /// Row compression trims leading bytes and stores integers big-endian, so compressed data
    /// cannot be handed straight to <see cref="DataConverter"/>. This restores the full width
    /// little-endian form and reports the type to decode it as, which is not always the column
    /// type - compressed unicode is stored as single byte characters.
    /// </remarks>
    public static (byte[] Data, SqlDbType DataType) Expand(ReadOnlySpan<byte> data, SqlDbType sqlType, byte scale = 0)
    {
        if (data.IsEmpty)
        {
            return ([], sqlType);
        }

        var unsigned = (data[0] & 0x80) != 0;

        return sqlType switch
        {
            SqlDbType.BigInt => ([.. DecodeInt(data, unsigned, 8)], sqlType),
            SqlDbType.SmallInt => ([.. DecodeInt(data, unsigned, 2)], sqlType),
            SqlDbType.Int => ([.. DecodeInt(data, unsigned, 4)], sqlType),
            SqlDbType.Decimal => (ExpandDecimal(data, scale), sqlType),
            SqlDbType.Money => ([.. DecodeInt(data, unsigned, 8)], sqlType),
            SqlDbType.SmallMoney => ([.. DecodeInt(data, unsigned, 4)], sqlType),
            SqlDbType.NChar or SqlDbType.NVarChar => ([.. data], SqlDbType.VarChar),
            SqlDbType.DateTime => (ExpandDateTime(data, unsigned), SqlDbType.DateTime),
            SqlDbType.SmallDateTime => (ExpandSmallDateTime(data), SqlDbType.SmallDateTime),
            SqlDbType.Real => (ExpandFloat(data, 4), sqlType),
            SqlDbType.Float => (ExpandFloat(data, 8), sqlType),
            _ => ([.. data], sqlType)
        };
    }

    public static int DecodeInternalInt(byte[] data, int startPosition)
    {
        if ((data[startPosition] & 0x80) != 0 && data.Length > 1)
        {
            return (data[startPosition] ^ 0x80) | (data[startPosition + 1] << 8);
        }

        return data[startPosition];
    }

    private static string ZeroLengthValue(SqlDbType sqlType, byte precision, byte scale)
        => sqlType switch
        {
            SqlDbType.BigInt or SqlDbType.Int or SqlDbType.SmallInt or SqlDbType.TinyInt => "0",
            SqlDbType.Money or SqlDbType.SmallMoney => "0",
            SqlDbType.Decimal => DataConverter.BinaryToString(ExpandDecimal([], scale), sqlType, precision, scale),
            SqlDbType.DateTime => DataConverter.BinaryToString(new byte[8], sqlType, precision, scale),
            SqlDbType.SmallDateTime => DataConverter.BinaryToString(new byte[4], sqlType, precision, scale),
            SqlDbType.Float or SqlDbType.Real => "0",
            SqlDbType.Bit => "0",
            _ => string.Empty
        };

    private static string DecodeBigInt(ReadOnlySpan<byte> data, bool unsigned)
    {
        var decoded = DecodeInt(data, unsigned, 8);

        return unsigned
            ? BinaryPrimitives.ReadUInt64LittleEndian(decoded).ToString(CultureInfo.CurrentCulture)
            : BinaryPrimitives.ReadInt64LittleEndian(decoded).ToString(CultureInfo.CurrentCulture);
    }

    private static string DecodeSmallInt(ReadOnlySpan<byte> data, bool unsigned)
    {
        var decoded = DecodeInt(data, unsigned, 2);

        return unsigned
            ? BinaryPrimitives.ReadUInt16LittleEndian(decoded).ToString(CultureInfo.CurrentCulture)
            : BinaryPrimitives.ReadInt16LittleEndian(decoded).ToString(CultureInfo.CurrentCulture);
    }

    private static string DecodeInt(ReadOnlySpan<byte> data, bool unsigned)
    {
        var decoded = DecodeInt(data, unsigned, 4);

        return unsigned
            ? BinaryPrimitives.ReadUInt32LittleEndian(decoded).ToString(CultureInfo.CurrentCulture)
            : BinaryPrimitives.ReadInt32LittleEndian(decoded).ToString(CultureInfo.CurrentCulture);
    }

    private static string DecodeSmallDateTime(ReadOnlySpan<byte> data)
    {
        return DataConverter.BinaryToString(ExpandSmallDateTime(data), SqlDbType.SmallDateTime);
    }

    private static byte[] ExpandSmallDateTime(ReadOnlySpan<byte> data)
    {
        if (data.Length == 2)
        {
            var expandedDate = new byte[4];

            data.CopyTo(expandedDate.AsSpan(2));

            return expandedDate;
        }

        return [.. data];
    }

    private static byte[] ExpandFloat(ReadOnlySpan<byte> data, int size)
    {
        if (data.Length >= size)
        {
            return [.. data];
        }

        var expanded = new byte[size];

        data.CopyTo(expanded.AsSpan(size - data.Length));

        return expanded;
    }

    private static string DecodeDateTime(ReadOnlySpan<byte> data, bool unsigned)
    {
        return DataConverter.BinaryToString(ExpandDateTime(data, unsigned), SqlDbType.DateTime);
    }

    /// <remarks>
    /// A datetime is stored as one big-endian 8 byte integer (days in the high 4 bytes, time ticks in the low 4) with only the
    /// sign bit of the first byte flipped. Little-endian, that is the same layout the uncompressed datetime uses.
    /// </remarks>
    private static byte[] ExpandDateTime(ReadOnlySpan<byte> data, bool unsigned)
    {
        return DecodeInt(data, unsigned, 8).ToArray();
    }

    /// <summary>
    /// Expands a compressed decimal / numeric to the uncompressed layout: a sign byte (1 is positive) then the unscaled value as
    /// four little-endian integers
    /// </summary>
    /// <remarks>
    /// The first byte holds the sign in the top bit (set is positive) and a power of ten in the low 7 bits, biased by 64.
    /// 
    /// The rest is the digits as groups of 10 bits, most significant first, each group holding three digits (000 to 999).
    /// The decimal point is after the first digit, the last group is padded with zero bits and trailing zero bytes are cut off.
    ///
    /// 83.99 is C1 D1 F8 40: positive, power 1, groups 839 and 900, which is 8.399 x 10^1. Zero takes no bytes at all.
    /// </remarks>
    private static byte[] ExpandDecimal(ReadOnlySpan<byte> data, byte scale)
    {
        var expanded = new byte[17];

        if (data.IsEmpty)
        {
            expanded[0] = 1;

            return expanded;
        }

        var mantissa = BigInteger.Zero;

        var groups = (((data.Length - 1) * 8) + 9) / 10;

        for (var group = 0; group < groups; group++)
        {
            var value = 0;

            for (var bit = group * 10; bit < (group * 10) + 10; bit++)
            {
                var index = 1 + (bit / 8);

                value = (value << 1) | (index < data.Length ? (data[index] >> (7 - (bit % 8))) & 1 : 0);
            }

            if (value > 999)
            {
                throw new FormatException("Compressed decimal group out of range");
            }

            mantissa = (mantissa * 1000) + value;
        }

        // Unscaled value = digits x 10^(power - digits after the first one + scale)
        var shift = (data[0] & 0x7F) - 64 - ((groups * 3) - 1) + scale;

        var unscaled = shift >= 0
            ? mantissa * BigInteger.Pow(10, shift)
            : mantissa / BigInteger.Pow(10, -shift);

        expanded[0] = (byte)((data[0] & 0x80) != 0 ? 1 : 0);

        unscaled.ToByteArray(isUnsigned: true).CopyTo(expanded, 1);

        return expanded;
    }

    /// <summary>
    /// Decodes a compressed big-endian integer into a little-endian buffer of the requested size.
    /// </summary>
    /// <remarks>
    /// SQL Server row compression stores integers big-endian with the sign bit in the high byte masked.
    /// 
    /// Unsigned values have 0x80 XOR'd into the most-significant byte. Signed values are sign-extended with 0xFF.
    /// </remarks>
    private static Span<byte> DecodeInt(ReadOnlySpan<byte> data, bool unsigned, int size)
    {
        var returnData = new byte[size];

        if (!unsigned)
        {
            returnData.AsSpan().Fill(0xFF);
        }

        // Reverse copy: data is big-endian, returnData should be little-endian
        for (var i = 0; i < data.Length; i++)
        {
            returnData[data.Length - 1 - i] = data[i];
        }

        returnData[data.Length - 1] ^= 0x80;

        return returnData;
    }
}