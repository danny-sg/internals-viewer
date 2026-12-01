using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Memory.Structures.Sorts.Enums;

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
