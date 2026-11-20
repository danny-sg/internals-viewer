using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Timeline.Tracks.Enums;

public enum TraceTickSourceType
{
    [Description("")]
    Call,

    [Description("GetRow Returns")]
    RowReturn,

    [Description("Row Access")]
    RowAccess,

    [Description("Seek")]
    Seek,

    [Description("Page Fetch")]
    PageFetch,

    [Description("Operator Open")]
    Open,

    [Description("Watch")]
    Watch,

    [Description("Compute Scalar Evaluate")]
    Evaluate,

    [Description("Statement Call")]
    Statement,

    [Description("Page Header Access")]
    PageHeaderAccess
}
