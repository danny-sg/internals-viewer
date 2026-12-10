using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Tree.Enums;

public enum TraceTreeBreakpointType
{
    [Description("Value")]
    Value,

    [Description("Object")]
    Object,

    [Description("Container")]
    Container
}
