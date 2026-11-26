using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Enums;

public enum ExpressionRuleStatus
{
    [Description("New")]
    New,

    [Description("Confirmed")]
    Confirmed,

    [Description("Conflict")]
    Conflict
}
