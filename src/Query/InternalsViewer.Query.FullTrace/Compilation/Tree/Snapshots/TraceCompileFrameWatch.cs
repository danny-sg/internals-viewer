namespace InternalsViewer.Query.FullTrace.Compilation.Tree.Snapshots;

public sealed record TraceCompileFrameWatch(string Field, List<ulong> Owners)
{
    public int Offset { get; init; } = -1;

    public int Length { get; init; }
}
