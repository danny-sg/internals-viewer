using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Calls.Enums;

public enum TraceValueRole
{
    [Description("Called by")]
    CalledOn,

    [Description("Returned by")]
    Returned,

    [Description("Referenced by")]
    Passed
}
