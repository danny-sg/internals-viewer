using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Sorts.Enums;

public enum TraceSortPartType
{
    [Description("Sort Iterator")]
    Iterator,

    [Description("Rowset")]
    Rowset,

    [Description("Sort Descriptor")]
    Descriptor,

    [Description("Record Page")]
    RecordPage,

    [Description("Compare Page")]
    ComparePage
}
