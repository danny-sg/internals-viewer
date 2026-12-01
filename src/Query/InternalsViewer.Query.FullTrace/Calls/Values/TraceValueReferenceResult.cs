using InternalsViewer.Query.FullTrace.Iterators;

namespace InternalsViewer.Query.FullTrace.Calls.Values;

public sealed record TraceValueReferenceResult(string? Type, IteratorTarget? Iterator, List<TraceValueUseGroup> Groups);
