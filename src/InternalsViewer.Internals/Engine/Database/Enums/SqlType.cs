using System.ComponentModel;

namespace InternalsViewer.Internals.Engine.Database.Enums;

public enum SqlType : byte
{
    [Description("image")]
    Image = 34,

    [Description("text")]
    Text = 35,

    [Description("uniqueidentifier")]
    UniqueIdentifier = 36,

    [Description("date")]
    Date = 40,

    [Description("time")]
    Time = 41,

    [Description("datetime2")]
    DateTime2 = 42,

    [Description("datetimeoffset")]
    DateTimeOffset = 43,

    [Description("tinyint")]
    TinyInt = 48,

    [Description("smallint")]
    SmallInt = 52,

    [Description("int")]
    Int = 56,

    [Description("smalldatetime")]
    SmallDateTime = 58,

    [Description("real")]
    Real = 59,

    [Description("money")]
    Money = 60,

    [Description("datetime")]
    DateTime = 61,

    [Description("float")]
    Float = 62,

    [Description("sql_variant")]
    SqlVariant = 98,

    [Description("ntext")]
    NText = 99,

    [Description("bit")]
    Bit = 104,

    [Description("decimal")]
    Decimal = 106,

    [Description("numeric")]
    Numeric = 108,

    [Description("smallmoney")]
    SmallMoney = 122,

    [Description("bigint")]
    BigInt = 127,

    [Description("varbinary")]
    VarBinary = 165,

    [Description("varchar")]
    VarChar = 167,

    [Description("binary")]
    Binary = 173,

    [Description("char")]
    Char = 175,

    [Description("timestamp")]
    Timestamp = 189,

    [Description("nvarchar")]
    NVarChar = 231,

    [Description("nchar")]
    NChar = 239,

    [Description("clr")]
    Clr = 240,

    [Description("xml")]
    Xml = 241,

    [Description("json")]
    Json = 244,

    [Description("cursor")]
    Cursor = 250
}
