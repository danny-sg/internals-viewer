using InternalsViewer.Query.FullTrace.Locators.Values;

namespace InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;

public readonly record struct PlanOutputColumn(ulong Reference, ulong Producer, SqlTypeInfo Type)
{
    internal int ProducerNodeId { get; init; } = -1;
}
