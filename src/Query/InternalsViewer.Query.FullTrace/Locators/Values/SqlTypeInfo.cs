using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Internals.Extensions;

namespace InternalsViewer.Query.FullTrace.Locators.Values;

public readonly record struct SqlTypeInfo(byte TypeId, byte Flags, ushort MaxLength, byte Precision, byte Scale, uint Collation)
{
    private const byte NotNullFlag = 1;

    private const ushort MaxLengthUnlimited = 0xFFFF;

    internal bool IsNotNull => (Flags & NotNullFlag) != 0;

    internal string? BaseName => Enum.IsDefined(Type) ? Type.GetDescription() : null;

    private SqlType Type => (SqlType)TypeId;

    internal static SqlTypeInfo Create(ulong header, ulong details)
        => new((byte)header, (byte)(header >> 8), (ushort)details, (byte)(details >> 16), (byte)(details >> 24), (uint)(details >> 32));

    public override string ToString()
    {
        var name = BaseName is { } known ? $"{known}{GetSize()}" : $"type 0x{TypeId:X2}";

        return IsNotNull ? $"{name} NOT NULL" : name;
    }

    private string GetSize() => Type switch
    {
        SqlType.VarBinary or SqlType.VarChar or SqlType.Binary or SqlType.Char when MaxLength > 0
            => MaxLength == MaxLengthUnlimited ? "(max)" : $"({MaxLength})",
        
        SqlType.NVarChar or SqlType.NChar when MaxLength > 0 
            => MaxLength == MaxLengthUnlimited ? "(max)" : $"({MaxLength / 2})",
        
        SqlType.Decimal or SqlType.Numeric when Precision > 0 
            => $"({Precision},{Scale})",
        
        SqlType.Time or SqlType.DateTime2 or SqlType.DateTimeOffset when Precision > 0 
            => $"({Scale})",

        _ => string.Empty
    };
}
