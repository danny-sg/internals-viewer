using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;

public enum TraceCompileBreakpointType
{
    [Description("Value")]
    Value,

    [Description("Object")]
    Object,

    [Description("Container")]
    Container
}
