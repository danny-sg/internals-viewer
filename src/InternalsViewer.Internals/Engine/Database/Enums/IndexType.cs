using System.ComponentModel;

namespace InternalsViewer.Internals.Engine.Database.Enums;

/// <summary>
/// Index Types
/// </summary>
/// <see href="https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-indexes-transact-sql"/>
public enum IndexType : byte
{
    [Description("Heap")]
    Heap = 0,

    [Description("Clustered")]
    Clustered = 1,

    [Description("Non-Clustered")]
    NonClustered = 2,

    [Description("XML")]
    Xml = 3,

    [Description("Spatial")]
    Spatial = 4,

    [Description("Clustered Columnstore")]
    ClusteredColumnStore = 5,

    [Description("Non-Clustered Columnstore")]
    NonClusteredColumnStore = 6,

    [Description("Non-Clustered Hash")]
    NonClusteredHash = 7
}