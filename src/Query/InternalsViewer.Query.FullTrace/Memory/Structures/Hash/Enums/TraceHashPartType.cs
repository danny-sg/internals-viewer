using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Hash.Enums;

public enum TraceHashPartType
{
    [Description("Partition Group")]
    Group,

    [Description("Partition")]
    Partition,

    [Description("Directory")]
    Directory,

    [Description("Pointer Page")]
    PointerPage,

    [Description("Item Page")]
    BucketPage,

    [Description("Overflow Page")]
    OverflowPage,

    [Description("Workfile Page")]
    WorkfilePage,

    [Description("Workfile Rowset")]
    WorkfileRowset,

    [Description("Bitmap")]
    Bitmap,

    [Description("Bitmap Page")]
    BitmapPage
}
