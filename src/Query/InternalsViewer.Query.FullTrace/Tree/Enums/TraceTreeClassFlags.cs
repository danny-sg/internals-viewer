namespace InternalsViewer.Query.FullTrace.Tree.Enums;

[Flags]
internal enum TraceTreeClassFlags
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
    ContainerFields = 1 << 13,
    BottomRight = 1 << 14,
    Nest = 1 << 15,
    Outside = 1 << 16
}
