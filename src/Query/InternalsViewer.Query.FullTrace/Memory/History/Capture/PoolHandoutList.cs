using InternalsViewer.Query.FullTrace.Calls;

namespace InternalsViewer.Query.FullTrace.Memory.History.Capture;

internal readonly record struct PoolHandoutList(TraceCallList Calls, ulong Size);
