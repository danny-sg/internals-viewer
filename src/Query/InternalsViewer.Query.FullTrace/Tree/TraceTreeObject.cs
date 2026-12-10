using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree;

public sealed class TraceTreeObject(ulong address,
                                    string className,
                                    TraceTreeNodeType type,
                                    int size,
                                    TracePosition fromPosition,
                                    TracePosition toPosition,
                                    TracePosition[] writes)
{
    public ulong Address { get; } = address;

    public string ClassName { get; } = className;

    public TraceTreeNodeType Type { get; } = type;

    public int Size { get; } = size;

    public TracePosition FromPosition { get; } = fromPosition;

    public TracePosition ToPosition { get; } = toPosition;

    private TracePosition[] Writes { get; } = writes;

    public bool IsLive(TracePosition position) => FromPosition <= position && position < ToPosition;

    public TracePosition GetLastWrite(TracePosition position)
    {
        var index = Array.BinarySearch(Writes, position);

        index = index >= 0 ? index : ~index - 1;

        return index >= 0 && Writes[index] > FromPosition ? Writes[index] : FromPosition;
    }
}
