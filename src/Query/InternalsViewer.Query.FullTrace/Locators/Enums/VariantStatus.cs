using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Locators.Enums;

public enum VariantStatus : byte
{
    Value = 0,
    Null = 3,

    [Description("Empty")]
    Empty = 0xFF
}
