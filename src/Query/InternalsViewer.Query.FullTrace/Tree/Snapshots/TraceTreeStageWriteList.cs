namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

internal sealed class TraceTreeStageWriteList(List<(ulong Writer, ulong Target, TracePosition Position)> writes)
{
    public List<(ulong Writer, ulong Target, TracePosition Position)> Writes { get; } = writes;

    public HashSet<ulong> Writers { get; } = [.. writes.Select(w => w.Writer)];

    public HashSet<ulong> Targets { get; } = [.. writes.Select(w => w.Target)];
}
