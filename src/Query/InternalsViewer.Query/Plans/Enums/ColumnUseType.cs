using System.ComponentModel;

namespace InternalsViewer.Query.Plans.Enums;

[Flags]
public enum ColumnUseType : byte
{
    None = 0,
    Expression = 1,

    [Description("Build Key")]
    BuildKey = 2,

    [Description("Probe Key")]
    ProbeKey = 4,

    [Description("Predicate")]
    Predicate = 8,

    [Description("Group By")]
    Group = 16,

    [Description("Order By")]
    Order = 32
}
