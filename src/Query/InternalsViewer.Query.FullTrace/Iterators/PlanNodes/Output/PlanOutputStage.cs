using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output.Enums;
using InternalsViewer.Query.FullTrace.Locators.Values;

namespace InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;

public sealed class PlanOutputStage(ulong reference, int depth, int consumer)
{
    public ulong Reference { get; } = reference;

    public int Depth { get; } = depth;

    internal int Consumer { get; } = consumer;

    internal ulong PlanObject { get; set; }

    public ulong Iterator { get; internal set; }

    public PlanOutputStageType Type { get; internal set; }

    internal string? ReferenceClass { get; set; }

    public ulong Address { get; internal set; }

    internal SqlTypeInfo? ColumnType { get; set; }

    internal PlanOutputValueSource? Value { get; set; }

    internal PlanOutputValueSource? Record { get; set; }
}
