using System.ComponentModel;

namespace InternalsViewer.Internals.Engine.Allocation.Enums;

public enum SpaceFree : byte
{
    [Description("0%")]
    Empty = 0x00,

    [Description("50%")]
    FiftyPercent = 0x01, // 1%-50%

    [Description("80%")]
    EightyPercent = 0x02, // 51%-80%

    [Description("95%")]
    NinetyFivePercent = 0x03, // 81%-95%

    [Description("100%")]
    OneHundredPercent = 0x04 // 96-100%
}