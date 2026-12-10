using System.Data;
using InternalsViewer.Internals.Engine.Database.Enums;

namespace InternalsViewer.Internals.Helpers;

public static class SqlTypeHelpers
{
    private static readonly Dictionary<SqlType, SqlDbType> Types = new()
    {
        { SqlType.Image, SqlDbType.Image },
        { SqlType.Text, SqlDbType.Text },
        { SqlType.UniqueIdentifier, SqlDbType.UniqueIdentifier },
        { SqlType.Date, SqlDbType.Date },
        { SqlType.Time, SqlDbType.Time },
        { SqlType.DateTime2, SqlDbType.DateTime2 },
        { SqlType.DateTimeOffset, SqlDbType.DateTimeOffset },
        { SqlType.TinyInt, SqlDbType.TinyInt },
        { SqlType.SmallInt, SqlDbType.SmallInt },
        { SqlType.Int, SqlDbType.Int },
        { SqlType.SmallDateTime, SqlDbType.SmallDateTime },
        { SqlType.Real, SqlDbType.Real },
        { SqlType.Money, SqlDbType.Money },
        { SqlType.DateTime, SqlDbType.DateTime },
        { SqlType.Float, SqlDbType.Float },
        { SqlType.SqlVariant, SqlDbType.Variant },
        { SqlType.NText, SqlDbType.NText },
        { SqlType.Bit, SqlDbType.Bit },
        { SqlType.Decimal, SqlDbType.Decimal },
        { SqlType.Numeric, SqlDbType.Decimal },
        { SqlType.SmallMoney, SqlDbType.SmallMoney },
        { SqlType.BigInt, SqlDbType.BigInt },
        { SqlType.VarBinary, SqlDbType.VarBinary },
        { SqlType.VarChar, SqlDbType.VarChar },
        { SqlType.Binary, SqlDbType.Binary },
        { SqlType.Char, SqlDbType.Char },
        { SqlType.Timestamp, SqlDbType.Timestamp },
        { SqlType.NVarChar, SqlDbType.NVarChar },
        { SqlType.NChar, SqlDbType.NChar },
        { SqlType.Xml, SqlDbType.Xml },
        { SqlType.Clr, SqlDbType.Udt },
        { SqlType.Json, SqlDbType.Json }
    };

    public static SqlDbType ToSqlType(byte type)
    {
        return Types[(SqlType)type];
    }

    public static bool TryGetSqlType(byte type, out SqlDbType sqlType) => Types.TryGetValue((SqlType)type, out sqlType);

    public static bool TryGetTypeId(SqlDbType sqlType, out byte type)
    {
        foreach (var (key, value) in Types)
        {
            if (value == sqlType)
            {
                type = (byte)key;

                return true;
            }
        }

        type = 0;

        return false;
    }

    public static int? GetMaximumFixedSize(SqlDbType type) => type switch
    {
        SqlDbType.TinyInt or SqlDbType.Bit => 1,
        SqlDbType.SmallInt => 2,
        SqlDbType.Date => 3,
        SqlDbType.Int or SqlDbType.SmallDateTime or SqlDbType.SmallMoney or SqlDbType.Real => 4,
        SqlDbType.Time => 5,
        SqlDbType.BigInt or SqlDbType.DateTime or SqlDbType.Money or SqlDbType.Float or SqlDbType.DateTime2 or SqlDbType.Timestamp => 8,
        SqlDbType.DateTimeOffset => 10,
        SqlDbType.UniqueIdentifier => 16,
        SqlDbType.Decimal => 17,
        _ => null
    };

    public static bool IsVariableLength(SqlDbType type)
    {
        return !IsFixedLength(type);
    }

    public static bool IsFixedLength(SqlDbType type)
    {
        switch (type)
        {
            case SqlDbType.Int:
            case SqlDbType.SmallInt:
            case SqlDbType.TinyInt:
            case SqlDbType.BigInt:
            case SqlDbType.Bit:
            case SqlDbType.Date:
            case SqlDbType.DateTime:
            case SqlDbType.DateTime2:
            case SqlDbType.DateTimeOffset:
            case SqlDbType.SmallDateTime:
            case SqlDbType.Time:
            case SqlDbType.UniqueIdentifier:
            case SqlDbType.SmallMoney:
            case SqlDbType.Money:
            case SqlDbType.Real:
            case SqlDbType.Float:
            case SqlDbType.Decimal:
            case SqlDbType.Timestamp:
                return true;
            case SqlDbType.Image:
            case SqlDbType.NText:
            case SqlDbType.Text:
            case SqlDbType.VarBinary:
            case SqlDbType.VarChar:
            case SqlDbType.Binary:
            case SqlDbType.Char:
            case SqlDbType.NChar:
            case SqlDbType.NVarChar:
            case SqlDbType.Xml:
            case SqlDbType.Variant:
            default:
                return false;
        }
    }
}
