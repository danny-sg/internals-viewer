using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Enums;

public enum KnownValueType
{
    [Description("Number")]
    Number,

    [Description("Page")]
    Page,

    [Description("Text")]
    Text,

    [Description("Double")]
    Double,

    [Description("Plan Attribute")]
    Attribute
}
