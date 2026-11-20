using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts.Bindings.Enums;

public enum ColumnBindingField
{
    [Description("Ordinal")]
    Ordinal,

    [Description("Type")]
    Type,

    [Description("Size")]
    MaximumLength,

    [Description("Record Offset")]
    RecordOffset,

    [Description("Status Offset")]
    StatusOffset,

    [Description("Length Offset")]
    LengthOffset,

    [Description("Value Offset")]
    ValueOffset,

    [Description("Flags")]
    Flags,

    [Description("Column Attributes")]
    ColumnAttributes,

    [Description("Infrequent Data")]
    InfrequentData
}
