using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Enums;

public enum FieldStatus
{
    [Description("Confirmed")]
    Confirmed,

    [Description("Typed")]
    Typed,

    [Description("Conflict")]
    Conflict,

    [Description("New")]
    New,

    [Description("Not Seen")]
    NotSeen
}
