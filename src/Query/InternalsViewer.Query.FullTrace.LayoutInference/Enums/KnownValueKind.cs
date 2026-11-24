using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Enums;

public enum KnownValueKind
{
    [Description("Number")]
    Number,

    [Description("Page")]
    Page,

    [Description("Text")]
    Text
}
