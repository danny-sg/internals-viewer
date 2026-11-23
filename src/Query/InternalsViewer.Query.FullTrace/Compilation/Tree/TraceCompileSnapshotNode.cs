using InternalsViewer.Query.FullTrace.Compilation.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Compilation.Tree;

public sealed record TraceCompileSnapshotNode(long Key,
                                              long Parent,
                                              TraceCompileNodeType Type,
                                              string Name,
                                              ulong Address,
                                              TracePosition FromPosition)
{
    public int Stage { get; init; } = -1;

    public int Index { get; init; } = -1;

    public string? Field { get; init; }

    public int Offset { get; init; } = -1;

    public int GroupId { get; init; } = -1;

    public IReadOnlyList<int> ChildGroups { get; init; } = [];

    public IReadOnlyList<long> Links { get; init; } = [];

    public string? ValueType { get; init; }

    public string? Value { get; init; }

    public string ObjectClass { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Detail { get; init; } = string.Empty;

    public bool IsStage => Type == TraceCompileNodeType.Stage;
}
