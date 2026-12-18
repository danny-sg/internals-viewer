using System.Collections.ObjectModel;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Enums;

namespace InternalsViewer.Query.FullTrace.Tree.Snapshots;

public sealed record TraceTreeSnapshotNode(long Key,
                                           long Parent,
                                           TraceTreeNodeType Type,
                                           string Name,
                                           ulong Address,
                                           TracePosition FromPosition)
{
    public const long NoParent = -1;

    public int Stage { get; init; } = -1;

    public int Index { get; init; } = -1;

    public string? Field { get; init; }

    public int Offset { get; init; } = -1;

    public IReadOnlyDictionary<string, int> FieldOffsets { get; init; } = ReadOnlyDictionary<string, int>.Empty;

    public int ObjectSize { get; init; }

    public ulong FieldAddress { get; init; }

    public TraceTreeWatch? Watch { get; init; }

    internal TraceTreeFrameWatch? FrameWatch { get; init; }

    internal int GroupId { get; init; } = -1;

    internal IReadOnlyList<int> ChildGroups { get; init; } = [];

    public List<long> Links { get; init; } = [];

    public List<long> Fills { get; init; } = [];

    public IReadOnlyList<long> Sources { get; init; } = [];

    public IReadOnlyList<long> Via { get; init; } = [];

    public IReadOnlyDictionary<long, string> FillLabels { get; init; } = ReadOnlyDictionary<long, string>.Empty;

    public List<long> IdleFills { get; init; } = [];

    public IReadOnlyDictionary<long, string> LinkFields { get; init; } = ReadOnlyDictionary<long, string>.Empty;

    public IReadOnlyDictionary<long, string> LinkTargetFields { get; init; } = ReadOnlyDictionary<long, string>.Empty;

    public IReadOnlyDictionary<long, List<int>> LinkIndexes { get; init; } = ReadOnlyDictionary<long, List<int>>.Empty;

    public IReadOnlyDictionary<long, List<long>> LinkMembers { get; init; } = ReadOnlyDictionary<long, List<long>>.Empty;

    public IReadOnlyDictionary<(string Field, int Index), string> LinkRoles { get; init; }
        = ReadOnlyDictionary<(string Field, int Index), string>.Empty;

    public IReadOnlyDictionary<string, int> LinkRoleLengths { get; init; } = ReadOnlyDictionary<string, int>.Empty;

    public IReadOnlyDictionary<string, string> LinkValues { get; init; } = ReadOnlyDictionary<string, string>.Empty;

    public List<TraceTreeProperty> Properties { get; init; } = [];

    public IReadOnlyList<string> UnusedFields { get; init; } = [];

    public List<string> EmptyFields { get; init; } = [];

    public bool IsList { get; init; }

    public bool IsNested { get; init; }

    public bool IsDeclaredClass { get; init; }

    public bool IsEmpty { get; init; }

    public IReadOnlyList<string> Headings { get; init; } = [];

    public bool IsCurrent { get; init; }

    public string? CurrentList { get; init; }

    public int CurrentIndex { get; init; } = -1;

    public bool IsSteppable { get; init; }

    public TracePoint? PreviousStep { get; init; }

    public TracePoint? NextStep { get; init; }

    public string? StepTurnsOn { get; init; }

    public bool IsOwned { get; init; }

    public bool IsInput { get; init; }

    public bool IsLeft { get; init; }

    public bool IsRight { get; init; }

    public bool IsCollapsed { get; init; }

    public bool IsContainerCollapsed { get; init; }

    public bool IsFromHeader { get; init; }

    public bool IsObjectLink { get; init; }

    public bool IsBottomRight { get; init; }

    public TraceTreeNodePosition NodePosition { get; init; }

    public bool IsOutput { get; init; }

    public bool IsExpression { get; init; }

    public bool IsDetached { get; init; }

    public string? Panel { get; init; }

    public long? PanelRoot { get; init; }

    public string? Align { get; init; }

    public string? Stack { get; init; }

    public List<TraceTreeProperty> Cells { get; init; } = [];

    public long? Container { get; init; }

    public string? ContainerTitle { get; init; }

    public string? ContainerColour { get; init; }

    public string? ContainerIcon { get; init; }

    public ObjectBadge? ContainerBadge { get; init; }

    public string? ValueType { get; init; }

    public bool IsCall { get; init; }

    public int CallReplayNodeIndex { get; init; } = -1;

    public string? CurrentCallReturn { get; init; }

    internal TraceTreeFrameWatch? CurrentCallWatch { get; init; }

    public bool IsData { get; init; }

    public bool IsHeld { get; init; }

    public bool IsFed { get; init; }

    public bool IsHoldingOnly { get; init; }

    public bool IsUpdated { get; init; }

    public long? IdleRoot { get; init; }

    public string? Value { get; init; }

    public string? ValueName { get; init; }

    public ulong NamingAddress { get; init; }

    public string ObjectClass { get; init; } = string.Empty;

    public string LayoutClass { get; init; } = string.Empty;

    public string ObjectPath { get; init; } = string.Empty;

    internal long PathRoot { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Detail { get; init; } = string.Empty;

    public int MaximumTitleLength { get; init; }

    public int MaximumDetailLength { get; init; }

    public bool IsStage => Type == TraceTreeNodeType.Stage;

    public bool IsEmbedded => Type == TraceTreeNodeType.EmbeddedObject;

    internal IReadOnlyDictionary<string, int> FieldLengths { get; init; } = ReadOnlyDictionary<string, int>.Empty;

    internal TraceTreeWatch? GetFieldWatch(string field)
        => Watch is { } watch && FieldOffsets.TryGetValue(field, out var offset) && FieldLengths.TryGetValue(field, out var length)
            ? new TraceTreeWatch(watch.Block, watch.Offset + offset, length)
            : null;
}
