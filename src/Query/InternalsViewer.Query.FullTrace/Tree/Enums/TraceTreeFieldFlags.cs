namespace InternalsViewer.Query.FullTrace.Tree.Enums;

[Flags]
internal enum TraceTreeFieldFlags
{
    Own = 1 << 0,
    Link = 1 << 1,
    Collapse = 1 << 2,
    Optional = 1 << 3,
    NoRow = 1 << 4,
    Input = 1 << 5,
    Right = 1 << 6,
    NoFillLine = 1 << 7,
    Embed = 1 << 8,
    ObjectLink = 1 << 9,
    Origin = 1 << 10,
    BottomRight = 1 << 11,
    Container = 1 << 12,
    Copy = 1 << 13,
    Display = 1 << 14
}
