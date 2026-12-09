namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;

[Flags]
internal enum TraceCompileClassFlags
{
    Embed = 1 << 0,
    Own = 1 << 1,
    Collapse = 1 << 2,
    List = 1 << 3,
    Detach = 1 << 4,
    Holds = 1 << 5,
    ReferenceValue = 1 << 6,
    LoadedValue = 1 << 7,
    HashTable = 1 << 8,
    SortTable = 1 << 9,
    SortInsert = 1 << 10,
    NamedValue = 1 << 11,
    Shared = 1 << 12,
    ContainerFields = 1 << 13
}
