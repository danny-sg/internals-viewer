using InternalsViewer.Internals.Engine.Address;

namespace InternalsViewer.Query.FullTrace.Memory.BufferPool.Pages;

internal readonly record struct TracePageProbe(TracePoint Point, RowIdentifier? Row, int ReplayNodeIndex, int CallIndex);
