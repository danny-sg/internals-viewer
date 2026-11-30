using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Enums;

public enum ObservedValueType
{
    [Description("Null")]
    Null,

    [Description("Virtual Table")]
    VirtualTable,

    [Description("Object")]
    Object,

    [Description("Embedded")]
    Embedded,

    [Description("Self")]
    Self,

    [Description("Owner")]
    Owner,

    [Description("List")]
    List,

    [Description("Text")]
    Text,

    [Description("Code")]
    Code,

    [Description("Block")]
    Block,

    [Description("Address")]
    Address,

    [Description("Number")]
    Number
}
